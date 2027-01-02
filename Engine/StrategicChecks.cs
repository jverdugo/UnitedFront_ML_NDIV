static class StrategicChecks {
    static void Check(bool valid,string name){
        if(!valid)throw new Exception("Strategic check failed: "+name);
    }
    public static void Run(string path,Config cfg,Scenario s,Dictionary<string,Terrain> maps,Dictionary<string,string> lang,DateTimeOffset now){
        var ai=new Director(s,false,cfg);
        var generator=new Generator(s,maps,lang,new byte[32],settings:cfg);
        World Fresh(){
            var w=new World{nodes=Json.Clone(s.nodes),stock=Json.Clone(s.stock),deadline=now.AddHours(1)};
            w.command=Command.Start(w,s);
            return w;
        }
        var w=Fresh();var c=w.command!;
        var h=w.nodes[s.@base];var depot=c.sectors[s.@base];
        int ready=depot.Ready(h);
        depot.fuel=h.ammo=depot.parts=0;
        Check(depot.Ready(h)<ready&&c.Mission(s.@base,h)=="Escort","supply and mission");
        foreach(int control in new[]{49,1}){
            h.control=control;ai.Decide(w);
            Check(w.outcome=="","positive HQ control keeps campaign active");
        }
        h.control=0;ai.Advance(w);
        Check(w.outcome=="loss"&&w.reason=="base_lost","immediate HQ defeat");
        if(cfg.scenario=="Japan1998Front"){
            var zero=Fresh();
            zero.day=15;zero.campaign="zero-armor";
            zero.command!.hubs=[];
            zero.stock.ammo=120;
            int slot=0;
            foreach(var n in zero.nodes.Values){
                n.mbt=n.tsf=n.mlrs=n.infantry=0;
                n.control=0;n.beta=slot++<14?4407:0;
            }
            var orders=generator.Orders(zero,"pilot");
            var other=generator.Orders(Json.Clone(zero),"wing");
            var counts=Enumerable.Range(1,4).Select(i=>orders.Values.Count(p=>p.level==i)).ToArray();
            Check(orders.Count==14&&counts.All(x=>x>0)&&counts[3]<=4,"tankless board diversity");
            var tasks=new HashSet<string>();
            int index=0;
            foreach(var plan in orders.Values){
                Check(other[plan.node].level==plan.level,"pilot-independent rank");
                var flight=generator.Dispatch(plan,zero.campaign,"pilot",++index,0);
                var op=Json.Parse<System.Text.Json.JsonElement>(flight.body);
                string grade=Generator.Rank(op);
                Check(grade=="CBAS"[plan.level-1].ToString()&&plan.seconds==new[]{600,720,840,900}[plan.level-1],"signed tactical grade and duration");
                var stamp=op.GetProperty("_uf");
                string task=stamp.GetProperty("task").GetString()!;
                tasks.Add(task);
                var events=op.GetProperty("changes").GetProperty("events").EnumerateArray().ToDictionary(x=>x.GetProperty("id").GetString()!);
                if(task=="reconRun")Check(events.ContainsKey("wp3")&&!events.ContainsKey("withdraw")&&!events.ContainsKey("clearance")&&
                    events["extract"].GetRawText().Contains("obj_done")&&
                    events["recon_complete"].GetProperty("after").EnumerateArray().Select(x=>x.GetString()).SequenceEqual(new[]{"extract"})&&
                    events["recon_complete"].GetProperty("when").GetProperty("objectives").GetString()=="done"&&
                    events["recon_complete"].GetProperty("do")[0][0].GetString()=="win","Recon wins on survival and active defense alone");
                if(task=="strikeRaid")Check(events["clearance"].GetProperty("after")[0].GetString()=="bonus","raid objective");
                var intel=Json.Parse<System.Text.Json.JsonElement>(Json.Encode(Theater.Project(flight,0,0,s.mix)));
                Check(intel.GetProperty("rank").GetString()==grade&&intel.GetProperty("task").GetString()==task,"briefing under fog");
                if(plan.level==4){
                    var copy=Json.Clone(zero);
                    var report=ai.Settle(copy,flight,new(flight.mission_id,flight.file_hash,Json.Random(),true,20,0,flight_kills:20));
                    Check(report.ammo+flight.cost==4+(flight.kind=="Escort"||flight.wall_delivery?s.delivery:0),"S ammunition reward");
                }
                if(flight.map_id=="shiomi")
                    foreach(var unit in op.GetProperty("changes").GetProperty("place").GetProperty("add").EnumerateObject())
                        if(unit.Value.GetProperty("kind").GetString()=="big"&&unit.Value.GetProperty("beta").GetString()=="aberrant_brute")
                            Check(unit.Value.GetProperty("at")[1].GetInt32()>=-9500,"Seawall patrol on land");
                File.WriteAllText(path+"-ranks-"+index+".json",flight.body);
            }
            Check(tasks.Contains("reconRun")&&tasks.Contains("strikeRaid"),"low rank enemy operations");
            var covered=Json.Clone(zero);
            covered.command!.Escort(covered.day);
            covered.command.Escort(covered.day);
            Check(covered.command.Remaining(covered.day)==Command.MaxCoverage,"full convoy coverage");
            foreach(var stream in new string?[]{null,"pilot","wing"}){
                var board=generator.Orders(covered,stream);
                var deliveryPlan=board.Values.Single(p=>p.kind=="Escort"||p.wall_delivery);
                Check(board.Count==14&&deliveryPlan.cost<=4,"full coverage retains one affordable supply mission");
                if(stream==null)covered.played.Add(deliveryPlan.node);
            }
            Check(generator.Orders(covered).Values.Any(p=>p.kind=="Escort"||p.wall_delivery),"replace played supply mission");
            var filtered=generator.Orders(covered,"pilot");
            filtered.Remove(filtered.Values.Single(p=>p.kind=="Escort"||p.wall_delivery).node);
            var pinned=filtered.Values.First();
            generator.EnsureSupply(covered,filtered,"pilot",pinned:pinned.node);
            Check(filtered[pinned.node]==pinned&&filtered.Values.Any(p=>p.kind=="Escort"||p.wall_delivery),
                "refresh preserves accepted mission and replaces missing supply");
            var raidOnly=Json.Clone(covered);raidOnly.played.Clear();
            var raidNode=raidOnly.nodes.First(x=>x.Key!=s.@base&&x.Value.beta>=1000);
            foreach(var node in raidOnly.nodes.Values)node.beta=0;
            raidNode.Value.beta=4407;
            raidNode.Value.defending=s.@base;
            var defense=generator.Orders(raidOnly,"wing").Values.Single();
            Check(defense.kind=="Defense"&&defense.wall_delivery,"raid-only board preserves defense with delivery credit");
            ai.Settle(raidOnly,defense,new(defense.mission_id,defense.file_hash,Json.Random(),true,0,0));
            Check(raidOnly.command!.convoys==covered.command.convoys+1,"raid delivery settles once");
            Console.WriteLine("PASS continuous supply at full coverage, played sectors, pinned missions and raids");
            var assets=Fresh();
            var location=assets.nodes[s.@base];var warehouse=assets.command!.sectors[s.@base];
            location.mbt=0;location.tsf=6;location.mlrs=2;location.beta=1800;location.control=90;
            int prepared=new Theater(s,assets).Threat(s.@base);
            location.ammo=warehouse.fuel=warehouse.parts=0;
            int depleted=new Theater(s,assets).Threat(s.@base);
            Check(prepared==1&&depleted>prepared,"depleted stores raise threat without changing tank count");
            var ids=zero.nodes.Keys.Take(20).ToArray();
            foreach(var n in zero.nodes.Values){n.control=100;n.beta=1000;n.tsf=12;n.ammo=20;n.logistics=50;}
            foreach(var d in zero.command.sectors.Values)d.fuel=d.parts=20;
            var table=new[]{new[]{10,7,3,0},new[]{5,8,6,1},new[]{2,6,9,3},new[]{1,4,9,6}};
            for(int row=0;row<4;row++){
                foreach(var n in zero.nodes.Values){n.control=new[]{100,55,15,0}[row];n.beta=row==3?4407:1000;}
                var spread=Generator.Ranks(zero,new Theater(s,zero),ids);
                Check(Enumerable.Range(1,4).Select(i=>spread.Values.Count(x=>x==i)).SequenceEqual(table[row]),"rank weights "+row);
            }
            Console.WriteLine($"PASS day 15 tankless board C/B/A/S {string.Join("/",counts)}, threat weights, resources, dispatch and rewards");
            var opening=Fresh();
            var routes=opening.command!;
            Check(routes.Remaining(1)==4&&!routes.SuppliedForVictory(opening),"opening grace is not victory");
            var escort=generator.Orders(opening).Values.First(p=>p.kind=="Escort"||p.wall_delivery);
            foreach(bool salvage in new[]{false,true}){
                var failed=Json.Clone(opening);
                ai.Settle(failed,escort,new(escort.mission_id,escort.file_hash,Json.Random(),salvage,0,0,pyrrhic:salvage));
                Check(failed.command!.convoys==0&&failed.command.convoyUntil==4,"no coverage for defeat or salvage");
            }
            ai.Settle(opening,escort,new(escort.mission_id,escort.file_hash,Json.Random(),true,0,0));
            Check(routes.convoys==1&&routes.Remaining(1)==11,"escort renews seven days");
            routes.Escort(1);
            Check(Json.Clone(opening).command!.Remaining(1)==14,"saved coverage cap");
            var decision=Fresh();
            decision.day=s.days;
            foreach(var n in decision.nodes.Values)n.control=100;
            ai.Decide(decision);
            Check(decision.reason=="convoy_shortage"&&decision.outcome=="loss","territory alone cannot win");
            decision.command!.Escort(decision.day);
            ai.Decide(decision);
            Check(decision.outcome=="win","last-day relief secures held objectives");
            var neglected=Fresh();
            neglected.command!.convoyUntil=1;neglected.day=2;
            neglected.nodes["omuta"].beta=0;
            var beforeControl=neglected.nodes["omuta"].control;
            ai.Advance(neglected);
            Check(neglected.nodes["omuta"].control<beforeControl,"overdue rear sectors lose ground");
            var combat=Fresh();
            int missions=0;
            var campaignAi=new Director(s,false,cfg with{player_supply=true});
            while(combat.outcome==""&&combat.day<=90){
                var plan=generator.Orders(combat).Values.FirstOrDefault(x=>x.kind!="Escort"&&!x.wall_delivery);
                if(plan!=null){
                    int tally=Math.Min(500,plan.beta);
                    var victory=new Result(plan.mission_id,plan.file_hash,Json.Random(),true,tally,0,flight_kills:tally);
                    var action=campaignAi.Settle(combat,plan,victory,new(1,1,1,1));
                    combat.command!.Record(combat,plan,victory,action,null);
                    missions++;
                }
                campaignAi.Advance(combat);
            }
            Check(missions>0&&combat.outcome=="loss"&&combat.command!.convoys==0,"combat-only intervention cannot win");
            Console.WriteLine($"PASS campaign convoy requirement, deadline, erosion, combat-only loss on day {combat.day}");
            var isolated=Fresh();
            var supply=isolated.command!;
            Check(supply.hubs!.Distinct().Count()==3&&!supply.hubs!.Contains(s.@base)&&
                Json.Clone(isolated).command!.hubs!.SequenceEqual(supply.hubs!),"persistent distribution hubs");
            supply.hubs=[];
            var b=isolated.nodes["beppu"];
            b.beta=4407;b.mbt=0;b.mlrs=2;b.tsf=6;
            isolated.nodes["usa"].control=32;
            isolated.nodes["oita"].control=37;
            isolated.nodes["kusu"].control=28;
            var local=supply.sectors["beppu"];
            isolated.stock.ammo=0;
            local.fuel=7;b.ammo=6;
            Plan Offer()=>generator.Orders(isolated)["beppu"];
            var full=Offer();
            Check(full.issue?.reason=="isolated"&&full.npc==4&&full.guns==2&&full.cost==0,"Beppu local support");
            generator.Dispatch(full,isolated.campaign,"pilot",1,1);
            var settled=Json.Clone(isolated);
            ai.Settle(settled,full,new(full.mission_id,full.file_hash,Json.Random(),false,0,0));
            Check(settled.nodes["beppu"].ammo==0&&settled.command!.sectors["beppu"].fuel==3,"local settlement");
            var pooled=Json.Clone(isolated);
            pooled.command!.hubs=["beppu"];
            pooled.nodes["beppu"].ammo=2;
            pooled.command.sectors["beppu"].fuel=1;
            pooled.stock.ammo=30;
            var backed=generator.Orders(pooled)["beppu"];
            Check(backed.issue is {ammo:2,fuel:1,reserveFuel:3}&&backed.guns==2&&backed.npc==4,"local first with HQ fallback");
            b.ammo=1;
            Check(Offer().npc==2&&Offer().guns==0,"reduced flight");
            b.ammo=local.fuel=local.parts=0;
            var idle=Json.Clone(isolated);
            idle.command!.orders.Clear();
            ai.Advance(idle);
            var plant=idle.command.sectors["beppu"];
            Check(idle.day==2&&idle.reports.Count==0&&idle.nodes["beppu"].ammo==3&&plant.fuel==2&&plant.parts==1,
                "production at unattended day boundary");
            var reloaded=Json.Clone(idle);
            reloaded.day=1;
            reloaded.command!.Produce(reloaded,s);
            Check(reloaded.nodes["beppu"].ammo==3&&reloaded.command.sectors["beppu"].parts==1,"no repeated shift on reload");
            Check(Offer().npc+Offer().guns+Offer().mbt==0,"exhausted pocket");
            supply.Deliver(isolated,s,new Theater(s,isolated));
            supply.Produce(isolated,s);
            Check(b.ammo==3&&local.fuel==2&&local.received==0,"isolated production");
            var convoy=Json.Clone(isolated);
            var job=generator.Orders(convoy)["beppu"];
            Check(job.kind=="Escort"||job.wall_delivery,"stock shortage offers relief");
            var resultWin=new Result(job.mission_id,job.file_hash,Json.Random(),true,0,0);
            var delivered=ai.Settle(convoy,job,resultWin,new(1,1,1,1));
            convoy.command!.Record(convoy,job,resultWin,delivered,null);
            var after=convoy.command.sectors["beppu"];
            Check(convoy.nodes["beppu"].ammo==3*after.Ammo(b)&&after.fuel==3*after.Fuel(b)&&
                after.parts==4*after.Parts(b)&&convoy.stock.ammo>=0,"escort builds a combat reserve");
            var passive=Json.Clone(isolated);
            var site=passive.nodes["beppu"];
            var stores=passive.command!.sectors["beppu"];
            for(int day=2;day<=8;day++){
                passive.day=day;
                passive.command.Produce(passive,s);
            }
            Check(site.ammo==2*stores.Ammo(site)&&stores.fuel==2*stores.Fuel(site)&&
                stores.parts==2*stores.Parts(site),"passive local ceiling");
            passive.stock.ammo=Command.AmmoLimit(s)+9;
            passive.day++;passive.command.Produce(passive,s);
            Check(passive.stock.ammo==Command.AmmoLimit(s)+9,"existing surplus preserved");
            // A contested terminal can receive deliveries but cannot manufacture
            // cargo for itself or export to HQ, even with a working road.
            foreach(var n in passive.nodes.Values){n.icon="town";n.facility=null;}
            site.icon="city";site.links=[s.@base];
            passive.nodes[s.@base].links=["beppu"];
            passive.stock.ammo=passive.command.fuel=passive.command.parts=0;
            foreach(int control in new[]{49,0}){
                site.control=control;
                passive.day++;passive.command.Produce(passive,s);
                Check(passive.stock.ammo+passive.command.fuel+passive.command.parts==0,"no enemy exports");
                site.ammo=stores.fuel=stores.parts=0;
                passive.day++;passive.command.Produce(passive,s);
                Check(site.ammo+stores.fuel+stores.parts==0,"no local production below 50%");
                site.ammo=2*stores.Ammo(site);stores.fuel=2*stores.Fuel(site);stores.parts=2*stores.Parts(site);
            }
            site.control=50;
            passive.day++;passive.command.Produce(passive,s);
            Check(passive.stock.ammo==3&&passive.command.fuel==2&&passive.command.parts==1,"recaptured site exports one shift");
            var fallen=Json.Clone(isolated);
            fallen.command!.orders.Clear();
            var front=fallen.nodes["beppu"];
            front.control=50;front.beta=60000;
            front.tsf=front.mlrs=front.mbt=front.infantry=front.ammo=0;
            var plantDepot=fallen.command.sectors["beppu"];
            plantDepot.fuel=plantDepot.parts=0;
            ai.Advance(fallen);
            Check(front.control<50&&front.ammo+plantDepot.fuel+plantDepot.parts==0,"lost during combat before production");
            Console.WriteLine("PASS daily passive output, reload, ceilings, offline site and convoy reserves");
            b.ammo=local.fuel=0;
            var donor=isolated.nodes["usa"];
            donor.control=75;donor.mbt=4;donor.links=["beppu"];
            isolated.stock.ammo=0;
            supply.sectors["usa"].fuel=donor.ammo=8;
            var rescue=Offer();
            Check(rescue.issue?.source=="usa"&&rescue.mbt==2,"neighbor relief");
            ai.Settle(isolated,rescue,new(rescue.mission_id,rescue.file_hash,Json.Random(),false,0,1));
            Check(donor.mbt==3&&donor.ammo<8&&b.mbt==0&&b.ammo==0,"donor costs and losses");

            var bypass=Fresh();
            var net=bypass.command!;
            net.hubs=[];
            // Two parallel routes. The first relay can handle only four crates.
            foreach(var x in bypass.nodes.Values)x.links=[];
            bypass.nodes[s.@base].links=["usa","kusu"];
            foreach(var key in new[]{"usa","kusu"}){
                var relay=bypass.nodes[key];
                relay.links=[s.@base,"beppu"];relay.control=90;
                relay.logistics=key=="kusu"?0:90;
            }
            var sink=bypass.nodes["beppu"];
            sink.links=["usa","kusu"];sink.icon="town";sink.ammo=0;
            bypass.stock.ammo=100;
            net.Deliver(bypass,s,new Theater(s,bypass));
            var receipt=net.sectors["beppu"];
            Check(receipt.routes.Count==2&&receipt.received==receipt.demand&&sink.ammo==receipt.received,
                "second route after first relay saturates");
            net.hubs=["usa"];
            bypass.nodes[s.@base].links=[];
            Check(new Theater(s,bypass).Supplied("beppu"),"independent hub entry");
            bypass.nodes["usa"].control=0;
            Check(!new Theater(s,bypass).Supplied("beppu"),"lost hub closes");
            Console.WriteLine("PASS Beppu support, production, relief, hub persistence and secondary routes");
            var trial=Fresh();
            var cmd=trial.command!;
            var order=cmd.orders.First();
            trial.day=order.due;
            Check(cmd.Due(trial).Contains(order.column),"timed launch");
            cmd.sectors[order.column.from].fuel=0;
            Check(!cmd.Due(trial).Contains(order.column),"fuel gates march");
            var destination=trial.nodes[order.column.to];
            var store=cmd.sectors[order.column.to];
            destination.ammo=store.fuel=store.parts=0;
            trial.nodes[s.@base].integrity=0;
            cmd.Deliver(trial,s,new Theater(s,trial));
            Check(store.received==0,"broken HQ cuts deliveries");
            trial.nodes[s.@base].integrity=100;
            cmd.Deliver(trial,s,new Theater(s,trial));
            Check(store.received>0,"restored route");
            using var pending=new Campaign(path+"-hq",cfg with{mode="multiplayer"},s,maps,lang,now);
            var launch=pending.OffersFor("pilot").Values.First();
            pending.Reserve("pilot",new(launch.mission_id,launch.file_hash,Json.Random()),now);
            pending.World.nodes[s.@base].control=1;
            pending.Tick(now);
            Check(pending.World.outcome=="","1% HQ preserves active flight");
            pending.World.nodes[s.@base].control=0;
            pending.Tick(now);
            Check(pending.World.outcome=="loss"&&pending.World.phase=="ended"&&pending.World.final_until==null,"HQ overrides flight grace");
        }
        w=Fresh();int marches=0,days=0;
        while(w.outcome==""&&days++<90){
            var offers=generator.Orders(w);
            foreach(var p in offers.Values)Check(p.cost>=0&&p.beta>0,"plan");
            var before=w.nodes.Values.Sum(n=>(long)n.Personnel)+w.stock.Personnel;
            ai.Advance(w);
            var f=w.front!;
            marches+=f.moves.Count(m=>m.beta==0);
            Check(w.nodes.Values.Sum(n=>(long)n.Personnel)+w.stock.Personnel==before+(f.supply?.Personnel??0)-f.losses.Personnel,"personnel conservation");
            Check(w.nodes.Keys.ToHashSet().SetEquals(w.command!.sectors.Keys),"depot lifecycle");
            Check(w.nodes.Values.All(n=>n.ammo>=0&&n.mbt>=0&&n.infantry>=0&&n.logistics>=0&&n.tsf>=0&&n.mlrs>=0&&n.beta>=0),"node inventory");
            Check(w.command.sectors.Values.All(d=>d.fuel>=0&&d.parts>=0&&d.enemy.Values.All(v=>v>=0)),"nonnegative stocks");
            Check(w.stock.ammo>=0&&w.command.parts>=0&&w.command.fuel>=0,"HQ stocks");
        }
        Check(w.outcome=="loss","unattended campaign loses");
        if(cfg.scenario=="Japan1998Front")Check(marches>0,"operations executed");
        Console.WriteLine($"PASS strategic {cfg.scenario} days {days} moves {marches} result {w.reason} held {w.held}");
        // Replay the same mission ranks and supply network on every run.
        // Live campaigns independently shuffle the three distribution hubs.
        var active=Fresh();
        active.campaign="intervention-1";
        active.command!.hubs=active.nodes.Keys
            .Where(k=>k!=s.@base&&Command.CanDispatch(active.nodes[k]))
            .Order(StringComparer.Ordinal).Take(3).ToArray();
        var stockAi=new Director(s,false,cfg with{player_supply=s.days>7});
        for(int i=0;i<90&&active.outcome=="";i++){
            foreach(var p in generator.Orders(active).Values.OrderByDescending(p=>p.priority)){
                if(p.cost>active.stock.ammo)continue;
                int kills=Math.Min(p.beta,1400);
                var r=new Result(p.mission_id,p.file_hash,Json.Random(),true,kills,0,flight_kills:kills);
                var applied=stockAi.Settle(active,p,r,new(1,1,1,1));
                active.command!.Record(active,p,r,applied,null);
            }
            stockAi.Advance(active);
        }
        var summary=$"intervention {cfg.scenario} day {active.day} {active.outcome} ({active.reason}) held {active.held}/{s.hold} sorties {active.reports.Count} convoys {active.command!.convoys}";
        Check(active.outcome=="win"&&active.command.convoys>0,summary);
        Console.WriteLine("PASS "+summary);
        Result result;
        using(var game=new Campaign(path,cfg,s,maps,lang,now)){
            var offer=game.OffersFor("solo").Values.First();
            game.Accept("solo",offer.mission_id,now,Json.Random());
            var p=game.OffersFor("solo")[offer.node];
            var claim=new Claim(p.mission_id,p.file_hash,Json.Random(),s.extensions.Keys.ToArray());
            game.Reserve("solo",claim,now);
            result=new(p.mission_id,p.file_hash,claim.sortie_id,true,25,0,flight_kills:25,bonus:true,setback:true,events:["setback"]);
        }
        using(var game=new Campaign(path,cfg,s,maps,lang,now)){
            var report=game.Submit("solo",result,now);
            Check(report.action!=null&&report.action.map!=""&&report.delta?.kills==25,"solo action");
            Check(game.World.command!.sectors[report.node].damage==20||report.kind=="Marrow","relay");
        }
        using(var game=new Campaign(path,cfg,s,maps,lang,now)){
            game.Submit("solo",result,now);
            Check(game.World.reports.Count==1&&game.World.totals.beta==25,"replay after restart");
            game.World.nodes[s.@base].control=0;
            game.Tick(now);
            Check(game.World.reason=="base_lost"&&game.World.outcome=="loss"&&game.OffersFor("solo").Count==0,"HQ closes offers");
        }
    }
}
