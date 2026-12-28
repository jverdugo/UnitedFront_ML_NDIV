record Formation(string flag,string name,string alias);
static class Formations {
    static readonly Dictionary<string,Formation[]> catalog=Json.Load<Dictionary<string,Formation[]>>(
        Path.Combine(AppContext.BaseDirectory,"formations.json"));
    public static void Validate(){
        foreach(string branch in new[]{"tsf","mbt","infantry","mlrs","aircraft","logistics"}){
            if(!catalog.TryGetValue(branch,out var pool)||pool is not {Length:>0}||
                pool.Any(x=>x==null||x.flag is not ("IJA" or "US" or "EU" or "UN")||
                string.IsNullOrWhiteSpace(x.name)||string.IsNullOrWhiteSpace(x.alias)||
                x.name.Length>60||x.alias.Length>32))
                throw new InvalidDataException("Invalid formation pool "+branch);
        }
    }
    // A parent command may supply elements to multiple sectors. Casualties do not rename them.
    public static Dictionary<string,Formation> At(Scenario scenario,string id,Node n){
        if(scenario.detachments.TryGetValue(id,out var field))id=field.source;
        int slot=scenario.nodes.Keys.TakeWhile(k=>k!=id).Count();
        Dictionary<string,Formation> result=[];
        void Add(string key,int count){
            if(count<=0)return;
            var pool=catalog[key];
            result[key]=pool[slot%pool.Length];
        }
        Add("tsf",n.tsf);Add("mbt",n.mbt);Add("infantry",n.infantry);
        Add("mlrs",n.mlrs);Add("aircraft",n.aircraft);Add("logistics",n.logistics);
        return result;
    }
}
