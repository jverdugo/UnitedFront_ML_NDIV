using System.Text.Json;
using System.Text.Json.Nodes;

sealed partial class Generator {
    // Shares in sixteenths are exact in both JSON readers. Keep total strength,
    // phase clocks, escort counts, native waves and the map-wide cap unchanged.
    record FormationMix(int tanks,int warriors,int grapplers,int destroyers,double width,int speed);
    static readonly FormationMix[] formations=[
        new(9,4,2,1,1.6,34), new(8,3,2,3,1,30), new(5,3,3,5,.75,24),
        new(10,3,2,1,.55,32), new(6,3,4,3,1.35,28), new(6,5,3,2,1.8,35)
    ];
    record Pattern(string name,int[] phases,int screen,int flank);
    static readonly Pattern[] patterns=[
        new("mass",[3,3,2],3,1),new("pincer",[0,4,1],4,5),
        new("rolling",[1,0,5],1,0),new("breakthrough",[2,1,2],2,4),
        new("swarm",[0,5,0],0,3),new("ambush",[5,3,4],5,2),
        new("screen",[4,2,4],2,1),new("elastic",[2,0,3],1,5)
    ];
    static void SetMix(JsonObject group,int index,bool wave,int rank){
        var f=formations[index];
        group["tank"]=f.tanks/16d;
        // Exchange up to two of every 32 slots. The total stays exactly one.
        double shift=(rank-2)/32d;
        group["warrior"]=f.warriors/16d-shift;
        group["grappler"]=f.grapplers/16d;
        group["destroyer"]=f.destroyers/16d+shift;
        if(wave){
            group["spread"]=f.width;
            group["speed"]=f.speed;
        }
    }
    // Predict composition from the very same settings used for dispatch.
    // This copy is for projection only. It never goes to the operations folder.
    internal object Preview(Theater picture,Plan plan,int step,string pilotKey,bool practice=false){
        var op=JsonNode.Parse(plan.body)!.AsObject();
        if(maps[plan.map_id].@base=="black_marrow")return picture.Intel(plan,practice);
        ConfigureForces(op,plan,step,pilotKey);
        return picture.Intel(plan with{body=op.ToJsonString()},practice);
    }
    (int cycle,Pattern pattern) ConfigureForces(JsonObject op,Plan plan,int step,string pilotKey){
        var settings=op["changes"]!.AsObject();
        var add=settings["place"]!["add"]!.AsObject();
        var sets=settings["director"]!["sets"]!.AsObject();
        int offset=Convert.ToInt32(Sign("variants/"+pilotKey)[..6],16);
        int cycle=step+offset;
        var pattern=patterns[cycle%patterns.Length];
        op["_uf"]!["pattern"]=pattern.name;
        bool storm=s.intelligence!=null&&plan.day<=s.storm_days;
        string[] skies=storm?["rain","fog","storm"]:["clear","overcast","rain","fog","storm"];
        settings["weather"]=skies[cycle%skies.Length];
        settings["time_of_day"]=new[]{"day","dawn","dusk","day","night","day","dawn"}[cycle%7];
        int rank=plan.issue==null?2:plan.level;
        for(int i=0;i<3;i++)SetMix(sets["sector"+i]!.AsObject(),pattern.phases[i],true,rank);
        SetMix(sets["vanguard"]!.AsObject(),pattern.screen,true,rank);
        SetMix(sets["flank"]!.AsObject(),pattern.flank,true,rank);
        // Laser escorts must stay behind the first formation.
        sets["flank"]!["speed"]=Math.Min(formations[pattern.screen].speed-2,formations[pattern.flank].speed);
        foreach(var (_,unit) in add)
            if(unit!["kind"]!.GetValue<string>()=="herd")
                SetMix(unit.AsObject(),unit["mix"]?.GetValue<string>() switch{"light"=>0,"heavy"=>2,_=>1},false,rank);

        return (cycle,pattern);
    }
    void ApplyVariant(JsonObject op,Plan plan,int seed,int step,string pilotKey,SurveyUse[] history){
        var map=maps[plan.map_id];
        var settings=op["changes"]!.AsObject();
        var add=settings["place"]!["add"]!.AsObject();
        var sets=settings["director"]!["sets"]!.AsObject();
        var events=settings["events"]!.AsArray();
        var (cycle,pattern)=ConfigureForces(op,plan,step,pilotKey);
        // Seawall can fill the entire active cap before town_hold starts.
        // Give the first two custom formations room, then resume native waves.
        if(map.@base=="seawall"){
            settings["director"]!["mission_waves"]=false;
            events.Add(JsonSerializer.SerializeToNode(new{id="native_waves",after=new[]{"phase0"},
                when=new{t=60},@do=new[]{new[]{"waves","mission","on"}}}));
        }
        var chart=GroundSurvey.For(map);
        if(chart?.axes is not {Length:>0} axes)return;
        static double Distance(int[] a,int[] b)=>Math.Pow(a[0]-b[0],2)+Math.Pow(a[1]-b[1],2);
        var contacts=add.Where(pair=>pair.Key!="insertion").Select(pair=>{
            var unit=pair.Value!;
            bool enemy=unit["kind"]!.GetValue<string>() is "big" or "laser" or "heavy" or "fort" or "herd" or "spawn";
            // A dispatch may change the pilot's start after wake times were set.
            bool openingLaser=pair.Key=="battery1"||unit["beta"]?.GetValue<string>()=="fort_laser"||
                unit["kind"]!.GetValue<string>()=="laser"&&unit["asleep"]?.GetValue<bool>()!=true||
                unit["lasers"]?.GetValue<int>()>0&&unit["reserve"]?.GetValue<bool>()!=true;
            return (at:unit["at"]!.Deserialize<int[]>()!,clearance:openingLaser?LaserBuffer:enemy?1500:200);
        }).ToArray();
        // Use whole measured flight pads. Keep the original launch when every
        // alternative is too close to a sleeping or reserved contact.
        var tactical=TacticalChart.For(map.zone,chart);
        var recent=history.Where(h=>h.zone==map.zone).Take(3).ToArray();
        bool Usable(BattleAxis a)=>tactical==null||tactical.sectors[Array.IndexOf(axes,a)].usable;
        var safe=axes.Where(a=>Usable(a)&&contacts.All(p=>Distance(p.at,a.start)>=p.clearance*p.clearance)).ToArray();
        var route=safe.Length>0?safe[cycle%safe.Length]:axes[seed%axes.Length];
        if(tactical!=null&&safe.Length>0){
            int Score(BattleAxis a){
                int index=Array.IndexOf(axes,a);
                int last=Array.FindIndex(recent,h=>h.axis==index||h.launch.SequenceEqual(a.start));
                return Suitability(tactical.sectors[index],pattern.name)-(last<0?0:(3-last)*60);
            }
            route=safe.OrderByDescending(Score).ThenBy(a=>(Array.IndexOf(axes,a)+cycle)%axes.Length).First();
        }
        int launch=(cycle+(safe.Length%3==0?cycle/Math.Max(1,safe.Length):0))%3;
        if(safe.Length>0&&(launch!=0||contacts.All(p=>p.clearance==200||
            Distance(p.at,NativeStart(map))>=Math.Pow(p.clearance==LaserBuffer?LaserBuffer:1200,2)))){
            add.Remove("insertion");
            settings.Remove("insertion");
            if(launch!=0){
                add["insertion"]=JsonSerializer.SerializeToNode(new{kind="start",at=route.start,face=map.zone=="sakaigawa"?270:0});
                if(launch==2)settings["insertion"]="orbital";
            }
        }
        var start=add["insertion"]?["at"]?.Deserialize<int[]>()??NativeStart(map);
        var other=route.alternate is int j&&Usable(axes[j])?axes[j]:route;
        var assigned=new List<int[]>();
        if(tactical!=null)RouteReserve(add,tactical,start,recent,pattern.name);
        // Change the approach without moving defended posts, hunt targets or
        // the paired vanguard and Laser escort away from one another.
        for(int i=0;i<3;i++){
            var lane=pattern.name switch{
                "pincer"=>i==1?route:other,"ambush"=>i==2?other:route,
                "elastic"=>i==0?route:other,_=>route
            };
            var origin=pattern.name=="mass"?lane.gate:i switch{0=>lane.gate,1=>lane.ridge,_=>lane.screen};
            var target=sets["sector"+i]!["toward"]!.Deserialize<int[]>()!;
            if(tactical!=null){
                var preferred=PickApproach(tactical,map.@base,target,origin,start,pattern.name,
                    sets["sector"+i]!["speed"]!.GetValue<int>(),plan.seconds/3,assigned,recent);
                if(preferred==null)continue; // Retain the mission template when no surveyed line qualifies.
                origin=preferred;
            }
            if(Distance(origin,start)>=1500*1500&&Distance(origin,target)>=950*950){
                add["sector"+i]!["at"]=JsonSerializer.SerializeToNode(origin);
                assigned.Add(origin);
            }
        }
        if(add["push"] is {} push)push["at"]=add["sector2"]!["at"]!.DeepClone();
        // Optional pilot waypoints use radio coordinates. A native mark would
        // divert the AI leader and replace the primary hunt/defense waypoint.
        if(events.Count>119)return;
        bool spanish=locale=="es";
        object[] Radio(string en,string es,int[] pos)=>["packsay","HQ",$"{(spanish?es:en)} [{pos[0]}, {pos[1]}]"];
        object Enter(int[] at)=>new{enter=new{who="player",at,r=400}};
        void Leg(string id,string[] after,object when,params object[][] actions)=>
            events.Add(JsonSerializer.SerializeToNode(new{id,after,when,@do=actions}));
        int[] ridge=pattern.name is "pincer" or "elastic"?other.ridge:route.ridge;
        if(other!=route&&recent.Any(h=>h.objective.SequenceEqual(ridge))){
            var alternative=ridge==route.ridge?other.ridge:route.ridge;
            if(!recent.Any(h=>h.objective.SequenceEqual(alternative)))ridge=alternative;
        }
        int index=Array.IndexOf(axes,route);
        op["_uf"]!["axis"]=index;
        op["_uf"]!["recon"]=JsonSerializer.SerializeToNode(ridge);
        if(tactical!=null){
            var first=add["sector0"]!["at"]!.Deserialize<int[]>()!;
            var to=sets["sector0"]!["toward"]!.Deserialize<int[]>()!;
            var path=tactical.paths.FirstOrDefault(p=>p.from.SequenceEqual(first)&&p.to.SequenceEqual(to));
            if(path!=null){
                int speed=sets["sector0"]!["speed"]!.GetValue<int>();
                int bearing=((int)Math.Round(Math.Atan2(first[0]-to[0],to[1]-first[1])*180/Math.PI)+360)%360;
                int eta=(path.metres+speed-1)/speed;
                var place=tactical.sectors.FirstOrDefault(a=>a.gate.SequenceEqual(first)||a.ridge.SequenceEqual(first)||a.screen.SequenceEqual(first));
                string ground=place==null?"unknown":place.gate.SequenceEqual(first)?place.spawn.type:place.screen.SequenceEqual(first)?place.screenGround.type:place.terrain.type;
                op["_uf"]!["approach"]=JsonSerializer.SerializeToNode(new{bearing,eta,ground,path.visible,path.grade,path.bottleneck});
            }
        }
        var sector=tactical?.sectors[index];
        var recon=tactical?.sectors[ridge==route.ridge?index:Array.IndexOf(axes,other)];
        var rear=add["rear"]!["at"]!.Deserialize<int[]>()!;
        bool extraction=sector is {usable:true,landing.open:>=80,landing.grade:<=10}&&
            pattern.name is "elastic" or "rolling"&&contacts.All(c=>Distance(c.at,route.start)>=c.clearance*c.clearance);
        if(extraction)rear=route.start;
        bool town=recon?.terrain.type=="settlement";
        bool overlook=recon is {terrain.type:"ridge",view:true};
        Leg("patrol",["contact"],new{t=24},Radio("Optional recon 1/2","Recon opcional 1/2",route.screen));
        bool sweep=pattern.name is "mass" or "breakthrough" or "ambush" or "elastic";
        if(sweep){
            Leg("scouted",["patrol"],Enter(route.screen),
                ["packsay","HQ",spanish?"Bate a los BETA. Cuenta el total del vuelo.":"Thin the horde. All flight kills count."]);
            // The kit's counter is cumulative flight kills. Already-earned kills count.
            events.Add(JsonSerializer.SerializeToNode(new{id="suppress",after=new[]{"scouted"},
                when=new{kills=op["_uf"]?["quota"]?.GetValue<int>()/2??60+30*Math.Min(2,plan.level-1)},show=spanish?"BARRIDO OPCIONAL":"OPTIONAL SWEEP",
                @do=new[]{Radio("Sweep 2/2","Barrido 2/2",ridge)}}));
        }else Leg("scouted",["patrol"],Enter(route.screen),Radio(town?"Scout town 2/2":overlook?"Scout overlook 2/2":"Recon 2/2",town?"Explora la ciudad 2/2":overlook?"Explora la cima 2/2":"Recon 2/2",ridge));
        Leg("surveyed",[sweep?"suppress":"scouted"],Enter(ridge),["say","cp_op_supply_inbound"],["supply_drop",ridge,1]);
        Leg("exploit",["surveyed","bonus"],new{t=1},Radio("Forward cache","Depósito avanzado",route.gate));
        Leg("secured",["exploit"],Enter(route.gate),["supply_drop",route.gate,2]);
        Leg("relief",["scouted","setback"],new{t=1},Radio(extraction?"Relay lost. Cover evac pad":"Relay lost. Resupply at rear",extraction?"Enlace perdido. Cubre evacuación":"Enlace perdido. Apoyo atrás",rear));
        if(extraction){
            Leg("pad_in",["relief"],Enter(rear),["packsay","HQ",spanish?"Regresa en 15 s para recibir suministros.":"Cover the pad. Resupply here in 15 s."]);
            Leg("rescued",["pad_in"],new{t=15,enter=new{who="player",at=rear,r=400}},["supply_drop",rear,2]);
        }else Leg("rescued",["relief"],Enter(rear),["supply_drop",rear,2]);
    }
}
