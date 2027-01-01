using System.Text.Json;
using System.Text.Json.Nodes;

record Landscape(string type,int height,int grade,int relief,int buildings,int cover,bool road,int open);
record SurveySector(bool usable,int[] start,int[] screen,int[] ridge,int[] gate,int metres,int bearing,
    bool view,bool clear,Landscape terrain,Landscape screenGround,Landscape landing,Landscape spawn);
record Approach(int[] from,int[] to,int metres,bool visible,int bottleneck,int grade,string? observed=null);
record ReserveRoute(int[] at,int[][] route,int metres,int seconds,int bearing,int narrow,int paved,int clearance);
record SurveyUse(string zone,int axis,int[] launch,int[][] origins,int[] reserve,int[] objective);
record TacticalChart(string survey,string build,int[] center,SurveySector[] sectors,Approach[] paths,ReserveRoute[] corridors){
    static readonly Lazy<Dictionary<string,TacticalChart>> Charts=new(()=>{
        var path=Path.Combine(AppContext.BaseDirectory,"tactics.json");
        return File.Exists(path)?Json.Load<Dictionary<string,TacticalChart>>(path):new();
    });
    public static TacticalChart? For(string zone,GroundSurvey ground){
        if(!Charts.Value.TryGetValue(zone,out var chart))return null;
        if(chart.build?.Length!=64||chart.survey?.Length!=64||!chart.center.SequenceEqual(ground.center)
           ||ground.axes==null||chart.sectors.Length!=ground.axes.Length)return null;
        static bool Point(int[] point)=>point.Length==2&&point.All(v=>Math.Abs((long)v)<=12000);
        for(int i=0;i<chart.sectors.Length;i++){
            var a=ground.axes[i];var b=chart.sectors[i];
            if(!a.start.SequenceEqual(b.start)||!a.screen.SequenceEqual(b.screen)||
               !a.ridge.SequenceEqual(b.ridge)||!a.gate.SequenceEqual(b.gate))return null;
        }
        if(chart.paths.Any(p=>!Point(p.from)||!Point(p.to)||p.metres is <950 or >6500||p.grade>25||p.bottleneck<50)
            ||chart.corridors.Any(p=>!Point(p.at)||p.route.Length is <1 or >8||!p.route.All(Point)||
                p.clearance<50||p.narrow<10||p.metres is <900 or >2900||Math.Abs(p.seconds*10-p.metres)>10))
            throw new InvalidDataException("Invalid tactical chart "+zone);
        return chart;
    }
}

sealed partial class Generator {
    static int Suitability(SurveySector sector,string mode){
        var ground=sector.terrain;
        int score=mode switch{
            "ambush"=>!sector.view?25:0,
            "screen"=>sector.view?24:0,
            "breakthrough" or "mass"=>sector.spawn.open/4,
            "pincer"=>sector.clear?20:0,
            "elastic"=>ground.road?20:0,
            _=>ground.open/5
        };
        if(mode=="ambush"&&ground.type is "cover" or "settlement")score+=12;
        if(mode=="screen"&&ground.type=="ridge")score+=10;
        return score-sector.landing.grade;
    }
    static int[]? PickApproach(TacticalChart chart,string operation,int[] target,int[] preferred,int[] start,string mode,
        int speed,int seconds,List<int[]> assigned,SurveyUse[] recent){
        // Keep the scheduled travel time within one phase. A straight-line
        // estimate cannot guarantee passage around moving units or structures.
        var candidates=chart.paths.Where(p=>p.to.SequenceEqual(target)&&p.metres<=speed*seconds&&
            Math.Pow(p.from[0]-start[0],2)+Math.Pow(p.from[1]-start[1],2)>=1500*1500);
        int Score(Approach p){
            int value=p.from.SequenceEqual(preferred)?34:0;
            if(p.observed==operation)value+=8; // Observed spawning, not arrival.
            if(mode is "mass" or "breakthrough")value+=Math.Min(24,p.bottleneck/10)-p.grade;
            if(mode=="ambush"&&!p.visible)value+=22;
            if(mode=="screen"&&p.visible)value+=22;
            if(mode!="mass"&&assigned.Any(a=>a.SequenceEqual(p.from)))value-=100;
            return value-40*recent.Count(h=>h.origins.Any(x=>x.SequenceEqual(p.from)));
        }
        return candidates.OrderByDescending(Score).ThenBy(x=>x.metres).FirstOrDefault()?.from;
    }
    static void RouteReserve(JsonObject add,TacticalChart chart,int[] start,SurveyUse[] recent,string mode){
        var candidates=chart.corridors.Where(r=>Math.Pow(start[0]-r.at[0],2)+Math.Pow(start[1]-r.at[1],2)>=1500*1500);
        var best=candidates.OrderBy(r=>recent.Count(h=>h.reserve.SequenceEqual(r.at)))
            .ThenByDescending(r=>mode=="ambush"?-r.narrow:mode=="rolling"?r.paved:r.narrow)
            .ThenBy(r=>r.seconds).FirstOrDefault();
        if(best==null)return;
        var counter=add["counter"]!.AsObject();
        counter["at"]=JsonSerializer.SerializeToNode(best.at);
        counter["route"]=JsonSerializer.SerializeToNode(best.route);
    }
    internal static SurveyUse? ReadUse(Plan plan){
        var op=JsonNode.Parse(plan.body)!;
        if(op["_uf"]!["axis"] is not {} axis)return null;
        var add=op["changes"]!["place"]!["add"]!;
        return new(op["zone"]!.GetValue<string>(),axis.GetValue<int>(),add["insertion"]?["at"]?.Deserialize<int[]>()??[],
            Enumerable.Range(0,3).Select(i=>add["sector"+i]!["at"]!.Deserialize<int[]>()!).ToArray(),
            add["counter"]!["at"]!.Deserialize<int[]>()!,op["_uf"]!["recon"]!.Deserialize<int[]>()!);
    }
}
