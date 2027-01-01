#pragma warning disable CS0649 // Scenario fields are populated by System.Text.Json
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

static class Json {
    public static readonly JsonSerializerOptions Opt = new(){IncludeFields=true, MaxDepth=64};
    public static string Encode<T>(T obj)=>JsonSerializer.Serialize(obj,Opt);
    public static T Parse<T>(string data)=>JsonSerializer.Deserialize<T>(data,Opt)??throw new InvalidDataException();
    public static T Load<T>(string file)=>Parse<T>(File.ReadAllText(file));
    public static T Clone<T>(T obj)=>Parse<T>(Encode(obj));
    public static string Hex(byte[] value)=>Convert.ToHexStringLower(value);
    public static string Random(int n=16)=>Hex(RandomNumberGenerator.GetBytes(n));
    public static string Digest(string body)=>Hex(SHA256.HashData(Encoding.UTF8.GetBytes(body)));
    public static void Store(string file,string value){
        StatePaths.RejectLinks(file);
        var temp=file+"."+Random(10)+".tmp";
        using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            f.Write(Encoding.UTF8.GetBytes(value)); f.Flush(true);
        }
        // Windows readers can briefly deny replacement immediately after a save.
        void Retry(Action operation){
            for(int i=0;;i++){
                try{operation();return;}
                catch(Exception e) when(OperatingSystem.IsWindows() && i<5 &&
                    (e is UnauthorizedAccessException || e is IOException && (e.HResult & 0xffff) is 32 or 33)){
                    Thread.Sleep(20 << i);
                }
            }
        }
        try{Retry(()=>{StatePaths.RejectLinks(file);File.Move(temp,file,true);});}
        finally{if(File.Exists(temp))Retry(()=>File.Delete(temp));}
    }
}
record Config(string scenario,double minutes_per_day,string campaign="solo",string listen="http://127.0.0.1:5088",string language="en",int grace_minutes=90,string timeout_outcome="discard",int restart_minutes=15,string mode="singleplayer",int final_minutes=90,bool reclaim=false,bool victory_on_clear=false,
    bool defeat_on_exhaustion=false,bool defeat_on_base_loss=false,bool repeat_waves=false,bool player_supply=false,decimal reaver_loss_percent=1,
    decimal reaver_win_percent=Config.CullVictory,decimal reaver_pyrrhic_percent=Config.CullPyrrhic,
    decimal reaver_start_percent=0,decimal reaver_cap_percent=60,decimal reaver_watch_percent=10,
    decimal reaver_high_percent=25,decimal reaver_critical_percent=45,decimal reaver_cull_percent=100,
    decimal reaver_pincer_percent=50,int reaver_radius=900,bool airstrikes=true,bool artillery_support=true,
    int a_tunneler=5,int a_artillery=40,int a_fort_laser=10,int s_tunneler=10,int s_artillery=50,int s_fort_laser=20,
    int a_types=3,int s_types=4,int a_alpha=100,int a_brute=100,int a_spitter=100,
    int s_alpha=100,int s_brute=100,int s_spitter=100,
    int credit_window=10,int credit_minimum=3,int credit_share=50,bool surface_operations=false,bool early_clear=true,bool exfiltration=true,bool strategic=false){
    public void ValidateMissions(){
        foreach(decimal rate in new[]{reaver_loss_percent,reaver_win_percent,reaver_pyrrhic_percent,reaver_start_percent,
            reaver_cap_percent,reaver_watch_percent,reaver_high_percent,reaver_critical_percent,reaver_cull_percent,reaver_pincer_percent})
            if(rate is <0 or >100 || decimal.Round(rate,2)!=rate)
                throw new InvalidDataException("Reaver rates must be 0–100 with up to two decimal places.");
        if(reaver_start_percent>reaver_cap_percent)
            throw new InvalidDataException("Starting Reaver chance cannot exceed the cap.");
        if(!(reaver_watch_percent<reaver_high_percent&&reaver_high_percent<reaver_critical_percent))
            throw new InvalidDataException("Reaver thresholds must increase from watch to high to critical.");
        if(reaver_radius is <100 or >2000)
            throw new InvalidDataException("Reaver contact radius must be 100–2000 metres.");
        if(credit_window is <1 or >100||credit_minimum<1||credit_minimum>credit_window||credit_share is <1 or >100)
            throw new InvalidDataException("Use 1–100 recent wins, a minimum within that window and a warning share of 1–100%.");
        foreach(bool top in new[]{false,true}){
            var weights=SpecialWeights(top);
            int count=top?s_types:a_types;
            if(count is <1 or >4||weights.Any(x=>x.weight is <0 or >100)||weights.Count(x=>x.weight>0)<count)
                throw new InvalidDataException("Choose 1–4 types per rank and weights from 0 to 100. Each rank needs enough positive weights to fill its selection.");
        }
    }
    public List<(string id,int weight)> SpecialWeights(bool top)=>[
        ("aberrant_alpha",top?s_alpha:a_alpha),("aberrant_brute",top?s_brute:a_brute),("spitter",top?s_spitter:a_spitter),
        ("tunneler",top?s_tunneler:a_tunneler),("artillery",top?s_artillery:a_artillery),("fort_laser",top?s_fort_laser:a_fort_laser)];
    public const decimal CullVictory=0.5m, CullPyrrhic=0.2m;
    public string Folder(string root)=>mode=="multiplayer"?StatePaths.Under(root,"multiplayer",scenario,campaign):StatePaths.Under(root,scenario,campaign);
}
record Terrain(string id,string @base,string zone,string beat,int[] allies,int[] enemy,string[] attacks,string[] defenses);
record Calendar(string start_date,int first_war_day);
class Units {
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int infantry,aircraft,logistics,support;
    [System.Text.Json.Serialization.JsonIgnore]
    public int Personnel=>infantry+support+4*mbt+3*mlrs+tsf+2*aircraft+2*logistics;
    public int mbt,mlrs,tsf,ammo,beta;
}
record Detachment(string name,string source,string link,double[] pos,int open_beta,int close_beta,
    int share_percent=25,int days=2,string icon="field",string map_id="",
    [property: System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool raid=false);
class Node:Units {
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public string? facility,defending;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int integrity;
    public string icon="city";
    public bool objective=true;
    public int opened_day;
    public required string name,map_id;
    public int control,weight;
    public required string[] links;
    public required double[] pos;
    public int level=>beta<10 && control>=75?0:beta>=10 && (beta>=160*Math.Max(1,mbt)||control<=20)?4:
        beta>=10 && (beta>=90*Math.Max(1,mbt)||control<40)?3:control<60||beta>=60*Math.Max(1,mbt)?2:1;
}
record Extension(bool enabled,bool required,string marker,string? adapter=null);
class Scenario {
    public required string title,chart,era,formation,airframe,@base,beach;
    public required Calendar calendar;
    public int days,hold,storm_days,transfer,flight,delivery,reinforce;
    public required int[] priorities,costs,enemy_waves;
    public required Units stock,income;
    public required Dictionary<string,double> mix;
    public required Dictionary<string,Node> nodes;
    public Dictionary<string,Extension> extensions=new();
    public Dictionary<string,Detachment> detachments=new();
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Intelligence? intelligence;
    public bool npc_flights=true;
    public void Validate(Dictionary<string,Terrain> maps){
        if(!DateOnly.TryParseExact(calendar.start_date,"yyyy-MM-dd",out _)||calendar.first_war_day<1||
            intelligence?.contact_limit is <0 or >1000000||nodes.Count<2||nodes.Count+detachments.Count>40||!nodes.ContainsKey(@base)||!nodes.ContainsKey(beach)||days<0||hold<1||hold>nodes.Values.Count(n=>n.objective)||
            transfer<10||flight is <2 or >4||costs.Length!=3||priorities.Length!=3||
            costs.Concat(priorities).Concat(enemy_waves).Any(x=>x<0)||storm_days<0||delivery<0||reinforce<0||
            new[]{stock,income}.Any(x=>x.support<0||x.infantry<0||x.logistics<0||x.aircraft<0||x.mbt<0||x.mlrs<0||x.ammo<0||x.tsf<0))
            throw new InvalidDataException("Invalid scenario settings");
        if(intelligence is {} intel && (intel.relay_control is <1 or >100||intel.storm_penalty is <0 or >2||
            intel.sortie_days is <1 or >14||intel.radar_tsf is <1 or >100||intel.warning_seconds is <5 or >90||
            intel.ambush_seconds is <0 or >120))throw new InvalidDataException("Invalid reconnaissance rules");
        if(!mix.Keys.ToHashSet().SetEquals(["tank","warrior","destroyer","grappler"])||Math.Abs(mix.Values.Sum()-1)>0.00001||
            mix.Any(p=>p.Value<0||p.Value>(p.Key=="tank"?1:.6))) throw new InvalidDataException("Invalid BETA composition");
        foreach(var m in maps.Values)
            if((m.@base.StartsWith("open_",StringComparison.OrdinalIgnoreCase)&&!(m.beat=="deploy"&&m.@base=="open_"+m.zone&&m.zone is "asagiri" or "dustbowl" or "takane" or "kunihara" or "sakaigawa" or "coast" or "kitayama"))||string.IsNullOrWhiteSpace(m.beat)||
               m.attacks==null||m.defenses==null||m.attacks.Concat(m.defenses).Any(k=>!maps.ContainsKey(k)))
                throw new InvalidDataException("Invalid operation map "+m.id);
        static bool Key(string k)=>System.Text.RegularExpressions.Regex.IsMatch(k,@"^[a-zA-Z0-9_-]{1,32}$");
        var occupied=new List<double[]>();
        bool Position(double[] p){
            if(p.Length!=2||!double.IsFinite(p[0])||!double.IsFinite(p[1])||
               p[0] is <40 or >1160||p[1] is <110 or >720||
               occupied.Any(q=>Math.Pow(p[0]-q[0],2)+Math.Pow(p[1]-q[1],2)<1600))return false;
            occupied.Add(p);
            return true;
        }
        foreach(var (id,d) in detachments){
            if(!Key(id)||nodes.ContainsKey(id)||!Key(d.icon)||!Position(d.pos)||
               !System.Text.RegularExpressions.Regex.IsMatch(d.name,@"^[\p{L}0-9 -]{1,16}$")||
               !nodes.ContainsKey(d.source)||!nodes.ContainsKey(d.link)||d.source==d.link||
               d.raid&&(nodes[d.source].facility==null||!nodes[d.source].links.Contains(d.link))||
               d.open_beta<=0||d.close_beta<0||d.share_percent is <1 or >75||d.days<1||
               (long)d.open_beta*d.share_percent/100<=d.close_beta||
               d.map_id!=""&&(!maps.ContainsKey(d.map_id)||maps[d.map_id].attacks.Length==0))
                throw new InvalidDataException("Invalid detachment "+id);
        }
        foreach(var (id,n) in nodes){
            if(n.facility is not (null or "base" or "post" or "outpost" or "airfield")||
               n.integrity is <0 or >100||n.defending!=null||n.support<0||n.infantry<0||n.aircraft<0||n.logistics<0||
               !Key(id)||!Key(n.icon)||n.opened_day!=0||!Position(n.pos))
                throw new InvalidDataException("Invalid node id, icon or position "+id);
            if(!System.Text.RegularExpressions.Regex.IsMatch(n.name,@"^[\p{L}0-9 -]{1,16}$")||
                n.control is <0 or >100||n.weight is <1 or >3||n.beta<0||n.mbt<0||n.mlrs<0||n.tsf<0||
                !maps.ContainsKey(n.map_id)||maps[n.map_id].attacks.Length==0||n.pos.Length!=2||n.links.Length==0||n.links.Distinct().Count()!=n.links.Length||
                n.links.Any(k=>k==id||!nodes.ContainsKey(k)||!nodes[k].links.Contains(id)))throw new InvalidDataException("Invalid node "+id);
        }
        foreach(var (id,e) in extensions)
            if(e.required&&!e.enabled||e.enabled&&(!e.marker.StartsWith("res://data/")||e.marker.Contains("..")||e.adapter!=null))
                throw new InvalidDataException("Unsupported extension or policy "+id);
    }
}
record Move(string from,string to,int mbt,int beta,int infantry=0,int logistics=0,int mlrs=0,int tsf=0){
    public int personnel=>infantry+2*logistics+4*mbt+3*mlrs+tsf;
    public void Transfer(Node a,Node b){
        a.beta-=beta;b.beta+=beta;
        a.mbt-=mbt;b.mbt+=mbt;
        a.infantry-=infantry;b.infantry+=infantry;
        a.logistics-=logistics;b.logistics+=logistics;
        a.mlrs-=mlrs;b.mlrs+=mlrs;
        a.tsf-=tsf;b.tsf+=tsf;
    }
}
record Battle(string node,int mbt,int mlrs,int tsf,int beta,int change,bool air,bool supplied);
record Reserve(string node,int mbt,int mlrs,int tsf);
record Delivery(string from,string to,int infantry,int logistics,int aircraft);
class Front {
    public List<Delivery> deliveries=[];
    public int day,wave;
    public List<string> opened=[],closed=[];
    public List<Move> moves=[];
    public List<Battle> battles=[];
    public Units losses=new();
    public Units? supply;
    public Reserve? reserve;
}
record PilotRow(int peer,int slot,int kills);
record Result(string mission_id,string file_hash,string sortie_id,bool win,int beta,int mbt,int mlrs=0,int flight_kills=0,bool pyrrhic=false,bool bonus=false,bool setback=false,PilotRow?[]? pilot_rows=null,int[]? lost_peers=null,bool intercepted=false,string[]? events=null,Dictionary<string,int>? special=null);
record LoadoutCredit(int war,int order);
record CreditHistory(int wins,int reduced,int orders,int slowed){
    // Older saves don't distinguish loadout penalties from participation weighting.
    public static CreditHistory Recent(List<Report> reports,int window=10){
        int wins=0,reduced=0,orders=0,slowed=0;
        for(int i=reports.Count-1;i>=0&&wins<window;i--){
            var r=reports[i];
            if(!r.win||r.delta?.loadout is not {} credit)continue;
            wins++;
            if(credit.war<100)reduced++;
            if(credit.order<=0)continue;
            orders++;
            if(credit.order<100)slowed++;
        }
        return new(wins,reduced,orders,slowed);
    }
}
record WarDelta(int launch_day,int operation,double weight,int control,int kills,int tanks,int guns,int aircraft,int ammo,int active_pilots=0,int sector_pilots=0,int flight_pilots=0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] LoadoutCredit? loadout=null);
record Report(int day,string node,string kind,int priority,bool win,int beta,int mbt,int mlrs,int tsf,int ammo,Node before,Node after,string mission_id,string sortie_id,string? reason=null,bool pyrrhic=false,bool bonus=false,bool setback=false,WarDelta? delta=null,string? file_hash=null,bool cull_complete=false,ActionLog? action=null);
class World {
    public Command? command;
    public int inventory_losses;
    public decimal reaver_pressure;
    public Fleet? fleet;
    public string campaign=Json.Random(),player_node="",outcome="";
    public int day=1,turn=1;
    public DateTimeOffset deadline;
    public DateTimeOffset? restart_at,final_until;
    public string reason="";
    public string phase=>final_until!=null?"final":outcome==""?"active":restart_at!=null?"reset":"ended";
    public required Dictionary<string,Node> nodes;
    public required Units stock;
    public Units totals=new();
    public Dictionary<string,int> recon_until=new();
    public Dictionary<string,int> contributions=new();
    public Dictionary<string,double> control_fraction=new(),resource_fraction=new();
    public List<string> played=[];
    public List<string> discarded=[];
    public List<Report> reports=[];
    public List<Front> history=[];
    public Front? front;
    public int held=>nodes.Values.Count(x=>x.objective&&x.control>=50);
}
record Plan(string node,string kind,int level,int priority,int cost,int guns,int npc,int mbt,int beta,int groups,int seconds,int seed,int turn,string title,string mission_id,string file_hash,string body,string map_id,int day=0,long deadline=0,int engaged=0,bool wall_delivery=false,bool cull=false);
record Lease(string owner,Plan plan,DateTimeOffset expires,string sortie,string[]? pilots=null,Dictionary<string,int>? peers=null,Allocation? allocation=null){
    public string[] Roster()=>pilots??[owner];
}
