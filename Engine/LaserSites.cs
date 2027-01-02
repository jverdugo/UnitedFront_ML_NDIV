// Score only surveyed positions. Keep a lane into the objective rather than
// putting every battery on the waypoint or on the launch bearing.
sealed class LaserSites {
    readonly List<(int[] at,int terrain)> candidates=[];
    readonly List<int[]> occupied=[];
    readonly int[] launch;
    static double Range(int[] a,int[] b)=>Math.Sqrt(Math.Pow(a[0]-b[0],2)+Math.Pow(a[1]-b[1],2));

    // Locked launch herds from MISSION_KIT/operations/line_cull.json.
    // Leave 1,500 m plus room for the 110 m Heavy Laser offset. Open Sakaigawa
    // uses the same terrain but has none of the native Line formations.
    static readonly int[][] lineHerds=[
        [-4000,-1550],[-4000,1050],[-3000,-1950],[-3000,650],[-900,600],
        [-1200,-1200],[-1500,1400],[-1800,-400],[-2100,900],[-2400,-1500]
    ];
    internal static bool ClearOfLine(int[] at)=>lineHerds.All(herd=>Range(at,herd)>=1650);
    public LaserSites(Terrain map,GroundSurvey? chart,int[] start){
        launch=start;
        if(chart?.axes==null)return;
        var survey=TacticalChart.For(map.zone,chart);
        for(int i=0;i<chart.axes.Length;i++){
            var axis=chart.axes[i];
            var sector=survey?.sectors[i];
            if(sector is {usable:false})continue;
            void Consider(int[] at,Landscape? ground,bool view){
                if(Range(at,start)<1650||ground is {grade:>20})return;
                if(map.@base=="line_cull"&&!ClearOfLine(at))return;
                int weight=(view?300:0)+Math.Min(180,ground?.open??0)-10*(ground?.grade??0);
                candidates.Add((at,weight));
            }
            Consider(axis.screen,sector?.screenGround,sector?.view==true);
            Consider(axis.ridge,sector?.terrain,sector?.view==true);
            Consider(axis.gate,sector?.spawn,false);
        }
    }
    public void Reserve(int[] at)=>occupied.Add(at);
    public int[]? Flank(int[] target,int minimumLaunchRange=0){
        double Score((int[] at,int terrain) p){
            double range=Range(p.at,target);
            // Reward a lateral shot across the route and a clear approach.
            double cross=Math.Abs((double)(target[0]-launch[0])*(p.at[1]-target[1])-
                (double)(target[1]-launch[1])*(p.at[0]-target[0]))/Math.Max(1,Range(target,launch));
            return p.terrain+Math.Min(1000,cross)*.6-Math.Abs(range-1350);
        }
        var best=candidates.Where(p=>Range(p.at,launch)>=minimumLaunchRange&&occupied.All(other=>Range(other,p.at)>=950))
            .OrderByDescending(Score).FirstOrDefault().at;
        if(best!=null)Reserve(best);
        return best;
    }
}
