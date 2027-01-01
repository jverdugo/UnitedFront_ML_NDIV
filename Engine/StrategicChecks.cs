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
        if(cfg.scenario=="Japan1998Front")Check(marches>0,"operations executed");
        Console.WriteLine($"PASS strategic {cfg.scenario} days {days} moves {marches} result {w.reason} held {w.held}");
        var active=Fresh();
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
        Console.WriteLine($"PASS intervention {cfg.scenario} day {active.day} {active.outcome} held {active.held} sorties {active.reports.Count}");
        Check(active.outcome=="win","successful intervention "+cfg.scenario);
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
