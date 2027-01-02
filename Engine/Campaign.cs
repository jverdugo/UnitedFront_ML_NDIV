using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

record TeamRequest(string action,string? mission_id=null,string? code=null,string? proof=null,int peer=0,Requisition? supply=null,string? campaign=null,string? research=null);
record TeamView(string code,string node,string mission_id,bool leader,int members,int[]? tracked_peers=null);
record Claim(string mission_id,string file_hash,string sortie_id,string[]? extensions=null,int[]? wing_peers=null,Requisition? loadout=null);
record Snapshot(World world,List<Lease> leases,string rules){
    public int dispatchSerial;
    public HashSet<string> metalRequests=new();
    public Dictionary<string,int> variantSteps=new();
    public Dictionary<string,SurveyUse[]> terrainHistory=new();
    public Dictionary<string,long> streams=new();
    public Participation activity=new();
    public Dictionary<string,string> lastSector=new();
    // Private campaign-scoped HMACs, never serialized in public reports.
    public Dictionary<string,string> resultOwners=new();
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
    internal Dictionary<string,Plan> OffersFor(string owner,bool practice=false){
        if(World.phase!="active")return [];
        var board=plans;
        if(Multiplayer){
            if(state.leases.Any(l=>l.owner==owner))return [];
            if(!issued.TryGetValue(owner,out board)){
                if(issued.Count>=256)issued.Clear();
                issued[owner]=board=generator.Orders(World,Stream(owner));
                metrics?.Generated(board.Count);
            }
        }
        // Never write an individual dispatch back to the shared solo template.
        // Solo retains its normal budget and sector locks. Multiplayer can keep
        // loading an accepted operation across another wing's settlement.
        if(!practice&&accepted.TryGetValue(owner,out var dispatch)&&dispatch.launch is {} pinned&&
           dispatch.until==World.deadline&&World.nodes.ContainsKey(pinned.node)&&
           (Multiplayer||board.GetValueOrDefault(pinned.node)?.mission_id==dispatch.source?.mission_id)){
            board=new(board){[pinned.node]=pinned};
            if(Multiplayer)generator.EnsureSupply(World,board,Stream(owner),pinned:pinned.node);
        }
        return board;
    }
    // A short-lived reaction shared by everyone viewing this campaign.
    readonly Queue<DateTimeOffset> recentVotes=new();
    string votingCampaign="";
    bool Tired(DateTimeOffset now){
        if(votingCampaign!=World.campaign){
            votingCampaign=World.campaign;
            recentVotes.Clear();
        }
        while(recentVotes.TryPeek(out var time)&&now-time>=TimeSpan.FromSeconds(60))recentVotes.Dequeue();
        return recentVotes.Count>=5;
    }
    // Preferences never debit inventory. Each lobby checks only its own human seats.
    readonly Dictionary<string,Requisition> selections=[];
    Dictionary<int,Requisition> Choices(IEnumerable<string> pilots,Dictionary<string,int>? peers,string? leader=null,Requisition? launchFit=null){
        Dictionary<int,Requisition> choices=[];
        int seat=0;
        foreach(var id in pilots){
            seat++;
            if(((id==leader?launchFit:null)??selections.GetValueOrDefault(id)) is {} entry){
                int peer=peers?.GetValueOrDefault(id)??1;
                if(peer<=0||choices.ContainsKey(peer))peer=-seat;
                choices.Add(peer,entry);
            }
        }
        return choices;
    }
    public World World=>state.world;
    public IReadOnlyDictionary<string,Plan> Offers=>plans;
    // Prior releases included radio text in the rule fingerprint. Match only the
    // shipped layouts with identical scenario, terrain and all shared translations.
    internal static bool PriorRadioCatalog(string saved,Scenario spec,Dictionary<string,Terrain> maps,Dictionary<string,string> current,string locale){
        if(current.ContainsKey("metalNotice")){
            var beforeMetal=new Dictionary<string,string>(current);
            beforeMetal.Remove("metalNotice");
            if(saved==Json.Digest(Json.Encode(new{spec,maps,language=beforeMetal}))||
               PriorRadioCatalog(saved,spec,maps,beforeMetal,locale))return true;
        }
        // 0.200.0 before the cull hotfix. Match the complete previous fingerprint.
        if(locale is "en" or "es" && current.ContainsKey("cullOrder") && current.ContainsKey("cullContact")){
            var beforeCull=new Dictionary<string,string>(current){
                ["cullOrder"]=locale=="es"?"Caza Reaver / intercepta R1-R4 a 900 m al marcarse":"Reaver cull / intercept R1-R4 within 900 m when marked",
                ["cullContact"]=locale=="es"?"Caza Reaver completada / continúa la misión principal":"Reaver cull complete / continue primary mission"
            };
            if(saved==Json.Digest(Json.Encode(new{spec,maps,language=beforeCull})))return true;
        }
        // Accept the two earlier catalogs: before Marrow and while it was in rotation.
        // Preserve every other field, including the map and language ordering.
        if(maps.ContainsKey("marrow")&&maps.TryGetValue("basin",out var basin)&&!basin.attacks.Contains("marrow")){
            var previous=new Dictionary<string,Terrain>(maps);
            previous["basin"]=basin with{attacks=[..basin.attacks,"marrow"]};
            if(saved==Json.Digest(Json.Encode(new{spec,maps=previous,language=current})))return true;
            previous["basin"]=basin;
            previous.Remove("marrow");
            if(saved==Json.Digest(Json.Encode(new{spec,maps=previous,language=current}))||
                PriorRadioCatalog(saved,spec,previous,current,locale))return true;
        }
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
    readonly int maxSquadrons,maxSquadronPngKb;
    readonly Dictionary<string,int> specialHp;
    public Campaign(string folder,Config cfg,Scenario scenario,Dictionary<string,Terrain> terrain,Dictionary<string,string> language,DateTimeOffset now,ServerTelemetry? metrics=null,string[]? names=null,Scenario? alternate=null,Dictionary<string,int>? health=null,int maxSquadrons=SquadronBoard.DefaultLimit,int maxSquadronPngKb=SquadronBoard.DefaultPngKb){
        this.maxSquadronPngKb=maxSquadronPngKb;
        this.maxSquadrons=maxSquadrons;
        specialHp=Setup.Health(health);
        squadronNames=SquadronBoard.Names(names);
        this.metrics=metrics;
        cfg.ValidateMissions();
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
        generator=new(spec,maps,language,secret,cfg.language,cfg);director=new(spec,Multiplayer,cfg);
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
            if(World.reaver_pressure>config.reaver_cap_percent){
                World.reaver_pressure=config.reaver_cap_percent;
                Save(state);
            }
            if(config.player_supply&&(World.fleet?.inventory_version is null or 0 ||
               World.fleet.orders.Concat(World.fleet.paused).Any(job=>job.Balance()!=job))){
                (World.fleet??=new()).Initialize(Japan);
                Save(state);
            }
            if(config.strategic&&World.command==null){
                World.command=Command.Start(World,spec);
                Save(state);
            }
            if(World.command is {} logistics&&(logistics.hubs==null||logistics.convoyUntil==0)){
                logistics.OpenRoutes(World);
                logistics.SelectHubs(World,spec);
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
        generator=new(spec,maps,radio,secret,config.language,config);
        director=new(spec,Multiplayer,config);
    }
    bool Japan=>config.scenario.StartsWith("Japan",StringComparison.OrdinalIgnoreCase)||spec.chart.StartsWith("Kyoto",StringComparison.OrdinalIgnoreCase);
    Fleet NewFleet(){
        var fleet=new Fleet();
        fleet.Initialize(Japan);
        return fleet;
    }
    // Fixed-grade templates carry the playable rank in the signed stamp.
    static int MissionGrade(Plan plan){
        using var json=JsonDocument.Parse(plan.body);
        return SupplyTech.Difficulty(Generator.Rank(json.RootElement)??"");
    }
    Snapshot Fresh(DateTimeOffset now)=>new(new World{reaver_pressure=config.reaver_start_percent,fleet=config.player_supply?NewFleet():null,deadline=now.AddMinutes(config.minutes_per_day),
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
        if(config.strategic&&next.world.command==null)next.world.command=Command.Start(next.world,spec);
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
        if(state.leases.Count>0)generator.EnsureSupply(World,plans);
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
            var fleet=next.world.fleet!;
            // Settle the issued ticket before the next board adjusts slots for lost territory.
            bool applied=fleet.Apply(allocation,lease.plan.node,win,MissionGrade(lease.plan));
            impact=original with{loadout=new(100,applied?100:0)};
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
        }else{
            if(!Multiplayer)next.world.discarded.Add(p.node);
            if(next.world.command is {} c){
                c.news.Add(new(next.world.day,reason,next.world.nodes[p.node].name,"",0,0));
                if(c.news.Count>80)c.news.RemoveAt(0);
            }
        }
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
            w.day++;w.command?.Plan(w,spec);
            w.deadline=now.AddMinutes(config.minutes_per_day);
        }else{
            flights.Clear();selections.Clear();
            if(config.restart_minutes>0)w.restart_at=now.AddMinutes(config.restart_minutes);
        }
    }
    void Fall(Snapshot next,DateTimeOffset now){
        next.leases.Clear();
        next.world.final_until=null;
        next.world.outcome="loss";next.world.reason="base_lost";
        if(config.restart_minutes>0)next.world.restart_at=now.AddMinutes(config.restart_minutes);
        flights.Clear();selections.Clear();
    }
    public void Tick(DateTimeOffset now){
        if(World.command!=null&&World.outcome==""&&World.nodes[spec.@base].control<=0){
            var lost=Json.Clone(state);
            Fall(lost,now);Save(lost);Refresh();return;
        }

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
            director.Advance(next.world,next.leases.SelectMany(l=>new[]{l.plan.node,l.plan.issue?.source??l.plan.node}).ToHashSet());
            next.streams.Clear();
            if(next.world.command!=null&&next.world.nodes[spec.@base].control<=0)Fall(next,now);
            else if(next.world.outcome!=""){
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
    public object Team(string owner,TeamRequest request,DateTimeOffset now){
        Tick(now);
        if(state.leases.Any(l=>l.owner==owner))throw new InvalidOperationException("Finish the active sortie first");
        var current=Membership(owner,now);
        Flight? target=null;
        if(request.action is "share" or "join" && !System.Text.RegularExpressions.Regex.IsMatch(request.proof??"", @"\A[a-f0-9]{64}\z"))
            throw new InvalidOperationException("Lobby verification required");
        if(World.phase!="active"&&request.action!="leave")throw new InvalidOperationException("Board closed");
        if(request.action=="vote"){
            var pilot=PilotKey(owner);
            if(!config.player_supply||World.fleet is not {} fleet||request.campaign!=World.campaign||
               request.research==null||now>=World.deadline||!state.squadrons.pilots.ContainsKey(pilot)||
               state.leases.Any(l=>l.Roster().Contains(owner)))throw new InvalidOperationException("Voting unavailable");
            if(fleet.Vote(pilot,request.research)){
                Save(state);
                if(request.research!=""){
                    Tired(now);
                    if(recentVotes.Count==5)recentVotes.Dequeue();
                    recentVotes.Enqueue(now);
                }
            }
            return Board(owner,now,null);
        }
        if(request.action=="supply"){
            if(!config.player_supply||state.leases.Any(l=>l.Roster().Contains(owner)))
                throw new InvalidOperationException("Supply unavailable");
            if(request.supply is {} choice){
                var inventory=World.fleet??=NewFleet();
                inventory.Allocate(new(){{1,choice}});
                selections[owner]=Json.Clone(choice with{wings=null});
            }else selections.Remove(owner);
            return Board(owner,now,null);
        }
        if(request.action=="share"){
            if(now>=World.deadline||!OffersFor(owner).Values.Any(p=>p.mission_id==request.mission_id))
                throw new InvalidOperationException("Choose an available operation");
            if(current?.Owner==owner&&current.Mission==request.mission_id&&current.Proof==request.proof)return Board(owner,now,null);
            if(flights.Count>=256)throw new InvalidOperationException("Too many active teams");
            if(accepted.TryGetValue(owner,out var dispatch)&&dispatch.mission==request.mission_id){
                if(dispatch.lobby!=null&&dispatch.lobby!=request.proof)
                    throw new InvalidOperationException("Accept a new operation for this lobby");
                accepted[owner]=dispatch with{lobby=request.proof};
            }
            target=new(owner,request.mission_id!,Json.Random(6),request.proof!){Expires=now.AddMinutes(config.grace_minutes)};
            flights.Add(target.Code,target);
        }else if(request.action=="join"){
            if(!flights.TryGetValue(request.code??"",out target)||target.Proof!=request.proof||request.mission_id!=null&&target.Mission!=request.mission_id)throw new InvalidOperationException("Invalid or expired team code");
            if(target==current)return Board(owner,now,null);
            if(Multiplayer&&state.leases.Any(l=>l.owner==target.Owner||l.Roster().Contains(owner)))
                throw new InvalidOperationException("Flight already deployed");
            if(request.peer>1&&target.Peers.ContainsValue(request.peer))throw new InvalidOperationException("Seat already registered");
            if(target.Pilots.Count>=8)throw new InvalidOperationException("Team full");
        }else if(request.action!="leave")throw new InvalidOperationException("Unknown team action");
        if(request.action=="leave"){
            selections.Remove(owner);
            if(current?.Owner==owner)
                foreach(var pilot in current.Pilots)selections.Remove(pilot);
        }
        if(current?.Owner==owner){
            flights.Remove(current.Code);
            if(request.action!="share")accepted.Remove(owner);
        }
        else { current?.Pilots.Remove(owner);current?.Peers.Remove(owner); }
        if(target!=null&&request.action=="join"&&request.peer>1)target.Peers[owner]=request.peer;
        target?.Pilots.Add(owner);
        return Board(owner,now,null);
    }
    // Accepting an operation publishes the file. Reserve still owns launch and stock.
    sealed record Dispatch(string mission,DateTimeOffset until,Plan? launch,Plan? source,string requested,string? request,string? lobby=null);
    readonly Dictionary<string,Dispatch> accepted=[];
    public object Accept(string owner,string mission,DateTimeOffset now,string? request=null,bool metalCloud=false){
        Tick(now);
        if(request!=null&&!Guid.TryParseExact(request,"N",out _))throw new InvalidOperationException("Invalid request ID");
        var flight=Membership(owner,now);
        accepted.TryGetValue(owner,out var previous);
        // An HTTP retry may still carry the pre-acceptance briefing ID.
        var lookup=previous?.requested==mission&&previous.request==request?previous.mission:mission;
        var plan=flight==null?OffersFor(owner).Values.FirstOrDefault(p=>p.mission_id==lookup):SharedPlan(flight,now);
        if(World.phase!="active"||plan==null||plan.mission_id!=lookup||
           (flight==null&&now>=World.deadline)||state.leases.Any(l=>l.owner==owner))
            throw new InvalidOperationException("Offer unavailable");
        if(accepted.Count>=512){
            foreach(var key in accepted.Where(x=>x.Value.until<=now).Select(x=>x.Key).ToArray())accepted.Remove(key);
            if(accepted.Count>=512&&!accepted.ContainsKey(owner))throw new InvalidOperationException("Dispatch full");
        }
        if(metalCloud&&(flight!=null||request==null||!config.player_supply||!config.artillery_support))
            throw new InvalidOperationException("Request Metal Cloud before sharing a mission");
        if(flight!=null){
            if(flight.Owner!=owner)accepted[owner]=new(plan.mission_id,World.deadline,null,null,mission,request);
        }else if(previous?.mission!=plan.mission_id||request!=null&&request!=previous.request){
            // Reselect from the pristine briefing, never layer events on a dispatch.
            var source=previous?.mission==plan.mission_id?previous.source??plan:plan;
            var key=PilotKey(owner);
            var step=state.variantSteps.GetValueOrDefault(key);
            int serial=checked(state.dispatchSerial+1);
            var history=state.terrainHistory.GetValueOrDefault(key)??[];
            string payment=key+"/"+request;
            if(metalCloud&&(World.fleet is not {metal_cloud:>0}||state.metalRequests.Contains(payment)))
                throw new InvalidOperationException("Metal Cloud unavailable or already issued");
            var launch=generator.Dispatch(source,World.campaign,key,serial,step,history,metalCloud);
            if(Generator.ReadUse(launch) is {} usage)history=[usage,..history.Take(11)];
            // Persist before returning any bytes so a restart cannot recycle a seed.
            // Stock and the dispatch serial commit together under the API gate.
            var dispatchState=state;
            if(metalCloud){
                dispatchState=Json.Clone(state);
                dispatchState.world.fleet!.metal_cloud--;
                dispatchState.metalRequests.Add(payment);
            }
            Save(dispatchState with{dispatchSerial=serial,variantSteps=new(state.variantSteps){[key]=step+1},
                terrainHistory=new(state.terrainHistory){[key]=history}});
            accepted[owner]=new(launch.mission_id,World.deadline,launch,source,mission,request);
        }
        return Board(owner,now,null);
    }
    // Public API clients must use the accepted file, never the briefing template.
    public void RequireDispatch(string owner,string? mission){
        if(accepted.TryGetValue(owner,out var d)&&d.launch!=null&&d.mission==mission)return;
        if(state.leases.Any(l=>l.owner==owner&&l.plan.mission_id==mission))return;
        throw new InvalidOperationException("Offer unavailable");
    }
    // Practice copies never enter accepted, so neither sharing nor claiming can
    // turn one into a war sortie. Keep one retryable copy per pilot until rollover.
    readonly Dictionary<string,Dispatch> practiceCopies=new();
    public object Board(string owner,DateTimeOffset now,string? known,long? roster=null,
                        bool practice=false,string? mission=null,string? request=null){
        Tick(now);
        var w=World;
        var key=PilotKey(owner);
        if(!practice&&w.phase=="active"&&!state.squadrons.pilots.ContainsKey(key)&&state.squadrons.pilots.Count<512){
            var board=Json.Clone(state.squadrons);
            board.Edit(key,new(w.campaign,""));
            Save(state with{squadrons=board});
        }
        var flight=practice?null:Membership(owner,now);
        var visible=now>=w.deadline?new Dictionary<string,Plan>():OffersFor(owner,practice);
        var selectionsByMode=practice?practiceCopies:accepted;
        int variantStep=practice?0:state.variantSteps.GetValueOrDefault(key);
        if(practice){
            practiceCopies.TryGetValue(owner,out var copy);
            if(copy?.until!=w.deadline||copy.source==null||
               visible.GetValueOrDefault(copy.source.node)?.mission_id!=copy.source.mission_id){
                practiceCopies.Remove(owner);
                copy=null;
            }
            if(mission!=null){
                if(!Guid.TryParseExact(request,"N",out _))throw new InvalidOperationException("Invalid request ID");
                if(copy?.request!=request||copy?.requested!=mission){
                    var source=copy?.mission==mission?copy.source:visible.Values.FirstOrDefault(p=>p.mission_id==mission);
                    if(source==null)throw new InvalidOperationException("Offer unavailable");
                    if(practiceCopies.Count>=256&&!practiceCopies.ContainsKey(owner))
                        practiceCopies.Remove(practiceCopies.Keys.First());
                    var launch=generator.Dispatch(source,w.campaign,key,Random.Shared.Next(1,90_000_001),variantStep,practice:true)
                        with{issue=null,cost=0};
                    practiceCopies[owner]=copy=new(launch.mission_id,w.deadline,launch,source,mission,request);
                }
            }
            if(copy?.launch is {} plan)visible=new(visible){[plan.node]=plan};
        }
        TeamView? team=null;
        if(flight!=null){
            var shared=SharedPlan(flight,now)!;
            team=new(flight.Code,shared.node,shared.mission_id,flight.Owner==owner,flight.Pilots.Count,
                flight.Owner==owner?flight.Peers.Values.Where(peer=>peer>1).Distinct().Order().ToArray():null);
            if(w.phase=="active")visible=new(){[shared.node]=shared};
        }
        var server_id=generator.ServerId;
        object? supply=null;
        if(!practice&&config.player_supply){
            var fleet=w.fleet??=NewFleet();
            int allied=w.nodes.Values.Count(n=>n.control>=50);
            int capacity=Fleet.Capacity(allied);
            // Schedule against the full board, never a guest's single shared mission.
            // A pilot already in combat has no visible offers and cannot clear the board.
            if(flight==null&&w.phase=="active"&&now<w.deadline&&!state.leases.Any(l=>l.owner==owner)){
                var grades=visible.ToDictionary(x=>x.Key,x=>MissionGrade(x.Value));
                // A second pilot's randomized board must not relocate an eligible
                // F4 order between acceptance and the host's launch ticket.
                foreach(var dispatch in accepted.Values)
                    if(dispatch.launch is {} pinned&&dispatch.until==w.deadline&&w.nodes.ContainsKey(pinned.node))
                        grades[pinned.node]=Math.Max(grades.GetValueOrDefault(pinned.node),MissionGrade(pinned));
                foreach(var lease in state.leases)
                    grades[lease.plan.node]=Math.Max(grades.GetValueOrDefault(lease.plan.node),MissionGrade(lease.plan));
                if(fleet.Schedule(grades,capacity,w.command?.priority,state.leases.Select(l=>l.plan.node).ToHashSet()))Save(state);
            }
            var launched=state.leases.FirstOrDefault(l=>l.Roster().Contains(owner))?.allocation;
            var available=fleet.stock;
            var guns=fleet.guns;
            bool emergency=Fleet.Empty(available);
            selections.TryGetValue(owner,out var loadout);
            string? wing_issue=null;
            if(launched==null){
                var members=flight?.Pilots.ToArray()??[owner];
                var fits=Choices(members,flight?.Peers);
                if(fits.Count!=members.Length)wing_issue="sync";
                else try{fleet.Allocate(fits);}
                catch(InvalidOperationException ex){wing_issue=ex.Message=="Gun unavailable"?"guns":"aircraft";}
            }
            supply=new{emergency=emergency?Fleet.Starter:null,global_stock=new{fleet.metal_cloud,fleet.metal_progress,config.metal_capacity,config.metal_earn_percent,metal_deliveries=(int)Math.Ceiling(100m/config.metal_earn_percent),available,guns},available,guns,upgrades=emergency?new List<string>():fleet.upgrades,
                allied,capacity,tired=Tired(now),ballot=fleet.Ballot(key),orders=fleet.orders.Take(capacity).ToArray(),order=capacity==0?null:fleet.order,fleet.previous,
                loadout,wing_issue,
                credit_locked=launched!=null,
                percent=100,order_percent=100};
        }
        string? selected=selectionsByMode.TryGetValue(owner,out var choice)?choice.mission:null;
        if(selected!=null&&!visible.Values.Any(p=>p.mission_id==selected)){
            selectionsByMode.Remove(owner);
            selected=null;
        }
        var reaver_alerts=new[]{config.reaver_watch_percent,config.reaver_high_percent,config.reaver_critical_percent};
        var rev=Json.Digest(Json.Encode(new{practice,selected,variantStep,supply,config.surface_operations,config.early_clear,config.exfiltration,w.reaver_pressure,reaver_alerts,server_id,config.mode,specialHp,squadronNames,maxSquadrons,maxSquadronPngKb,visibilityMetrics=metrics!=null,stream=Multiplayer?Stream(owner):"",team,w.campaign,w.turn,final_count=w.final_until!=null?state.leases.Count:0,w.final_until,w.restart_at,w.discarded,claims=state.leases.Where(x=>!Multiplayer||x.owner==owner||x.owner==flight?.Owner).Select(x=>x.sortie),closed=now>=w.deadline}))[..20];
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
            if(!practice&&roster!=null&&roster!=state.squadrons.revision)
                return new{practice,rev,remaining,offer_seconds,server_id,war_id=w.campaign,squadrons=CurrentRoster(owner)};
            return new{practice,rev,remaining,offer_seconds,server_id,war_id=w.campaign};
        }
        var picture=new Theater(spec,w);
        var player_node=Multiplayer&&state.lastSector.TryGetValue(key,out var last)&&w.nodes.ContainsKey(last)
            ?last:w.player_node;
        IEnumerable<Report> reports=Multiplayer?w.reports.TakeLast(64):w.reports;
        if(spec.intelligence!=null)reports=reports.Select(Theater.Debrief);
        return new{practice,rev,remaining,offer_seconds,specialHp,squadrons=practice?null:CurrentRoster(owner),config.mode,offer_day,offer_deadline,server_id,war_id=w.campaign,timeout_seconds=config.grace_minutes*60,team,spec=picture.PublicRules(),maps=generator.Catalog,world=new{player_supply=!practice&&config.player_supply,command=w.command?.View(w),supply,w.inventory_losses,w.reaver_pressure,reaver_alerts,w.campaign,w.day,w.turn,w.phase,w.reason,pending_flights=state.leases.Count,advance=w.nodes.Keys.ToDictionary(k=>k,k=>director.Readiness(w,picture,k)),conditions=new{config.victory_on_clear,config.defeat_on_base_loss,config.defeat_on_exhaustion,config.reclaim,config.repeat_waves},config.restart_minutes,w.final_until,w.outcome,w.restart_at,player_node,w.stock,w.totals,nodes=picture.Nodes(),w.held,w.played,w.discarded,w.contributions,reports=reports.ToList(),report_count=w.reports.Count,wins=w.reports.Count(r=>r.win),history=w.history.TakeLast(14).Select(f=>picture.PublicFront(f)),front=picture.PublicFront(w.front),calendar=spec.calendar},
            briefings=visible.ToDictionary(pair=>pair.Key,pair=>flight!=null||pair.Value.mission_id==selected
                ?picture.Intel(pair.Value,practice):generator.Preview(picture,pair.Value,variantStep,key,practice)),
            plans=visible.Where(pair=>pair.Value.mission_id==selected).ToDictionary(pair=>pair.Key,pair=>picture.Brief(pair.Value)),forecasts=director.Intentions(w).Where(picture.Visible),
            busy=state.leases.Where(l=>!Multiplayer||l.owner==owner).Select(l=>l.plan.node),mine=state.leases.Where(l=>!practice&&l.owner==owner).Select(l=>l.sortie)};
    }
    public Lease Reserve(string owner,Claim request,DateTimeOffset now){
        Tick(now);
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
        var observed=Multiplayer?request.wing_peers:null;
        if(observed!=null&&(observed.Length>7||observed.Any(p=>p<=1)||observed.Distinct().Count()!=observed.Length))
            throw new InvalidOperationException("Invalid human wing seats");
        // Keep only occupied seats bound to authenticated members of this flight.
        var verified=flight==null?null:observed?.Intersect(flight.Peers.Values).ToArray();
        var lease=new Lease(owner,p,now.AddMinutes(config.grace_minutes),request.sortie_id,Multiplayer?roster:null,
            flight==null?null:new(flight.Peers),launchPeers:verified);
        if(config.player_supply){
            var fleet=World.fleet??=NewFleet();
            var requests=Choices(roster,flight?.Peers,owner,request.loadout);
            if(requests.Count!=roster.Length || observed?.Any(peer=>!requests.ContainsKey(peer))==true)
                throw new InvalidOperationException("Director stock required. Every pilot must join and sync a loadout.");
            var allocation=fleet.Allocate(requests);
            lease=lease with{allocation=allocation with{objective=fleet.Ticket(p.node)}};
        }
        var next=Json.Clone(state);next.leases.Add(lease);
        if(Multiplayer)foreach(var id in roster)next.activity.Track(id,p.node,now);
        if(Multiplayer)next.streams[owner]=checked(next.streams.GetValueOrDefault(owner)+1);
        Save(next);
        foreach(var id in roster)selections.Remove(id);
        accepted.Remove(owner);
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
        // Settle only human seats recorded at launch.
        var peers=lease.peers??new Dictionary<string,int>{{lease.owner,1}};
        var humans=lease.Roster().Select(id=>peers.GetValueOrDefault(id))
            .Where(peer=>peer>0).GroupBy(peer=>peer).Where(group=>group.Count()==1)
            .Select(group=>group.Key).ToHashSet();
        bool UsesStock(int peer)=>lease.allocation?.seats.ContainsKey(peer)==true;
        var lost=result.lost_peers??[];
        if(lost.Length>8)throw new InvalidOperationException("Invalid losses");
        var confirmed=lost.Where(humans.Contains).Distinct().ToArray();
        int personalLosses=confirmed.Count(peer=>!UsesStock(peer));
        int penalties=rules.player_supply && lease.allocation!=null && world.fleet is {} pool
            ? pool.PersonalLosses(personalLosses) : 0;
        int removed=confirmed.Length>0 && lease.allocation is {} assigned
            ? world.fleet!.Losses(assigned,confirmed) : 0;
        world.inventory_losses+=removed+penalties;
        world.reaver_pressure=Math.Min(rules.reaver_cap_percent,world.reaver_pressure+rules.reaver_loss_percent*(removed+2*personalLosses));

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
        if(prior!=null){
            if(state.resultOwners.TryGetValue(r.sortie_id,out var submitter)&&submitter!=PilotKey(owner))
                throw new InvalidOperationException("Invalid or stale result");
            return prior;
        }
        if(World.outcome!="")throw new InvalidOperationException("War ended");
        var lease=state.leases.FirstOrDefault(x=>x.owner==owner&&x.sortie==r.sortie_id)??throw new InvalidOperationException("No active reservation");
        if(lease.plan.mission_id!=r.mission_id||lease.plan.file_hash!=r.file_hash)
            throw new InvalidOperationException("Invalid or stale result");
        var next=Json.Clone(state);
        var personal=PersonalScores(lease,r);
        // An accepted result authenticates the submitting pilot even without a HUD row.
        // A verified human at launch keeps the outcome even if their HUD row is lost.
        // Only PersonalScores can award kills. Never infer them from the flight total.
        var participants=personal.Keys.Append(PilotKey(owner));
        if(lease.launchPeers is {Length:>0} seats && lease.peers is {} bindings)
            participants=participants.Concat(lease.Roster().Where(id=>seats.Contains(bindings.GetValueOrDefault(id))).Select(PilotKey));
        var credited=participants.ToHashSet();
        // Unscouted clients have no sector total to cap observed kills against.
        if(spec.intelligence!=null&&r.beta==r.flight_kills&&r.beta>lease.plan.beta&&r.beta<=1000000)
            r=r with{beta=lease.plan.beta,flight_kills=lease.plan.beta};
        r=ApplyReaverParticipation(next.world,lease,r,config);
        if(Multiplayer){
            // A guest can leave the debrief or miss a presence pulse. The host's
            // matched launch seats still establish participation in this sortie.
            foreach(var pilot in lease.Roster()){
                var pilotKey=PilotKey(pilot);
                if(!credited.Contains(pilotKey))continue;
                next.activity.Track(pilot,lease.plan.node,now);
                next.lastSector[pilotKey]=lease.plan.node;
            }
        }
        var job=next.world.fleet?.orders.FirstOrDefault(j=>j.node==lease.plan.node);
        var impact=FlightImpact(next,lease,now,r.win);
        var report=director.Settle(next.world,lease.plan,r,impact);
        if(config.player_supply&&lease.allocation!=null&&r.win&&!r.pyrrhic&&(lease.plan.kind=="Escort"||lease.plan.wall_delivery))
            next.world.fleet!.EarnMetal(config);
        if(next.world.command is {} command){
            var action=command.Record(next.world,lease.plan,r,report,job);
            report=next.world.reports[^1]=report with{action=action,after=Json.Clone(next.world.nodes[lease.plan.node])};
            if(next.world.nodes[spec.@base].control<=0)Fall(next,now);
        }
        next.resultOwners[r.sortie_id]=PilotKey(owner);
        next.squadrons.Credit(credited,report,personal);
        next.leases.RemoveAll(x=>x.sortie==lease.sortie);
        UpdateFinal(next,now);
        Save(next);Refresh();Tick(now);
        return report;
    }
    public void Dispose()=>ownerLock.Dispose();
}
