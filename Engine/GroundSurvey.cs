// Only compact placement decisions travel with the director. No game resources required.
record GroundSite(int[] at,int clearance,double height);
record ArmorLane(int[] from,int[] at,string operation,double travel_seconds,double? midpoint_seconds=null);
record SupplyPath(int[][] points,int metres);
record DefenseLine(int[] post,int[][] flanks,SupplyPath supply);
record BattleAxis(int[] start,int[] screen,int[] ridge,int[] gate,int? alternate=null);
record GroundSurvey(int[] center,Dictionary<string,GroundSite> sites,ArmorLane[] lanes,DefenseLine[]? lines=null,BattleAxis[]? axes=null,int[][]? exfil=null){
    public ArmorLane? Approach(string operation,int count,int rotation){
        if(count!=4)return null;
        var choices=lanes.Where(l=>l.operation==operation).ToArray();
        return choices.Length==0?null:choices[rotation%choices.Length];
    }
    public DefenseLine? Fallback(int rotation)=>lines is {Length:>0}?lines[rotation%lines.Length]:null;
    static readonly Dictionary<string,GroundSurvey> Charts=Json.Load<Dictionary<string,GroundSurvey>>(
        Path.Combine(AppContext.BaseDirectory,"terrain.json"));
    public static GroundSurvey? For(Terrain map){
        if(!Charts.TryGetValue(map.zone,out var chart)||!chart.center.SequenceEqual(map.allies))return null;
        bool Near(int[] p)=>p is {Length:2}&&Math.Abs((long)p[0]-map.allies[0])<=2000&&
            Math.Abs((long)p[1]-map.allies[1])<=2000;
        foreach(var key in new[]{"front","rear","relay","armor","guns","support","garrison","scout","cluster"}){
            if(!chart.sites.TryGetValue(key,out var site)||!Near(site.at)||site.height<1||
                site.clearance<(key is "armor" or "support"?28:key=="guns"?22:12))
                throw new InvalidDataException($"Unsafe terrain site {map.zone}/{key}");
        }
        foreach(var axis in chart.axes??[])
            foreach(var point in new[]{axis.start,axis.screen,axis.ridge,axis.gate})
                if(point is not {Length:2}||point.Any(v=>Math.Abs((long)v)>12000))
                    throw new InvalidDataException("Invalid battle axis");
        foreach(var axis in chart.axes??[])
            if(axis.alternate is int index&&(index<0||index>=chart.axes!.Length||axis==chart.axes[index]))
                throw new InvalidDataException("Invalid alternate axis");
        if(chart.exfil is {Length:>256}||chart.exfil?.Any(p=>p is not {Length:2}||p.Any(v=>Math.Abs((long)v)>11500))==true)
            throw new InvalidDataException("Invalid exfiltration survey");
        foreach(var lane in chart.lanes){
            if(!Near(lane.from)||!Near(lane.at))throw new InvalidDataException("Lane outside survey");
            double length=Math.Sqrt(Math.Pow(lane.at[0]-lane.from[0],2)+Math.Pow(lane.at[1]-lane.from[1],2));
            bool passed=length==180?lane.travel_seconds is >0 and <=60:
                length is >=500 and <=1250&&lane.midpoint_seconds is >0&&lane.midpoint_seconds<lane.travel_seconds&&lane.travel_seconds<=180;
            if(!passed)
                throw new InvalidDataException($"Invalid reinforcement lane {map.zone}");
        }
        foreach(var line in chart.lines??[]){
            var pts=line.supply.points;
            if(!Near(line.post)||line.flanks.Length!=2||!line.flanks.All(Near)||
                pts.Length<2||!pts.All(Near)||!pts[0].SequenceEqual(line.post))
                throw new InvalidDataException("Invalid defensive line");
            double distance=0;
            for(int j=1;j<pts.Length;j++)distance+=Math.Sqrt(Math.Pow(pts[j][0]-pts[j-1][0],2)+Math.Pow(pts[j][1]-pts[j-1][1],2));
            if(Math.Abs(distance-line.supply.metres)>1||distance<399)throw new InvalidDataException("Invalid supply path");
        }
        return chart;
    }
}
