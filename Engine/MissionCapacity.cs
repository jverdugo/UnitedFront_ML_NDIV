using System.Text.Json.Nodes;

// NDIV counts placed groups, including reserves, independently of active_cap.
// Keep room for a second AI flight, five ground groups and two events per group.
static class MissionCapacity {
    const int MaxGroups=64,MaxEvents=128,MaxFlights=2;
    const int SpareGroups=6,SpareEvents=12,SpareFlights=1;
    // ApplyVariant can add a start, native wave control and nine patrol events.
    public static bool FitsOffer(int groups,int events)=>
        groups+1+SpareGroups<=MaxGroups && events+10+SpareEvents<=MaxEvents;

    public static void CheckDispatch(JsonObject op,Plan plan){
        var changes=op["changes"]!;
        var groups=changes["place"]!["add"]!.AsObject();
        var events=changes["events"]!.AsArray();
        int flights=0,tsfs=0,tanks=0,guns=0;
        foreach(var (name,unit) in groups){
            string kind=unit!["kind"]!.GetValue<string>();
            if(kind is not ("ally" or "flight"))continue;
            int count=unit["count"]!.GetValue<int>();
            if(kind=="flight"){
                if(count is <2 or >4)throw new InvalidDataException("Invalid support flight size");
                flights++;
                tsfs+=count;
                continue;
            }
            if(count is <1 or >12)throw new InvalidDataException("Invalid friendly group size");
            switch(unit["type"]!.GetValue<string>()){
                case "mbt": tanks+=count; break;
                case "mlrs": guns+=count; break;
            }
            if(unit["reserve"]?.GetValue<bool>()==true){
                int releases=events.SelectMany(e=>e!["do"]!.AsArray())
                    .Count(a=>a![0]!.GetValue<string>()=="ally_spawn"&&a[1]!.GetValue<string>()=="op_"+name);
                if(releases!=1)throw new InvalidDataException("Expected one reinforcement trigger for "+name);
            }
        }
        if(groups.Count+SpareGroups>MaxGroups||events.Count+SpareEvents>MaxEvents||flights+SpareFlights>MaxFlights)
            throw new InvalidDataException("No room for friendly reinforcements on "+plan.map_id);
        if(tsfs!=plan.npc||tanks!=plan.mbt||guns!=plan.guns)
            throw new InvalidDataException("Dispatched allies differ from the campaign allocation");
    }
}
