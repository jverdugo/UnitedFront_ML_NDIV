using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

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
        if(cfg.minutes_per_day is <0.05 or >1440||cfg.grace_minutes is <1 or >120)throw new InvalidDataException("Clock settings");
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
    public void Tick(DateTimeOffset now){
        if(World.outcome!="")return;
        if(World.deadline>now&&state.leases.All(x=>x.expires>now))return;
        if(state.leases.Count>0&&state.leases.All(x=>x.expires>now))return;
        var next=Json.Clone(state);
        next.leases.RemoveAll(x=>x.expires<=now);
        if(next.world.deadline<=now&&next.leases.Count==0){
            director.Advance(next.world);
            // Never simulate unattended days in a burst on restart.
            next.world.deadline=now.AddMinutes(config.minutes_per_day);
        }
        Save(next); Refresh();
    }
    public object Board(string owner,DateTimeOffset now,string? known){
        Tick(now);
        var w=World;
        var rev=Json.Digest(Json.Encode(new{w.campaign,w.turn,claims=state.leases.Select(x=>x.sortie),closed=now>=w.deadline}))[..20];
        double remaining=Math.Max(0,(w.deadline-now).TotalSeconds);
        if(rev==known)return new{rev,remaining};
        return new{rev,remaining,spec,maps,world=new{w.campaign,w.day,w.turn,w.outcome,w.player_node,w.stock,w.totals,w.nodes,w.held,w.played,w.reports,w.history,w.front,calendar=spec.calendar},
            plans=now>=w.deadline?new Dictionary<string,Plan>():plans,forecasts=director.Intentions(w),
            busy=state.leases.Select(l=>l.plan.node),mine=state.leases.Where(l=>l.owner==owner).Select(l=>l.sortie)};
    }
    public Lease Reserve(string owner,Claim request,DateTimeOffset now){
        Tick(now);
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
    public void Cancel(string owner,string sortie){
        var next=Json.Clone(state);
        if(next.leases.RemoveAll(x=>x.owner==owner&&x.sortie==sortie)>0){Save(next);Refresh();}
    }
    public Report Submit(string owner,Result r,DateTimeOffset now){
        Tick(now);
        var prior=World.reports.FirstOrDefault(x=>x.sortie_id==r.sortie_id&&x.mission_id==r.mission_id);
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
