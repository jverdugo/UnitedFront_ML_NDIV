sealed partial class Generator {
    // Rows are strategic threat 1..4. Columns are C, B, A, S.
    static readonly int[][] Odds=[
        [50,35,15,0], [25,40,30,5], [10,30,45,15], [5,20,45,30]
    ];

    internal static Dictionary<string,int> Ranks(World w,Theater picture,IEnumerable<string> eligible){
        var ranks=new Dictionary<string,int>();
        // Shared across pilots. Use a reproducible shuffle and evenly spaced
        // draws within each tier instead of independent rolls that can clump.
        string seed=w.campaign+"/"+w.day+"/";
        var ids=eligible.OrderBy(k=>Json.Digest(seed+k),StringComparer.Ordinal).ToArray();
        foreach(var group in ids.GroupBy(picture.Threat)){
            var weights=Odds[group.Key-1];
            int count=group.Count(),i=0;
            int offset=Convert.ToInt32(Json.Digest(seed+"tier/"+group.Key)[..6],16)%100;
            foreach(var id in group){
                int roll=(offset+100*i++)/count;
                int rank=1;
                while(roll>=weights[rank-1]){
                    roll-=weights[rank-1];
                    rank++;
                }
                ranks[id]=rank;
            }
        }
        // Preserve the 30% ceiling on larger boards. Small boards may roll one S.
        int limit=Math.Max(1,ids.Length*3/10);
        foreach(var id in ids.Where(k=>ranks[k]==4).Skip(limit))ranks[id]=3;
        if(ids.Length<2)return ranks;
        void Include(int rank){
            if(ranks.ContainsValue(rank))return;
            var counts=ranks.Values.CountBy(x=>x).ToDictionary();
            var replace=ids.Where(k=>counts[ranks[k]]>1)
                .OrderByDescending(k=>counts[ranks[k]])
                .ThenByDescending(k=>Odds[picture.Threat(k)-1][rank-1]).FirstOrDefault();
            if(replace!=null)ranks[replace]=rank;
        }
        if(ids.Length>=5){
            Include(1);Include(2);Include(3);
        }else if(ranks.Values.Distinct().Count()==1)Include(ranks[ids[0]]==2?1:2);
        return ranks;
    }
}
