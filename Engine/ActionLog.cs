using System.Text.Json;
sealed partial class Command {
    public ActionLog Record(World w,Plan p,Result r,Report report,SupplyOrder? job){
        var n=w.nodes[p.node];var d=sectors[p.node];
        using var doc=JsonDocument.Parse(p.body);
        var op=doc.RootElement;
        var changes=op.GetProperty("changes");
        var stamp=op.GetProperty("_uf");
        string Label(string key)=>changes.TryGetProperty(key,out var v)?v.ToString():"";
        var allowed=changes.TryGetProperty("events",out var list)?
            list.EnumerateArray().Select(e=>e.GetProperty("id").GetString()).ToHashSet():[];
        // Validate before the cloned campaign is committed. Older clients may
        // omit telemetry. Never credit an unissued objective or two finishes.
        var flags=(r.events??[]).ToHashSet();
        bool Issued(string id)=>id switch{
            "uf_clear"=>stamp.TryGetProperty("early_clear",out var early)&&early.ValueKind==JsonValueKind.True,
            "uf_extracted"=>stamp.TryGetProperty("exfil",out var pads)&&pads.ValueKind==JsonValueKind.Array&&pads.GetArrayLength()>0,
            "arty_call" or "air_support" or "sky_clear" or "hunt_complete" or "laser_fort_down" or
            "arrived" or "fallback" or "regroup" or "salvaged" or "overrun" or "setback" or
            "bonus" or "intercepted"=>allowed.Contains(id),
            _=>false
        };
        if(flags.Count!=(r.events?.Length??0)||flags.Any(id=>!Issued(id))||
           flags.Contains("uf_clear")&&flags.Contains("uf_extracted")||
           r.special?.Any(pair=>!Species.Contains(pair.Key)||pair.Value is <0 or >1000000)==true)
            throw new InvalidOperationException("Invalid or stale result");
        bool Fired(string id)=>allowed.Contains(id)&&flags.Contains(id);
        bool sky=Fired("sky_clear")||Fired("hunt_complete"),fort=Fired("laser_fort_down");
        bool arty=Fired("arty_call")&&r.bonus&&p.guns>0,air=Fired("air_support")&&sky;
        bool clear=r.win&&flags.Contains("uf_clear")&&stamp.TryGetProperty("early_clear",out var ec)&&ec.ValueKind==JsonValueKind.True;
        bool exit=r.win&&flags.Contains("uf_extracted")&&stamp.TryGetProperty("exfil",out var ex)&&ex.ValueKind==JsonValueKind.Array;
        string finish=!r.win?"Defeat":r.pyrrhic?"Salvage":clear?"Area clear":exit?"Extraction":Fired("arrived")?"Convoy":"Victory";
        int beforeFuel=d.fuel,beforeAmmo=n.ammo,beforeParts=d.parts;
        if(p.issue is {} issue&&issue.source==p.node){
            beforeFuel+=report.depotFuel;
            beforeAmmo+=report.depotAmmo;
        }
        d.fuel=Math.Max(0,d.fuel-(air?3:0)-(p.issue==null&&p.mbt>0?1:0));
        n.ammo=Math.Max(0,n.ammo-(p.issue==null&&arty?2:0));
        if(r.setback&&allowed.Contains("setback")){
            d.damage=Math.Min(100,d.damage+20);
            if(n.facility!=null)n.integrity=Math.Max(0,n.integrity-10);
        }
        if(r.win&&!r.pyrrhic&&(p.kind=="Escort"||p.wall_delivery)&&report.ammo>0){
            // Use the credited delivery, including participation scaling. A
            // successful convoy can build reserves above automatic replenishment.
            int Unload(int local,int daily)=>Space(local,4*daily,Math.Min(report.ammo,3*daily));
            d.fuel+=Unload(d.fuel,d.Fuel(n));
            d.parts+=Unload(d.parts,d.Parts(n));
            int crates=Unload(n.ammo,d.Ammo(n));
            n.ammo+=crates;w.stock.ammo-=crates;
        }
        // Named triggers give lower bounds. Remaining specialist losses are
        // proportional estimates, never extra kills on top of the accepted tally.
        var prior=new Dictionary<string,int>(d.enemy);
        int credited=report.delta!.kills;
        Attrition(p.node,credited,report.before.beta);
        // Observations are capped by the issued operation. Never credit additional sector kills.
        Dictionary<string,int> observed=[];
        if(r.special!=null&&changes.TryGetProperty("place",out var place)&&place.TryGetProperty("add",out var units)){
            foreach(var unit in units.EnumerateObject()){
                if(!unit.Value.TryGetProperty("beta",out var beta)||beta.ValueKind!=JsonValueKind.String)continue;
                string type=beta.GetString()!;
                if(Species.Contains(type)&&r.special.GetValueOrDefault(type)>observed.GetValueOrDefault(type))
                    observed[type]=observed.GetValueOrDefault(type)+1;
            }
        }
        // The native debrief includes escorts from scheduled waves and placed herds.
        if(r.special?.GetValueOrDefault("laser") is >0){
            int limit=0;
            int Escorts(JsonElement item)=>item.TryGetProperty("lasers",out var n)?n.GetInt32():0;
            if(changes.TryGetProperty("director",out var director)&&director.TryGetProperty("sets",out var groups))
                foreach(var group in groups.EnumerateObject())
                    limit+=Escorts(group.Value)*group.Value.GetProperty("waves").GetInt32();
            if(changes.TryGetProperty("place",out var layout)&&layout.TryGetProperty("add",out var placed))
                foreach(var entry in placed.EnumerateObject()){
                    var unit=entry.Value;
                    if(!unit.TryGetProperty("kind",out var kind))continue;
                    if(kind.GetString()=="herd")limit+=Escorts(unit);
                    if(kind.GetString()=="laser")limit+=unit.TryGetProperty("count",out var size)?size.GetInt32():1;
                }
            int confirmed=Math.Min(Math.Min(limit,report.beta),r.special["laser"]);
            if(confirmed>0)observed["laser"]=confirmed;
        }
        int budget=credited;
        Dictionary<string,int> losses=[];
        foreach(string type in Species.OrderByDescending(observed.ContainsKey)){
            int count=prior.GetValueOrDefault(type);
            int floor=type=="laser"&&sky?4:type=="fort_laser"&&fort?1:0;
            floor=Math.Max(floor,(int)Math.Floor(observed.GetValueOrDefault(type)*report.delta.weight));
            int lost=Math.Min(budget,Math.Min(count,Math.Max(floor,count-d.enemy[type])));
            d.enemy[type]=count-lost;budget-=lost;
            if(lost>0)losses[type]=lost;
        }
        if(r.win){
            d.seen=new(d.enemy);d.observed=w.day;
            d.trend=d.observed==0?0:n.beta-d.estimate;d.estimate=n.beta;
        }
        int points=0;
        if(job!=null&&report.delta.loadout?.order>0){
            var updated=w.fleet!.orders.FirstOrDefault(x=>x.ticket==job.ticket)??w.fleet.previous;
            if(updated!=null&&updated.ticket==job.ticket)points=updated.success-job.success-(updated.failure-job.failure);
        }
        return new(p.map_id,Generator.Rank(op),Label("weather"),Label("time_of_day"),finish,arty,air,sky,fort,
            d.fuel-beforeFuel,n.ammo-beforeAmmo,d.parts-beforeParts,points==0?null:job?.reward,points,losses,observed,flags.Order().ToArray());
    }
}
