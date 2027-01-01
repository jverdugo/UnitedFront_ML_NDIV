using System.Text.Json;

sealed partial class Generator {
    internal static string Rank(JsonElement operation)=>
        operation.TryGetProperty("_uf",out var stamp)&&stamp.TryGetProperty("rank",out var rank)
            ?rank.GetString()!:operation.GetProperty("grade").GetString()!;

    // Draw without replacement. A Reaver roll never consumes a rank slot.
    internal static string[] Specials(string rank,Random rng,Config settings,Dictionary<string,int>? counts=null){
        if(rank=="C")return [];
        if(rank=="B")return ["aberrant_alpha","aberrant_brute"];
        bool s=rank=="S";
        if(!s&&rank!="A")throw new ArgumentOutOfRangeException(nameof(rank));
        var pool=settings.SpecialWeights(s);
        if(counts!=null)pool=pool.Select(x=>(x.id,x.weight*(1+Math.Min(5,counts.GetValueOrDefault(x.id))))).ToList();
        var result=new string[s?settings.s_types:settings.a_types];
        for(int i=0;i<result.Length;i++){
            int draw=rng.Next(pool.Sum(x=>x.weight));
            int index=0;
            while(draw>=pool[index].weight)draw-=pool[index++].weight;
            result[i]=pool[index].id;
            pool.RemoveAt(index);
        }
        return result;
    }
}
