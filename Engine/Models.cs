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
        using(var f=new FileStream(file+".tmp",FileMode.Create,FileAccess.Write,FileShare.None)){
            f.Write(Encoding.UTF8.GetBytes(value)); f.Flush(true);
        }
        File.Move(file+".tmp",file,true);
    }
}
record Config(string scenario,double minutes_per_day,string campaign="solo",string listen="http://127.0.0.1:5088",string language="en",int grace_minutes=90,string timeout_outcome="discard");
record Terrain(string id,string @base,string zone,string grade,int[] allies,int[] enemy);
record Calendar(string start_date,int first_war_day);
class Units {
    public int mbt,mlrs,tsf,ammo,beta;
}
class Node:Units {
    public required string name,map_id;
    public int control,weight;
    public required string[] links;
    public required double[] pos;
    public int level=>beta<10 && control>=75?0:beta>=10 && (beta>=16*Math.Max(1,mbt)||control<=20)?4:
        beta>=10 && (beta>=9*Math.Max(1,mbt)||control<40)?3:control<60||beta>=6*Math.Max(1,mbt)?2:1;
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
    public bool npc_flights=true;
    public void Validate(Dictionary<string,Terrain> maps){
        if(!DateOnly.TryParseExact(calendar.start_date,"yyyy-MM-dd",out _)||calendar.first_war_day<1||
            nodes.Count is <2 or >8||!nodes.ContainsKey(@base)||!nodes.ContainsKey(beach)||days<1||hold<1||hold>nodes.Count||
            transfer<10||flight is <2 or >4||costs.Length!=3||priorities.Length!=3||
            costs.Concat(priorities).Concat(enemy_waves).Any(x=>x<0)||storm_days<0||delivery<0||reinforce<0||
            new[]{stock,income}.Any(x=>x.mbt<0||x.mlrs<0||x.ammo<0||x.tsf<0))
            throw new InvalidDataException("Invalid scenario settings");
        if(!mix.Keys.ToHashSet().SetEquals(["tank","warrior","destroyer","grappler"])||Math.Abs(mix.Values.Sum()-1)>0.00001||
            mix.Any(p=>p.Value<0||p.Value>(p.Key=="tank"?1:.6))) throw new InvalidDataException("Invalid BETA composition");
        foreach(var (id,n) in nodes){
            if(!System.Text.RegularExpressions.Regex.IsMatch(n.name,@"^[\p{L}0-9 -]{1,16}$")||
                n.control is <0 or >100||n.weight is <1 or >3||n.beta<0||n.mbt<0||n.mlrs<0||n.tsf<0||
                !maps.ContainsKey(n.map_id)||n.pos.Length!=2||n.links.Length==0||n.links.Distinct().Count()!=n.links.Length||
                n.links.Any(k=>k==id||!nodes.ContainsKey(k)||!nodes[k].links.Contains(id)))throw new InvalidDataException("Invalid node "+id);
        }
        foreach(var (id,e) in extensions)
            if(e.required&&!e.enabled||e.enabled&&(!e.marker.StartsWith("res://data/")||e.marker.Contains("..")||e.adapter!=null))
                throw new InvalidDataException("Unsupported extension or policy "+id);
    }
}
record Move(string from,string to,int mbt,int beta);
record Battle(string node,int mbt,int mlrs,int tsf,int beta,int change,bool air,bool supplied);
record Reserve(string node,int mbt,int mlrs,int tsf);
class Front {
    public int day,wave;
    public List<Move> moves=[];
    public List<Battle> battles=[];
    public Units losses=new();
    public Units? supply;
    public Reserve? reserve;
}
record Result(string mission_id,string file_hash,string sortie_id,bool win,int beta,int mbt,int mlrs=0,int flight_kills=0);
record Report(int day,string node,string kind,int priority,bool win,int beta,int mbt,int mlrs,int tsf,int ammo,Node before,Node after,string mission_id,string sortie_id,string? reason=null);
class World {
    public string campaign=Json.Random(),player_node="",outcome="";
    public int day=1,turn=1;
    public DateTimeOffset deadline;
    public required Dictionary<string,Node> nodes;
    public required Units stock;
    public Units totals=new();
    public List<string> played=[];
    public List<string> discarded=[];
    public List<Report> reports=[];
    public List<Front> history=[];
    public Front? front;
    public int held=>nodes.Values.Count(x=>x.control>=50);
}
record Plan(string node,string kind,int level,int priority,int cost,int guns,int npc,int mbt,int beta,int groups,int seconds,int seed,int turn,string title,string mission_id,string file_hash,string body,string map_id);
record Lease(string owner,Plan plan,DateTimeOffset expires,string sortie);
