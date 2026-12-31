using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

record TeamRequest(string action,string? mission_id=null,string? code=null,string? proof=null,int peer=0,Requisition? supply=null,string? hold=null);
record TeamView(string code,string node,string mission_id,bool leader,int members);
record Claim(string mission_id,string file_hash,string sortie_id,string[]? extensions=null,string? hold=null);
record Snapshot(World world,List<Lease> leases,string rules){
    public Dictionary<string,long> streams=new();
    public Participation activity=new();
    public SquadronBoard squadrons=new();
}
record Envelope(string body,string tag);
sealed partial class Campaign:IDisposable {
    readonly FileStream ownerLock;
    readonly string file;
    readonly Scenario primary;
    readonly Scenario? alternate;
    readonly Dictionary<string,string> radio;
    string ruleHash;
    public string Title=>spec.title;
    readonly byte[] secret;
    Generator generator;
    Director director;
    readonly Config config;
    Scenario spec;
    readonly Dictionary<string,Terrain> maps;
    Snapshot state;
    readonly ServerTelemetry? metrics;
    Dictionary<string,Plan> plans=[];
    bool Multiplayer=>config.mode=="multiplayer";
    readonly Dictionary<string,Dictionary<string,Plan>> issued=new();
    string Stream(string owner)=>Json.Digest(Json.Encode(new{owner,sequence=state.streams.GetValueOrDefault(owner)}));
    internal Dictionary<string,Plan> OffersFor(string owner){
        if(World.phase!="active")return [];
        if(!Multiplayer)return plans;
        if(state.leases.Any(l=>l.owner==owner))return [];
        if(!issued.TryGetValue(owner,out var board)){
            if(issued.Count>=256)issued.Clear();
            issued[owner]=board=generator.Orders(World,Stream(owner));
            metrics?.Generated(board.Count);
        }
        return board;
    }
    // Hangar holds are transient. A successful claim atomically moves the entire
    // roster into the persisted sortie. HTTP handlers and Tick share Program's gate.
    sealed record HangarHold(string campaign,Requisition choice,string id,DateTimeOffset until);
    readonly Dictionary<string,HangarHold> selections=[];
    static readonly TimeSpan HoldWindow=TimeSpan.FromSeconds(45);
    void ExpireHolds(DateTimeOffset now){
        if(selections.Count==0)return;
        if(World.phase!="active"){selections.Clear();return;}
        foreach(var (pilot,entry) in selections.ToArray())
            if(entry.until<=now||entry.campaign!=World.campaign)selections.Remove(pilot);
    }
    IEnumerable<Requisition> OtherHolds(IEnumerable<string> except)=>
        selections.Where(x=>!except.Contains(x.Key)).Select(x=>x.Value.choice);
    public bool Hangar(string owner,string id,bool renew,DateTimeOffset now){
        ExpireHolds(now);
        if(!selections.TryGetValue(owner,out var hold)||hold.id!=id)return false;
        if(renew)selections[owner]=hold with{until=now+HoldWindow};
        else selections.Remove(owner);
        return true;
    }
    Dictionary<int,Requisition> Choices(IEnumerable<string> pilots,Dictionary<string,int>? peers,DateTimeOffset now){
        Dictionary<int,Requisition> choices=[];
        int seat=0;
        foreach(var id in pilots){
            seat++;
            if(StockChoice(id)!=false && selections.TryGetValue(id,out var entry)&&entry.campaign==World.campaign&&entry.until>now){
                int peer=peers?.GetValueOrDefault(id)??1;
                if(peer<=0||choices.ContainsKey(peer))peer=-seat;
                choices.Add(peer,entry.choice);
            }
        }
        return choices;
    }
    public World World=>state.world;
    public IReadOnlyDictionary<string,Plan> Offers=>plans;
    // Prior releases included radio text in the rule fingerprint. Match only the
    // shipped layouts with identical scenario, terrain and all shared translations.
    internal static bool PriorRadioCatalog(string saved,Scenario spec,Dictionary<string,Terrain> maps,Dictionary<string,string> current,string locale){
        var language=new Dictionary<string,string>(current);
        // 0.101.0 added only these nine strings. Keep all existing values and their order.
        foreach(var key in new[]{"huntUltra","huntBattery","huntStart","huntTarget","huntExit","huntDone","huntHeavy","huntClear","huntFallback"})
            if(!language.Remove(key))return false;
        if(saved==Json.Digest(Json.Encode(new{spec,maps,language})))return true;
        return EarlierRadio(saved,spec,maps,language,locale)||EarlierRadio(saved,spec,maps,new(current),locale);
    }
    static bool EarlierRadio(string saved,Scenario spec,Dictionary<string,Terrain> maps,Dictionary<string,string> language,string locale){
        foreach(var key in new[]{"wallHold","wallFort","wallLaser","wallArmor","wallSupply","wallReinforced","wallSupplied","wallAlarm"})
            if(!language.Remove(key))return false;
        if(saved==Json.Digest(Json.Encode(new{spec,maps,language})))return true;
        if(locale is not ("en" or "es"))return false;
        var previous=new Dictionary<string,string>();
        foreach(var pair in language){
            if(pair.Key=="corridor")previous.Add("trucks",locale=="es"?"ESCOLTA LOS CAMIONES A LA BALIZA":"ESCORT TRUCKS TO THE BEACON");
            else if(pair.Key is not ("escortBonus" or "salvageRoute"))previous.Add(pair.Key,pair.Value);
        }
        return saved==Json.Digest(Json.Encode(new{spec,maps,language=previous}));
    }
    readonly Dictionary<string,int> specialHp;
    public Campaign(string folder,Config cfg,Scenario scenario,Dictionary<string,Terrain> terrain,Dictionary<string,string> language,DateTimeOffset now,ServerTelemetry? metrics=null,string[]? names=null,Scenario? alternate=null,Dictionary<string,int>? health=null){
        specialHp=Setup.Health(health);
        squadronNames=SquadronBoard.Names(names);
        this.metrics=metrics;
        config=cfg;spec=primary=scenario;maps=terrain;radio=language;
        this.alternate=Multiplayer?alternate:null;
        this.alternate?.Validate(maps);
        spec.Validate(maps);
        if(cfg.final_minutes is <0 or >1440||cfg.mode is not ("singleplayer" or "multiplayer")||cfg.restart_minutes is <0 or >10080||cfg.minutes_per_day is <0.05 or >1440||cfg.grace_minutes is <1 or >1440||cfg.timeout_outcome is not ("discard" or "failed"))throw new InvalidDataException("Clock settings");
        folder=StatePaths.Root(folder);
        Directory.CreateDirectory(folder);
        ownerLock=File.Open(StatePaths.Under(folder,"director.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        file=StatePaths.Under(folder,"world.json");
        StatePaths.RejectLinks(file+".bak");
        StatePaths.RejectLinks(file+".damaged");
        string keyPath=StatePaths.Under(folder,"engine.key");
        if(!File.Exists(keyPath)&&!File.Exists(file)&&!File.Exists(file+".bak"))Json.Store(keyPath,Json.Random(32));
        secret=Convert.FromHexString(File.ReadAllText(keyPath));
        ruleHash=Json.Digest(Json.Encode(new{spec,maps,language}));
        generator=new(spec,maps,language,secret);director=new(spec,Multiplayer,cfg);
        try{
            if(File.Exists(file)||File.Exists(file+".bak")){
                bool recovered=false;
                try{state=ReadSnapshot(file);}
                catch(Exception e) when(e is JsonException or InvalidDataException or FileNotFoundException or FormatException){
                    state=ReadSnapshot(file+".bak");
                    recovered=true;
                }
                if(state.rules!=ruleHash&&this.alternate is Scenario other&&
                    (state.rules==Fingerprint(other)||PriorRadioCatalog(state.rules,other,maps,language,cfg.language)))
                    SelectScenario(other);
                if(state.rules!=ruleHash){
                    if(!PriorRadioCatalog(state.rules,spec,maps,language,cfg.language))
                        throw new InvalidDataException("Scenario, map or language changed. Use a new campaign ID or restore its configuration.");
                    state=state with{rules=ruleHash};
                }
                if(recovered){
                    if(File.Exists(file))File.Copy(file,file+".damaged",true);
                    Json.Store(file,File.ReadAllText(file+".bak"));
                    Console.Error.WriteLine("Recovered war from the verified backup.");
                }
            }else{
                state=Fresh(now);
                Save(state);
            }
            if(config.player_supply&&(World.fleet?.inventory_version is null or 0 ||
               World.fleet.order?.Balance()!=World.fleet.order)){
                (World.fleet??=new()).Initialize(Japan);
                Save(state);
            }
            metrics?.Observe(state);
            Refresh();
            Tick(now);
        }catch{ownerLock.Dispose();throw;}
    }
    string Fingerprint(Scenario spec)=>Json.Digest(Json.Encode(new{spec,maps,language=radio}));
    void SelectScenario(Scenario next){
        spec=next;
        ruleHash=Fingerprint(spec);
        generator=new(spec,maps,radio,secret);
        director=new(spec,Multiplayer,config);
    }
    bool Japan=>config.scenario.StartsWith("Japan",StringComparison.OrdinalIgnoreCase)||spec.chart.StartsWith("Kyoto",StringComparison.OrdinalIgnoreCase);
    Fleet NewFleet(){
        var fleet=new Fleet();
        fleet.Initialize(Japan);
        return fleet;
    }
    // Scripted missions can have a lower grade than the sector.
    static int MissionGrade(Plan plan){
        using var json=JsonDocument.Parse(plan.body);
        return SupplyTech.Difficulty(json.RootElement.GetProperty("grade").GetString()??"");
    }
    Snapshot Fresh(DateTimeOffset now)=>new(new World{fleet=config.player_supply?NewFleet():null,deadline=now.AddMinutes(config.minutes_per_day),
        nodes=Json.Clone(spec.nodes),stock=Json.Clone(spec.stock),player_node=spec.@base},[],ruleHash);
    Snapshot ReadSnapshot(string path){
        var envelope=Json.Load<Envelope>(path);
        if(envelope?.body==null||envelope.tag==null||
           !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(envelope.tag),Mac(envelope.body)))
            throw new InvalidDataException("World integrity check failed");
        return Json.Parse<Snapshot>(envelope.body);
    }
    public void Checkpoint()=>Save(state);
    byte[] Mac(string raw)=>HMACSHA256.HashData(secret,Encoding.UTF8.GetBytes(raw));
    void Save(Snapshot next){
        var raw=Json.Encode(next);
        var signed=Json.Encode(new Envelope(raw,Json.Hex(Mac(raw))));
        Json.Store(file,signed);
        bool ended=next.world.outcome!=""&&state?.world.outcome=="";
        metrics?.Observe(next,state);
        if(metrics!=null&&state!=null&&next.leases.Count<state.leases.Count)
            started.IntersectWith(next.leases.Select(l=>l.sortie));
        state=next;
        // A power loss between the two atomic replacements leaves a valid primary.
        Json.Store(file+".bak",signed);
        if(ended)Archive();
    }
    void Refresh(){
        issued.Clear();
        if(Multiplayer)return;
        plans=generator.Orders(World);
        metrics?.Generated(plans.Count);
        int budget=World.stock.ammo-state.leases.Sum(x=>x.plan.cost);
        foreach(var (node,p) in plans.ToArray())
            if(p.cost>budget||state.leases.Any(x=>x.plan.node==node))plans.Remove(node);
    }
    readonly HashSet<string> started=[];
    public void Pulse(string owner,DateTimeOffset now){
        if(!Multiplayer)return;
        var lease=state.leases.FirstOrDefault(l=>l.expires>now&&l.Roster().Contains(owner));
        if(lease!=null){
            state.activity.Track(owner,lease.plan.node,now);
            if(metrics!=null&&started.Add(lease.sortie))metrics.Event(World,"first_heartbeat",lease);
        }
    }
    Impact? Score(Snapshot next,Lease lease,DateTimeOffset now)=>
        Multiplayer?next.activity.Score(lease,now):null;
    Impact? FlightImpact(Snapshot next,Lease lease,DateTimeOffset now,bool win){
        var impact=Score(next,lease,now);
        if(lease.allocation is {} allocation){
            var original=impact??new Impact(1,1,1,1);
            impact=original with{weight=original.weight*allocation.percent/100};
            var fleet=next.world.fleet!;
            fleet.Limit(Fleet.Capacity(next.world.nodes.Values.Count(n=>n.control>=50)));
            fleet.Apply(allocation,lease.plan.node,win,MissionGrade(lease.plan));
        }
        return impact;
    }
    void Retire(Snapshot next,Lease lease,string reason,DateTimeOffset now){
        next.leases.Remove(lease);
        metrics?.Event(next.world,reason,lease);
        var p=lease.plan;
        if(config.timeout_outcome=="failed"){
            var loss=new Result(p.mission_id,p.file_hash,lease.sortie,false,0,0);
            var report=director.Settle(next.world,p,loss,FlightImpact(next,lease,now,false));
            next.world.reports[^1]=report with{reason=reason};
            next.squadrons.Credit(lease.Roster().Select(PilotKey),report);
        }else if(!Multiplayer)next.world.discarded.Add(p.node);
    }
    void Archive(){
        var folder=Path.GetDirectoryName(file)!;
        var archive=StatePaths.Under(folder,"archive");
        Directory.CreateDirectory(archive);
        var raw=Json.Encode(state with{squadrons=new SquadronBoard()});
        string body=Json.Encode(new Envelope(raw,Json.Hex(Mac(raw))));
        Json.Store(StatePaths.Under(archive,World.campaign+".json"),body);
        Json.Store(StatePaths.Under(folder,"last-war.json"),body);
    }
    void UpdateFinal(Snapshot next,DateTimeOffset now){
        if(next.world.final_until is not {} limit)return;
        if(next.leases.Count==0){Finish(next,now);return;}
        var expiry=next.leases.Max(l=>l.expires);
        if(expiry<limit)next.world.final_until=expiry;
    }
    void Finish(Snapshot next,DateTimeOffset now){
        var w=next.world;
        if(next.leases.Count!=0)throw new InvalidOperationException("Pending final operations");
        w.final_until=null;
        w.turn++;
        director.Decide(w);
        if(w.outcome==""){
            w.day++;
            w.deadline=now.AddMinutes(config.minutes_per_day);
        }else{
            flights.Clear();selections.Clear();
            if(config.restart_minutes>0)w.restart_at=now.AddMinutes(config.restart_minutes);
        }
    }
    public void Tick(DateTimeOffset now){
        ExpireHolds(now);
        if(World.final_until is {} end){
            if(now<end&&state.leases.Count>0&&state.leases.All(l=>l.expires>now))return;
            var pending=Json.Clone(state);
            foreach(var l in pending.leases.Where(l=>l.expires<=now||now>=end).ToArray())
                Retire(pending,l,l.expires<=now?"timeout":"final_timeout",now);
            UpdateFinal(pending,now);
            Save(pending);
            Refresh();
            return;
        }
        if(World.outcome!=""){
            if(config.restart_minutes==0){
                if(World.restart_at!=null){
                    var manual=Json.Clone(state);
                    manual.world.restart_at=null;
                    Save(manual);
                }
                return;
            }
            if(World.restart_at==null){
                var finished=Json.Clone(state);
                finished.world.restart_at=now.AddMinutes(config.restart_minutes);
                Save(finished);
            }
            if(now<World.restart_at)return;
            Archive();
            var previous=spec;
            if(alternate!=null)SelectScenario(spec==primary?alternate:primary);
            try{Save(Fresh(now));}
            catch{SelectScenario(previous);throw;}
            if(alternate!=null)Console.WriteLine($"New war • {Title}");
            flights.Clear();selections.Clear();
            Refresh();
            return;
        }
        if(World.deadline>now&&state.leases.All(x=>x.expires>now))return;
        if(!Multiplayer&&state.leases.Count>0&&state.leases.All(x=>x.expires>now))return;
        var next=Json.Clone(state);
        foreach(var lease in next.leases.Where(x=>x.expires<=now).ToArray())Retire(next,lease,"timeout",now);
        if(next.world.deadline<=now&&(Multiplayer||next.leases.Count==0)){
            next.activity.NewDay();
            director.Advance(next.world,next.leases.Select(l=>l.plan.node).ToHashSet());
            next.streams.Clear();
            if(next.world.outcome!=""){
                if(next.leases.Count>0&&config.final_minutes>0){
                    next.world.outcome="";
                    var limit=now.AddMinutes(config.final_minutes);
                    var last=next.leases.Max(l=>l.expires);
                    next.world.final_until=last<limit?last:limit;
                }else{
                    if(next.leases.Count>0){
                        next.world.outcome="";
                        foreach(var l in next.leases.ToArray())Retire(next,l,"final_timeout",now);
                        Finish(next,now);
                    }else{
                        if(config.restart_minutes>0)next.world.restart_at=now.AddMinutes(config.restart_minutes);
                        flights.Clear();selections.Clear();
                    }
                }
            }
            // Never simulate unattended days in a burst on restart.
            next.world.deadline=now.AddMinutes(config.minutes_per_day);
        }
        Save(next); Refresh();
    }
    // A temporary link to one server-generated mission. The host's ordinary
    // campaign lease is the only durable reservation and pays the cost once.
    sealed class Flight(string owner,string mission,string code,string proof){
        public readonly string Owner=owner, Mission=mission, Code=code, Proof=proof;
        public readonly HashSet<string> Pilots=[owner];
        public readonly Dictionary<string,int> Peers=new(){{owner,1}};
        public DateTimeOffset Expires;
    }
    readonly Dictionary<string,Flight> flights=new();
    Plan? SharedPlan(Flight f,DateTimeOffset now){
        var active=state.leases.FirstOrDefault(l=>l.owner==f.Owner&&l.plan.mission_id==f.Mission);
        if(active!=null)return active.plan;
        if(now>=f.Expires||now>=World.deadline)return null;
        return OffersFor(f.Owner).Values.FirstOrDefault(p=>p.mission_id==f.Mission);
    }
    Flight? Membership(string owner,DateTimeOffset now){
        foreach(var f in flights.Values.ToArray())
            if(SharedPlan(f,now)==null)flights.Remove(f.Code);
        return flights.Values.FirstOrDefault(f=>f.Pilots.Contains(owner));
    }
    // The authenticated owner is resolved by the server. Never accept a pilot ID from a flight leader.
    internal bool? StockChoice(string owner)=>state.squadrons.pilots.GetValueOrDefault(PilotKey(owner))?.director_stock;
    void RememberStock(string owner,bool? enabled){
        if(enabled==null)return;
        var key=PilotKey(owner);
        if(!enabled.Value)selections.Remove(owner);
        if(World.phase!="active" || StockChoice(owner)==enabled)return;
        var board=Json.Clone(state.squadrons);
        if(!board.pilots.ContainsKey(key)){
            if(board.pilots.Count>=512)return;
            board.Edit(key,new(World.campaign,""));
        }
        board.pilots[key].director_stock=enabled;
        Save(state with{squadrons=board});
    }
    public object Team(string owner,TeamRequest request,DateTimeOffset now,bool? stockChoice=null){
        Tick(now);
        if(state.leases.Any(l=>l.owner==owner))throw new InvalidOperationException("Finish the active sortie first");
        RememberStock(owner,stockChoice);
        var current=Membership(owner,now);
        Flight? target=null;
        if(request.action is "share" or "join" && !System.Text.RegularExpressions.Regex.IsMatch(request.proof??"", @"\A[a-f0-9]{64}\z"))
            throw new InvalidOperationException("Lobby verification required");
        if(World.phase!="active"&&request.action!="leave")throw new InvalidOperationException("Board closed");
        if(request.action=="supply"){
            if(!config.player_supply||state.leases.Any(l=>l.Roster().Contains(owner)))
                throw new InvalidOperationException("Supply unavailable");
            if(request.supply is {} choice){
                if(StockChoice(owner)==false)throw new InvalidOperationException("Enable director stock in F7 first");
                if(choice.wings?.Length>8)throw new InvalidOperationException("Invalid wing");
                // Validate the entire replacement before touching the existing hold.
                // A rejected gun change must leave both the aircraft and old fit reserved.
                var inventory=World.fleet??=NewFleet();
                var others=OtherHolds([owner]).ToArray();
                if(choice.emergency&&!Fleet.Empty(inventory.Available(state.leases,others)))
                    throw new InvalidOperationException("Stock restored. Choose a stocked aircraft.");
                inventory.Allocate(new(){{1,choice}},1,state.leases,others);
                selections[owner]=new(World.campaign,Json.Clone(choice),Json.Random(),now+HoldWindow);
            }else if(request.hold==null)selections.Remove(owner);
            else Hangar(owner,request.hold,false,now);
            return Board(owner,now,null);
        }
        if(request.action=="share"){
            if(now>=World.deadline||!OffersFor(owner).Values.Any(p=>p.mission_id==request.mission_id))
                throw new InvalidOperationException("Choose an available operation");
            if(current?.Owner==owner&&current.Mission==request.mission_id&&current.Proof==request.proof)return Board(owner,now,null);
            if(flights.Count>=256)throw new InvalidOperationException("Too many active teams");
            target=new(owner,request.mission_id!,Json.Random(6),request.proof!){Expires=now.AddMinutes(config.grace_minutes)};
            flights.Add(target.Code,target);
        }else if(request.action=="join"){
            if(!flights.TryGetValue(request.code??"",out target)||target.Proof!=request.proof||request.mission_id!=null&&target.Mission!=request.mission_id)throw new InvalidOperationException("Invalid or expired team code");
            if(target==current)return Board(owner,now,null);
            if(target.Pilots.Count>=8)throw new InvalidOperationException("Team full");
        }else if(request.action!="leave")throw new InvalidOperationException("Unknown team action");
        if(request.action=="leave"){
            selections.Remove(owner);
            if(current?.Owner==owner)
                foreach(var pilot in current.Pilots)selections.Remove(pilot);
        }
        if(current?.Owner==owner)flights.Remove(current.Code);
        else { current?.Pilots.Remove(owner);current?.Peers.Remove(owner); }
        if(target!=null&&request.action=="join"&&request.peer>1)target.Peers[owner]=request.peer;
        target?.Pilots.Add(owner);
        return Board(owner,now,null);
    }
    // Accepting an operation publishes the file. Reserve still owns launch and stock.
    readonly Dictionary<string,(string mission,DateTimeOffset until)> accepted=[];
    public object Accept(string owner,string mission,DateTimeOffset now){
        Tick(now);
        var flight=Membership(owner,now);
        var plan=flight==null?OffersFor(owner).Values.FirstOrDefault(p=>p.mission_id==mission):SharedPlan(flight,now);
        if(World.phase!="active"||plan==null||plan.mission_id!=mission||
           (flight==null&&now>=World.deadline)||state.leases.Any(l=>l.owner==owner))
            throw new InvalidOperationException("Offer unavailable");
        if(accepted.Count>=512){
            foreach(var key in accepted.Where(x=>x.Value.until<=now).Select(x=>x.Key).ToArray())accepted.Remove(key);
            if(accepted.Count>=512&&!accepted.ContainsKey(owner))throw new InvalidOperationException("Dispatch full");
        }
        accepted[owner]=(mission,World.deadline);
        return Board(owner,now,null);
    }
    public object Board(string owner,DateTimeOffset now,string? known,long? roster=null,bool? stockChoice=null){
        Tick(now);
        RememberStock(owner,stockChoice);
        var w=World;
        var key=PilotKey(owner);
        if(w.phase=="active"&&!state.squadrons.pilots.ContainsKey(key)&&state.squadrons.pilots.Count<512){
            var board=Json.Clone(state.squadrons);
            board.Edit(key,new(w.campaign,""));
            Save(state with{squadrons=board});
        }
        var flight=Membership(owner,now);
        var visible=now>=w.deadline?new Dictionary<string,Plan>():OffersFor(owner);
        TeamView? team=null;
        if(flight!=null){
            var shared=SharedPlan(flight,now)!;
            team=new(flight.Code,shared.node,shared.mission_id,flight.Owner==owner,flight.Pilots.Count);
            if(w.phase=="active")visible=new(){[shared.node]=shared};
        }
        var server_id=generator.ServerId;
        object? supply=null;
        if(config.player_supply){
            var fleet=w.fleet??=NewFleet();
            int allied=w.nodes.Values.Count(n=>n.control>=50);
            int capacity=Fleet.Capacity(allied);
            // Schedule against the full board, never a guest's single shared mission.
            // A pilot already in combat has no visible offers and cannot clear the board.
            if(flight==null&&w.phase=="active"&&now<w.deadline&&!state.leases.Any(l=>l.owner==owner)){
                var grades=visible.ToDictionary(x=>x.Key,x=>MissionGrade(x.Value));
                foreach(var lease in state.leases)
                    grades[lease.plan.node]=Math.Max(grades.GetValueOrDefault(lease.plan.node),MissionGrade(lease.plan));
                if(fleet.Schedule(grades,capacity))Save(state);
            }
            var choices=Choices(flight?.Pilots??[owner],flight?.Peers,now);
            int humans=flight?.Pilots.Count??1;
            var launched=state.leases.FirstOrDefault(l=>l.Roster().Contains(owner))?.allocation;
            // Keep the holder's own copies usable in their editor, even at zero free stock.
            var others=OtherHolds([owner]).ToArray();
            selections.TryGetValue(owner,out var mine);
            var holds=OtherHolds([]).ToArray();
            var available=fleet.Available(state.leases,others);
            bool emergency=mine?.choice.emergency==true||Fleet.Empty(available);
            supply=new{emergency=emergency?Fleet.Starter:null,global_stock=new{available=fleet.Available(state.leases,holds),guns=fleet.AvailableGuns(state.leases,holds)},available,guns=fleet.AvailableGuns(state.leases,others),upgrades=emergency?new List<string>():fleet.upgrades,
                allied,capacity,orders=fleet.orders.Take(capacity).ToArray(),order=capacity==0?null:fleet.order,fleet.previous,
                model=mine?.choice.model,hold=mine?.id,loadout=mine?.choice,hold_seconds=(int)HoldWindow.TotalSeconds,
                percent=launched?.percent??Fleet.Rate(choices.Count,humans),
                order_percent=launched==null?Fleet.OrderRate(choices.Count,humans):launched.order_percent??launched.percent};
        }
        string? selected=accepted.TryGetValue(owner,out var choice)?choice.mission:null;
        if(selected!=null&&!visible.Values.Any(p=>p.mission_id==selected)){
            accepted.Remove(owner);
            selected=null;
        }
        var rev=Json.Digest(Json.Encode(new{selected,supply,server_id,config.mode,specialHp,squadronNames,stream=Multiplayer?Stream(owner):"",team,w.campaign,w.turn,final_count=w.final_until!=null?state.leases.Count:0,w.final_until,w.restart_at,w.discarded,claims=state.leases.Where(x=>!Multiplayer||x.owner==owner||x.owner==flight?.Owner).Select(x=>x.sortie),closed=now>=w.deadline}))[..20];
        var end=w.final_until??(w.outcome==""?w.deadline:w.restart_at??now);
        double remaining=Math.Max(0,(end-now).TotalSeconds);
        var validUntil=w.deadline;
        int offer_day=w.day;
        long offer_deadline=w.deadline.ToUnixTimeMilliseconds();
        if(flight!=null){
            var lease=state.leases.FirstOrDefault(l=>l.owner==flight.Owner&&l.plan.mission_id==flight.Mission);
            if(lease!=null&&lease.plan.day>0){
                offer_day=lease.plan.day;
                offer_deadline=lease.plan.deadline;
            }
            validUntil=lease?.expires??(flight.Expires<w.deadline?flight.Expires:w.deadline);
        }
        var offer_seconds=visible.Count==0?0:Math.Max(0,(validUntil-now).TotalSeconds);
        if(rev==known){
            if(roster!=null&&roster!=state.squadrons.revision)
                return new{rev,remaining,offer_seconds,server_id,war_id=w.campaign,squadrons=state.squadrons.View(PilotKey(owner),squadronNames)};
            return new{rev,remaining,offer_seconds,server_id,war_id=w.campaign};
        }
        var picture=new Theater(spec,w);
        IEnumerable<Report> reports=Multiplayer?w.reports.TakeLast(64):w.reports;
        if(spec.intelligence!=null)reports=reports.Select(Theater.Debrief);
        return new{rev,remaining,offer_seconds,specialHp,squadrons=state.squadrons.View(PilotKey(owner),squadronNames),config.mode,offer_day,offer_deadline,server_id,war_id=w.campaign,timeout_seconds=config.grace_minutes*60,team,spec=picture.PublicRules(),maps,world=new{supply,w.inventory_losses,w.reaver_pressure,w.campaign,w.day,w.turn,w.phase,w.reason,pending_flights=state.leases.Count,advance=w.nodes.Keys.ToDictionary(k=>k,k=>director.Readiness(w,picture,k)),conditions=new{config.victory_on_clear,config.defeat_on_base_loss,config.defeat_on_exhaustion,config.reclaim,config.repeat_waves},config.restart_minutes,w.final_until,w.outcome,w.restart_at,w.player_node,w.stock,w.totals,nodes=picture.Nodes(),w.held,w.played,w.discarded,w.contributions,reports=reports.ToList(),report_count=w.reports.Count,wins=w.reports.Count(r=>r.win),history=w.history.Select(f=>picture.PublicFront(f)),front=picture.PublicFront(w.front),calendar=spec.calendar},
            briefings=visible.ToDictionary(pair=>pair.Key,pair=>picture.Intel(pair.Value)),
            plans=visible.Where(pair=>pair.Value.mission_id==selected).ToDictionary(pair=>pair.Key,pair=>picture.Brief(pair.Value)),forecasts=director.Intentions(w).Where(picture.Visible),
            busy=state.leases.Where(l=>!Multiplayer||l.owner==owner).Select(l=>l.plan.node),mine=state.leases.Where(l=>l.owner==owner).Select(l=>l.sortie)};
    }
    public Lease Reserve(string owner,Claim request,DateTimeOffset now,bool? stockChoice=null){
        Tick(now);
        RememberStock(owner,stockChoice);
        var flight=Membership(owner,now);
        if(flight!=null&&(flight.Owner!=owner||flight.Mission!=request.mission_id))
            throw new InvalidOperationException("Only the flight leader can claim the shared mission");
        var existing=state.leases.FirstOrDefault(x=>x.owner==owner);
        if(existing!=null&&existing.sortie==request.sortie_id&&existing.plan.mission_id==request.mission_id&&request.file_hash==existing.plan.file_hash)return existing;
        if(World.phase!="active")throw new InvalidOperationException("Board closed");
        var p=OffersFor(owner).Values.FirstOrDefault(x=>x.mission_id==request.mission_id&&x.file_hash==request.file_hash);
        if(existing!=null||now>=World.deadline||p==null||!Guid.TryParseExact(request.sortie_id,"N",out _)||
           state.leases.Any(x=>x.sortie==request.sortie_id)||World.reports.Any(x=>x.sortie_id==request.sortie_id))
            throw new InvalidOperationException("Offer unavailable");
        foreach(var (id,e) in spec.extensions)
            if(e.enabled&&e.required&&request.extensions?.Contains(id)!=true)throw new InvalidOperationException("Missing required integration "+id);
        string[] roster=flight?.Pilots.ToArray()??[owner];
        if(Multiplayer&&state.leases.Any(l=>l.Roster().Intersect(roster).Any()))
            throw new InvalidOperationException("Pilot already deployed");
        var lease=new Lease(owner,p,now.AddMinutes(config.grace_minutes),request.sortie_id,Multiplayer?roster:null,flight==null?null:new(flight.Peers));
        if(config.player_supply){
            var fleet=World.fleet??=NewFleet();
            if(request.hold!=null&&(!selections.TryGetValue(owner,out var mine)||mine.id!=request.hold))
                throw new InvalidOperationException("Hangar reservation expired. Confirm the loadout again.");
            var requests=Choices(roster,flight?.Peers,now);
            var allocation=fleet.Allocate(requests,roster.Length,state.leases,OtherHolds(roster));
            lease=lease with{allocation=allocation with{objective=fleet.Ticket(p.node)}};
        }
        var next=Json.Clone(state);next.leases.Add(lease);
        if(Multiplayer)foreach(var id in roster)next.activity.Track(id,p.node,now);
        if(Multiplayer)next.streams[owner]=checked(next.streams.GetValueOrDefault(owner)+1);
        Save(next);
        foreach(var id in roster)selections.Remove(id);
        if(Multiplayer)issued.Remove(owner);
        else Refresh();
        return lease;
    }
    public void Cancel(string owner,string sortie,DateTimeOffset now){
        Tick(now);
        var next=Json.Clone(state);
        var lease=next.leases.FirstOrDefault(x=>x.owner==owner&&x.sortie==sortie);
        if(lease==null)return;
        Retire(next,lease,"aborted",now);
        UpdateFinal(next,now);
        Save(next);Refresh();Tick(now);
    }
    internal static Result ApplyReaverParticipation(World world,Lease lease,Result result,Config rules){
        // Use the launch reservation, since pilots can change their F7 choice after landing.
        var peers=lease.peers??new Dictionary<string,int>{{lease.owner,1}};
        var humans=lease.Roster().Select(id=>peers.GetValueOrDefault(id))
            .Where(peer=>peer>0).GroupBy(peer=>peer).Where(group=>group.Count()==1)
            .Select(group=>group.Key).ToHashSet();
        bool UsesStock(int peer)=>lease.allocation?.seats.ContainsKey(peer)==true;
        var lost=result.lost_peers??[];
        if(lost.Length>8)throw new InvalidOperationException("Invalid losses");
        var confirmed=lost.Where(humans.Contains).Distinct().ToArray();
        int removed=confirmed.Length>0 && lease.allocation is {} assigned
            ? world.fleet!.Losses(assigned,confirmed) : 0;
        world.inventory_losses+=removed;
        int personalLosses=confirmed.Count(peer=>!UsesStock(peer));
        world.reaver_pressure=Math.Min(60,world.reaver_pressure+rules.reaver_loss_percent*(removed+2*personalLosses));

        // Contact is flight-wide. A matched stock pilot must participate to claim it.
        bool eligible=UsesStock(1) && humans.Contains(1) ||
            result.pilot_rows?.Any(row=>row!=null && humans.Contains(row.peer) && UsesStock(row.peer))==true;
        return result with{intercepted=result.intercepted && eligible};
    }
    public Report Submit(string owner,Result r,DateTimeOffset now){
        var active=state.leases.Find(l=>l.owner==owner&&l.sortie==r.sortie_id);
        try{
            var report=Apply(owner,r,now);
            return spec.intelligence==null?report:Theater.Debrief(report);
        }
        catch(InvalidOperationException ex){
            string reason=ex.Message switch{
                "War ended"=>"war_ended","Sortie retired"=>"retired","No active reservation"=>"no_reservation",
                "Invalid or stale result"=>"invalid_result",_=>"conflict"};
            if(active!=null&&active.expires<=now)reason="expired";
            metrics?.Event(World,"result_rejected",active,reason,r.sortie_id);
            throw;
        }
    }
    Report Apply(string owner,Result r,DateTimeOffset now){
        Tick(now);
        var prior=World.reports.FirstOrDefault(x=>x.sortie_id==r.sortie_id&&x.mission_id==r.mission_id);
        if(prior?.reason!=null)throw new InvalidOperationException("Sortie retired");
        // Old saves have no digest on settled reports. New retries must
        // match the same file even after the lease has been consumed.
        if(prior?.file_hash is {} hash&&hash!=r.file_hash)
            throw new InvalidOperationException("Invalid or stale result");
        if(prior!=null)return prior;
        if(World.outcome!="")throw new InvalidOperationException("War ended");
        var lease=state.leases.FirstOrDefault(x=>x.owner==owner&&x.sortie==r.sortie_id)??throw new InvalidOperationException("No active reservation");
        if(lease.plan.mission_id!=r.mission_id||lease.plan.file_hash!=r.file_hash)
            throw new InvalidOperationException("Invalid or stale result");
        var next=Json.Clone(state);
        var personal=PersonalScores(lease,r);
        // Unscouted clients have no sector total to cap observed kills against.
        if(spec.intelligence!=null&&r.beta==r.flight_kills&&r.beta>lease.plan.beta&&r.beta<=1000000)
            r=r with{beta=lease.plan.beta,flight_kills=lease.plan.beta};
        r=ApplyReaverParticipation(next.world,lease,r,config);
        var impact=FlightImpact(next,lease,now,r.win);
        var report=director.Settle(next.world,lease.plan,r,impact);
        // An accepted result authenticates the submitting pilot even without a HUD row.
        // Only matched human rows establish wing participation and individual kills.
        next.squadrons.Credit(personal.Keys.Append(PilotKey(owner)),report,personal);
        next.leases.RemoveAll(x=>x.sortie==lease.sortie);
        UpdateFinal(next,now);
        Save(next);Refresh();Tick(now);
        return report;
    }
    public void Dispose()=>ownerLock.Dispose();
}
