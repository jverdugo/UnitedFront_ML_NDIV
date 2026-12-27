record Presence(string node,DateTimeOffset until);
record Impact(double weight,int active,int sector,int flight);

sealed class Participation {
    public Dictionary<string,Presence> online=new();
    public Dictionary<string,int> sorties=new();
    public Dictionary<string,double> effort=new();

    public void Track(string pilot,string node,DateTimeOffset now){
        online[pilot]=new(node,now.AddSeconds(180));
    }
    public void NewDay(){
        sorties.Clear();
        effort.Clear();
    }
    // Linear through one population-equivalent wave. Bound churn below two per sector/day.
    static double Curve(double x)=>x<=1?x:2-1/x;
    public Impact Score(Lease lease,DateTimeOffset now){
        var node=lease.plan.node;
        foreach(var id in online.Where(x=>x.Value.until<=now).Select(x=>x.Key).ToArray())online.Remove(id);
        Track(lease.owner,node,now);
        var pilots=lease.Roster().Where(online.ContainsKey).ToArray();
        int sector=online.Values.Count(x=>x.node==node);
        double share=(double)sector/online.Count;
        double credits=0;
        foreach(var id in pilots){
            int n=sorties.GetValueOrDefault(id)+1;
            sorties[id]=n;
            credits+=2.0/n/(n+1);
        }
        double prior=effort.GetValueOrDefault(node);
        double next=prior+share*credits/sector;
        effort[node]=next;
        return new(Curve(next)-Curve(prior),online.Count,sector,pilots.Length);
    }
}
