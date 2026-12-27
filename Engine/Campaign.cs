using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

record TeamRequest(string action,string? mission_id=null,string? code=null,string? proof=null);
record TeamView(string code,string node,string mission_id,bool leader,int members);
record Claim(string mission_id,string file_hash,string sortie_id,string[]? extensions=null);
record Snapshot(World world,List<Lease> leases,string rules);
record Envelope(string body,string tag);
sealed class Campaign:IDisposable {
    readonly FileStream ownerLock;
    readonly string file,ruleHash;
    readonly byte[] secret;
    readonly Generator generator;
    readonly Director director;
    readonly Config config;
    readonly Scenario spec;
    readonly Dictionary<string,Terrain> maps;
    Snapshot state;
    Dictionary<string,Plan> plans=[];
    public World World=>state.world;
    public IReadOnlyDictionary<string,Plan> Offers=>plans;
    public Campaign(string folder,Config cfg,Scenario scenario,Dictionary<string,Terrain> terrain,Dictionary<string,string> language,DateTimeOffset now){
        config=cfg;spec=scenario;maps=terrain;
        spec.Validate(maps);
        if(cfg.minutes_per_day is <0.05 or >1440||cfg.grace_minutes is <1 or >1440||cfg.timeout_outcome is not ("discard" or "failed"))throw new InvalidDataException("Clock settings");
        Directory.CreateDirectory(folder);
        ownerLock=File.Open(Path.Combine(folder,"director.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        file=Path.Combine(folder,"world.json");
        string keyPath=Path.Combine(folder,"engine.key");
        if(!File.Exists(keyPath)&&!File.Exists(file))Json.Store(keyPath,Json.Random(32));
        secret=Convert.FromHexString(File.ReadAllText(keyPath));
        ruleHash=Json.Digest(Json.Encode(new{spec,maps,language}));
        generator=new(spec,maps,language,secret);director=new(spec);
        if(File.Exists(file)){
            var envelope=Json.Load<Envelope>(file);
            if(!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(envelope.tag),Mac(envelope.body)))throw new InvalidDataException("World integrity check failed");
            state=Json.Parse<Snapshot>(envelope.body);
            if(ruleHash!=state.rules)throw new InvalidDataException("Scenario, map or language changed. Use a new campaign ID or restore its configuration.");
        }else{
            state=new(new World{deadline=now.AddMinutes(config.minutes_per_day),nodes=Json.Clone(spec.nodes),stock=Json.Clone(spec.stock),player_node=spec.@base},[],ruleHash);
            Save(state);
        }
        Refresh();
        Tick(now);
    }
    byte[] Mac(string raw)=>HMACSHA256.HashData(secret,Encoding.UTF8.GetBytes(raw));
    void Save(Snapshot next){
        var raw=Json.Encode(next);
        if(File.Exists(file))File.Copy(file,file+".bak",true);
        Json.Store(file,Json.Encode(new Envelope(raw,Json.Hex(Mac(raw)))));
        state=next;
    }
    void Refresh(){
        plans=generator.Orders(World);
        int budget=World.stock.ammo-state.leases.Sum(x=>x.plan.cost);
        foreach(var (node,p) in plans.ToArray())
            if(p.cost>budget||state.leases.Any(x=>x.plan.node==node))plans.Remove(node);
    }
    void Retire(Snapshot next,Lease lease,string reason){
        next.leases.Remove(lease);
        var p=lease.plan;
        if(config.timeout_outcome=="failed"){
            var loss=new Result(p.mission_id,p.file_hash,lease.sortie,false,0,0);
            var report=director.Settle(next.world,p,loss);
            next.world.reports[^1]=report with{reason=reason};
        }else next.world.discarded.Add(p.node);
    }
    public void Tick(DateTimeOffset now){
        if(World.outcome!="")return;
        if(World.deadline>now&&state.leases.All(x=>x.expires>now))return;
        if(state.leases.Count>0&&state.leases.All(x=>x.expires>now))return;
        var next=Json.Clone(state);
        foreach(var lease in next.leases.Where(x=>x.expires<=now).ToArray())Retire(next,lease,"timeout");
        if(next.world.deadline<=now&&next.leases.Count==0){
            director.Advance(next.world);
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
        public DateTimeOffset Expires;
    }
    readonly Dictionary<string,Flight> flights=new();
    Plan? SharedPlan(Flight f,DateTimeOffset now){
        var active=state.leases.FirstOrDefault(l=>l.owner==f.Owner&&l.plan.mission_id==f.Mission);
        if(active!=null)return active.plan;
        if(now>=f.Expires||now>=World.deadline)return null;
        return plans.Values.FirstOrDefault(p=>p.mission_id==f.Mission);
    }
    Flight? Membership(string owner,DateTimeOffset now){
        foreach(var f in flights.Values.ToArray())
            if(SharedPlan(f,now)==null)flights.Remove(f.Code);
        return flights.Values.FirstOrDefault(f=>f.Pilots.Contains(owner));
    }
    public object Team(string owner,TeamRequest request,DateTimeOffset now){
        Tick(now);
        if(state.leases.Any(l=>l.owner==owner))throw new InvalidOperationException("Finish the active sortie first");
        var current=Membership(owner,now);
        Flight? target=null;
        if(request.action is "share" or "join" && !System.Text.RegularExpressions.Regex.IsMatch(request.proof??"", @"\A[a-f0-9]{64}\z"))
            throw new InvalidOperationException("Lobby verification required");
        if(request.action=="share"){
            if(now>=World.deadline||!plans.Values.Any(p=>p.mission_id==request.mission_id))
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
        if(current?.Owner==owner)flights.Remove(current.Code);
        else current?.Pilots.Remove(owner);
        target?.Pilots.Add(owner);
        return Board(owner,now,null);
    }
    public object Board(string owner,DateTimeOffset now,string? known){
        Tick(now);
        var w=World;
        var flight=Membership(owner,now);
        var visible=now>=w.deadline?new Dictionary<string,Plan>():plans;
        TeamView? team=null;
        if(flight!=null){
            var shared=SharedPlan(flight,now)!;
            team=new(flight.Code,shared.node,shared.mission_id,flight.Owner==owner,flight.Pilots.Count);
            visible=new(){[shared.node]=shared};
        }
        var rev=Json.Digest(Json.Encode(new{team,w.campaign,w.turn,w.discarded,claims=state.leases.Select(x=>x.sortie),closed=now>=w.deadline}))[..20];
        double remaining=Math.Max(0,(w.deadline-now).TotalSeconds);
        if(rev==known)return new{rev,remaining};
        return new{rev,remaining,timeout_seconds=config.grace_minutes*60,team,spec,maps,world=new{w.campaign,w.day,w.turn,w.outcome,w.player_node,w.stock,w.totals,w.nodes,w.held,w.played,w.discarded,w.reports,w.history,w.front,calendar=spec.calendar},
            plans=visible,forecasts=director.Intentions(w),
            busy=state.leases.Select(l=>l.plan.node),mine=state.leases.Where(l=>l.owner==owner).Select(l=>l.sortie)};
    }
    public Lease Reserve(string owner,Claim request,DateTimeOffset now){
        Tick(now);
        var flight=Membership(owner,now);
        if(flight!=null&&(flight.Owner!=owner||flight.Mission!=request.mission_id))
            throw new InvalidOperationException("Only the flight leader can claim the shared mission");
        var existing=state.leases.FirstOrDefault(x=>x.owner==owner);
        if(existing!=null&&existing.sortie==request.sortie_id&&existing.plan.mission_id==request.mission_id&&request.file_hash==existing.plan.file_hash)return existing;
        var p=plans.Values.FirstOrDefault(x=>x.mission_id==request.mission_id&&x.file_hash==request.file_hash);
        if(existing!=null||now>=World.deadline||p==null||!Guid.TryParseExact(request.sortie_id,"N",out _)||
           state.leases.Any(x=>x.sortie==request.sortie_id)||World.reports.Any(x=>x.sortie_id==request.sortie_id))
            throw new InvalidOperationException("Offer unavailable");
        foreach(var (id,e) in spec.extensions)
            if(e.enabled&&e.required&&request.extensions?.Contains(id)!=true)throw new InvalidOperationException("Missing required integration "+id);
        var lease=new Lease(owner,p,now.AddMinutes(config.grace_minutes),request.sortie_id);
        var next=Json.Clone(state);next.leases.Add(lease);
        Save(next);Refresh();return lease;
    }
    public void Cancel(string owner,string sortie,DateTimeOffset now){
        Tick(now);
        var next=Json.Clone(state);
        var lease=next.leases.FirstOrDefault(x=>x.owner==owner&&x.sortie==sortie);
        if(lease==null)return;
        Retire(next,lease,"aborted");
        Save(next);Refresh();Tick(now);
    }
    public Report Submit(string owner,Result r,DateTimeOffset now){
        Tick(now);
        var prior=World.reports.FirstOrDefault(x=>x.sortie_id==r.sortie_id&&x.mission_id==r.mission_id);
        if(prior?.reason!=null)throw new InvalidOperationException("Sortie retired");
        if(prior!=null)return prior;
        var lease=state.leases.FirstOrDefault(x=>x.owner==owner&&x.sortie==r.sortie_id)??throw new InvalidOperationException("No active reservation");
        var next=Json.Clone(state);
        var report=director.Settle(next.world,lease.plan,r);
        next.leases.RemoveAll(x=>x.sortie==lease.sortie);
        Save(next);Refresh();Tick(now);
        return report;
    }
    public void Dispose()=>ownerLock.Dispose();
}
