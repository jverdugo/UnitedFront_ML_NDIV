using System.Text.Json;

sealed partial class Generator {
    // Mission Kit has no live Laser proximity condition. Only finite, named
    // threats are allowed. A reserve cannot count as destroyed before activation.
    static void AirObjective(Dictionary<string,object> place,List<object> events,bool es){
        var cleared=new List<string>();
        string Optional(string en,string spanish)=>es?spanish:en;
        events.Add(new{id="air_brief",after=new[]{"contact"},when=new{t=12},@do=new object[][]{
            ["packsay","HQ",Optional("Optional: clear all Laser groups for bombers against the final push.",
                "Opcional: elimina todos los láseres para bombardear el último avance.")] }});
        foreach(var (name,entry) in place){
            var unit=JsonSerializer.SerializeToElement(entry);
            string? type=unit.GetProperty("kind").GetString();
            if(type=="big")type=unit.GetProperty("beta").GetString();
            if(type is not ("laser" or "heavy" or "fort_laser"))continue;
            string trigger=type switch{
                "heavy" when unit.TryGetProperty("reserve",out var flag)&&flag.GetBoolean()=>name+"_in",
                "laser" when name=="lookout"=>"hunt_in",
                "laser" when unit.TryGetProperty("asleep",out var sleeping)&&sleeping.GetBoolean()=>name+"_in",
                "laser" when name.StartsWith("pod")||name.StartsWith("battery")=>name+"_in",
                _=>"contact"
            };
            string target=type switch{"laser"=>"group","heavy"=>"heavy",_=>"fort"};
            string id="clear_"+name;
            var xy=unit.GetProperty("at");
            string label=type switch{"laser"=>es?"LÁSER":"LASER","heavy"=>es?"PESADO":"HEAVY",_=>"FORT-L"};
            string show=$"{label} {xy[0].GetInt32()},{xy[1].GetInt32()}";
            events.Add(new{id,after=new[]{trigger},when=new{loss=new{of=target+":op_"+name,pct=100}},
                show,@do=new object[][]{["say","cp_op_obj_done"]}});
            cleared.Add(id);
        }
        if(cleared.Count==0)throw new InvalidDataException("No Laser objectives for air support");
        events.Add(new{id="sky_clear",after=cleared.ToArray(),when=new{t=0},@do=new object[][]{["say","cp_op_lasers_dead"]}});
        const int eta=20;
        events.Add(new{id="air_support",after=new[]{"sky_clear","push_in"},when=new{t=1},
            @do=new object[][]{["say","cp_op_bombers"],["bombers","op_push",eta]}});
        events.Add(new{id="air_eta",after=new[]{"air_support"},when=new{t=eta},
            show=Optional("BOMBERS / CLEAR AREA","BOMBAS / DESPEJAD ZONA"),
            @do=new object[][]{["packsay","HQ",Optional("Bombing run due now. Stay clear of the final push.",
                "Bombardeo previsto ahora. Alejaos del avance final.")]}});
    }
}
