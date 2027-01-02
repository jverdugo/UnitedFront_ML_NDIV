static class Checks {
    static void CheckLaserStart(System.Text.Json.JsonElement op,Terrain map){
        var change=op.GetProperty("changes");
        var add=change.GetProperty("place").GetProperty("add");
        var start=add.TryGetProperty("insertion",out var pad)
            ?pad.GetProperty("at").EnumerateArray().Select(x=>x.GetInt32()).ToArray():Generator.NativeStart(map);
        var events=change.GetProperty("events").EnumerateArray().ToDictionary(e=>e.GetProperty("id").GetString()!);
        foreach(var entry in add.EnumerateObject()){
            var unit=entry.Value;
            string? kind=unit.GetProperty("kind").GetString();
            if(kind=="heavy"){
                var when=events[entry.Name+"_in"].GetProperty("when");
                Assert(unit.GetProperty("reserve").GetBoolean() &&
                    (when.GetProperty("t").GetInt32()>=90||map.@base=="hive_landing_horde"&&
                        when.GetProperty("reached").GetString()=="hh_heavy_done"),"opening Heavy Laser "+map.id);
                continue;
            }
            if(kind!="laser"&&!(unit.TryGetProperty("lasers",out var escort)&&escort.GetInt32()>0))continue;
            var at=unit.GetProperty("at");
            if(Math.Pow(at[0].GetInt32()-start[0],2)+Math.Pow(at[1].GetInt32()-start[1],2)>=3000*3000)continue;
            string activation=entry.Name=="lookout"?"hunt_in":entry.Name+"_in";
            Assert(unit.TryGetProperty(kind=="laser"?"asleep":"reserve",out var waiting)&&waiting.GetBoolean()&&
                events[activation].GetProperty("when").GetProperty("t").GetInt32()>=60,
                "close opening Laser "+map.id+" "+entry.Name);
        }
        var flank=change.GetProperty("director").GetProperty("sets").GetProperty("flank");
        Assert(flank.GetProperty("lasers").GetInt32()==0||
            events["flank_on"].GetProperty("when").GetProperty("t").GetInt32()+flank.GetProperty("first").GetInt32()>=60,
            "opening Laser escort "+map.id);
    }
    static void Assert(bool ok,string context){if(!ok)throw new Exception(context);}
    static void Reject(Action act){try{act();}catch(InvalidOperationException){return;}throw new Exception("Should reject");}
    static void CheckVariants(Generator generator,World world,Plan template,Scenario rules,string dir){
        Assert(MissionCapacity.FitsOffer(57,106)&&!MissionCapacity.FitsOffer(58,106)&&!MissionCapacity.FitsOffer(57,107),
            "reserve variant and reinforcement space");
        var styles=new HashSet<string>();
        var starts=new HashSet<string>();
        var mixes=new HashSet<string>();
        var skies=new HashSet<string>();
        var lights=new HashSet<string>();
        SurveyUse[] history=[];
        for(int step=0;step<8;step++){
            var plan=generator.Dispatch(template,world.campaign,"route-test",step+1,step,history);
            var usage=Generator.ReadUse(plan)??throw new Exception("No survey usage");
            history=[usage,..history.Take(2)];
            var doc=Json.Parse<System.Text.Json.JsonElement>(plan.body);
            var changes=doc.GetProperty("changes");
            var style=doc.GetProperty("_uf").GetProperty("pattern").GetString()!;
            Assert(styles.Add(style),"no repeated pattern within a rotation");
            skies.Add(changes.GetProperty("weather").GetString()!);
            lights.Add(changes.GetProperty("time_of_day").GetString()!);
            var add=changes.GetProperty("place").GetProperty("add");
            starts.Add(add.TryGetProperty("insertion",out var pad)?pad.GetProperty("at").GetRawText():"native");
            var events=changes.GetProperty("events").EnumerateArray().ToDictionary(e=>e.GetProperty("id").GetString()!);
            Assert(events.Count<=128&&events["exploit"].GetProperty("after")[1].GetString()=="bonus"&&
                events["relief"].GetProperty("after")[1].GetString()=="setback","conditional patrol branches");
            if(doc.GetProperty("base").GetString()=="seawall")
                Assert(!changes.GetProperty("director").GetProperty("mission_waves").GetBoolean()&&
                    events["native_waves"].GetProperty("do")[0][2].GetString()=="on","Seawall opening window");
            var prior=new HashSet<string>();
            foreach(var (id,ev) in events){
                if(ev.TryGetProperty("after",out var parents))
                    Assert(parents.EnumerateArray().All(p=>prior.Contains(p.GetString()!)),"missing event parent "+id);
                prior.Add(id);
            }
            var projected=rules.mix.Keys.ToDictionary(k=>k,k=>0d);
            void Count(System.Text.Json.JsonElement group,int size){
                Assert(projected.Keys.Sum(k=>group.GetProperty(k).GetDouble())==1,"custom class shares");
                foreach(var k in projected.Keys)projected[k]+=group.GetProperty(k).GetDouble()*size;
            }
            foreach(var pair in changes.GetProperty("director").GetProperty("sets").EnumerateObject()){
                var group=pair.Value;
                Count(group,group.GetProperty("size").GetInt32()*group.GetProperty("waves").GetInt32());
            }
            foreach(var unit in add.EnumerateObject().Select(p=>p.Value))
                if(unit.GetProperty("kind").GetString()=="herd")Count(unit,unit.GetProperty("count").GetInt32());
            foreach(int level in new[]{0,1,2}){
                var intel=Json.Parse<System.Text.Json.JsonElement>(Json.Encode(Theater.Project(plan,level,500,rules.mix)));
                var support=intel.GetProperty("support");
                Assert(support.GetProperty("air").GetString()==(events.ContainsKey("air_support")?"clear":"none"),"Rei bomber eligibility");
                string task=plan.guns==0?"none":doc.GetProperty("base").GetString()=="seawall"?"wall":
                    plan.kind=="Attack"?"cluster":plan.kind=="Escort"?"kills":"scout";
                Assert(support.GetProperty("artillery").GetString()==task,"Rei artillery unlock "+task);
                if(task=="scout")Assert(events["bonus"].GetProperty("when").GetProperty("enter").GetProperty("who").GetString()=="flight"&&
                    support.GetProperty("requirement").GetInt32()==260,"shared scout radius");
                if(task=="kills")Assert(support.GetProperty("requirement").GetInt32()==events["bonus"].GetProperty("when").GetProperty("kills").GetInt32(),"shared flight quota");
                if(plan.guns>0)Assert(support.GetProperty("duration").GetInt32()==30,"Rei barrage duration");
                Assert(intel.GetProperty("pattern").GetString()==(level==2?style:null),"profile disclosure");
                var route=intel.GetProperty("approach");
                if(level<2)Assert(route.ValueKind==System.Text.Json.JsonValueKind.Null,"redact approach");
                if(route.ValueKind==System.Text.Json.JsonValueKind.Object){
                    var target=changes.GetProperty("director").GetProperty("sets").GetProperty("sector0");
                    var to=target.GetProperty("toward").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
                    var from=usage.origins[0];
                    int travel=(int)Math.Ceiling(Math.Round(Math.Sqrt(Math.Pow(to[0]-from[0],2)+Math.Pow(to[1]-from[1],2)))/target.GetProperty("speed").GetDouble());
                    Assert(route.GetProperty("eta").GetInt32()==travel&&route.GetProperty("bearing").GetInt32() is >=0 and <360,"approach timing");
                }
                if(level!=2)continue;
                var regular=intel.GetProperty("regular");
                mixes.Add(regular.GetRawText());
                foreach(var (key,value) in projected)
                    Assert(Math.Abs(regular.GetProperty(key).GetInt32()-value)<1,"Rei reads final custom group mix");
            }
            if(step==0)File.WriteAllText(StatePaths.Under(dir,$"variant-{plan.map_id}-{plan.kind}.json"),plan.body);
        }
        Assert(mixes.Count>=6&&lights.Count==4&&skies.Count>=3&&starts.Count>=2,"varied dispatches "+template.map_id);
    }
    static void CheckMapWings(string root,Config cfg,Scenario spec,Dictionary<string,Terrain> maps,Dictionary<string,string> lang,DateTimeOffset start){
        System.Text.Json.JsonElement View(object o)=>System.Text.Json.JsonSerializer.SerializeToElement(o,Json.Opt);
        var active=new[]{"basin","shiomi"}.SelectMany(id=>maps[id].attacks.Concat(maps[id].defenses).Append(id)).ToHashSet();
        Assert(active.Count==12&&active.Select(id=>maps[id].zone).Distinct().Count()==11&&!active.Overlaps(["marrow","city_lab","hive"]),"stock rotation");
        var ids=new HashSet<string>();
        void Fly(string folder,string node,string? target,int count,int size,bool mixed=false,Campaign? live=null){
            string path=root+"-"+folder;
            var now=start.AddSeconds(count*30);
            string host="lead";
            string Pilot(int seat)=>seat==1?host:"wing"+seat;
            int Peer(int seat)=>seat==1?1:10000+seat;
            Result result;
            int points=5000;
            int originalStock;
            using(var session=live==null?new Campaign(path,cfg,spec,maps,lang,now):null){
                var game=live??session!;
                var fleet=game.World.fleet!;
                originalStock=fleet.stock.GetValueOrDefault("f4");
                fleet.stock["j8"]=40;
                if(count!=2)fleet.order=new(node,"f4",12,ticket:fleet.next_ticket++);
                if(target!=null){
                    // Exercise both native and open bases through real multiplayer offers.
                    game.World.nodes[node].control=target is "basin" or "shiomi" or "incursion"?45:0;
                    host=Enumerable.Range(0,128).Select(i=>"lead"+i).FirstOrDefault(id=>game.OffersFor(id)[node].map_id==target)
                        ??throw new Exception($"No {target} offer at {node}");
                }
                var offer=game.OffersFor(host)[node];
                var board=game.Accept(host,offer.mission_id,now,Json.Random());
                var p=game.OffersFor(host)[node];
                Assert(ids.Add(p.mission_id)&&p.mission_id!=offer.mission_id,"fresh wing dispatch");
                File.WriteAllText(StatePaths.Under(path,$"wing-{count}.json"),Json.Encode(board));
                if(count==1)for(int i=1;i<=size;i++){
                    game.Squadron(Pilot(i),new(game.World.campaign,nickname:"Crew"+i),now);
                    game.Squadron(Pilot(i),new(game.World.campaign,squadron:6),now);
                }
                var proof=Json.Random(32);
                var team=View(game.Team(host,new("share",p.mission_id,proof:proof),now)).GetProperty("team");
                for(int i=2;i<=size;i++){
                    var guest=Pilot(i);
                    game.Team(guest,new("join",code:team.GetProperty("code").GetString(),proof:proof,peer:Peer(i)),now);
                    var shared=View(game.Accept(guest,p.mission_id,now)).GetProperty("plans").GetProperty(node);
                    Assert(shared.GetProperty("body").GetString()==p.body&&shared.GetProperty("file_hash").GetString()==p.file_hash,"guest dispatch");
                }
                for(int i=1;i<=size;i++){
                    bool useStock=!mixed||i<size;
                    game.Team(Pilot(i),new("supply",supply:useStock?new("j8"):null),now);
                }
                if(folder.StartsWith("tracking")){
                    var boardTeam=View(game.Board(host,now,null)).GetProperty("team");
                    Assert(boardTeam.GetProperty("tracked_peers").GetArrayLength()==size-1,"live pilot count");
                    Reject(()=>game.Team("duplicate",new("join",code:team.GetProperty("code").GetString(),proof:proof,peer:Peer(2)),now));
                }
                var claim=new Claim(p.mission_id,p.file_hash,Json.Random(),wing_peers:Enumerable.Range(2,size-1).Select(Peer).ToArray());
                if(mixed){
                    Reject(()=>game.Reserve(host,claim,now));
                    game.Team(Pilot(size),new("supply",supply:new("j8")),now);
                }
                var lease=game.Reserve(host,claim,now);
                Assert(lease.allocation!.order_percent==100,"launch rate "+folder);
                Assert(lease.launchPeers?.Length==size-1,"verified launch seats");
                var rows=Enumerable.Range(1,folder.StartsWith("tracking")?size-1:size)
                    .Select(i=>new PilotRow(Peer(i),size+1-i,i)).ToArray();
                result=new(p.mission_id,p.file_hash,claim.sortie_id,true,800,0,flight_kills:800,pilot_rows:rows);
                Console.WriteLine($"WING {node} {p.map_id} {maps[p.map_id].zone} {p.kind} pilots={size}");
            }
            void Verify(Campaign game){
                var w=game.World;
                var unit=View(game.Board(host,now,null)).GetProperty("squadrons").GetProperty("units")[6];
                Assert(unit.GetProperty("stats").GetProperty("engagements").GetInt32()==count,"one unit result");
                var members=unit.GetProperty("members").EnumerateArray().ToArray();
                Assert(members.Length==size,"all pilots visible");
                for(int i=1;i<=size;i++){
                    var member=members[i-1];
                    int measured=folder.StartsWith("tracking")&&i==size?0:count;
                    Assert(member.GetProperty("engagements").GetInt32()==count&&member.GetProperty("wins").GetInt32()==count&&
                        member.GetProperty("measured").GetInt32()==measured&&member.GetProperty("kills").GetInt32()==i*measured,
                        $"individual squadron credit {folder} seat {i}");
                }
                Assert(w.reports.Count==count&&w.reports.All(r=>r.win)&&w.reports.Last().node==node,"one win "+folder);
                var fleet=w.fleet!;
                Assert(count==2?fleet.previous is {reward:"f4",success:10000}:fleet.order?.success==points&&fleet.order.node==node,
                    "F4 progress "+folder+" got "+fleet.order?.success);
                Assert(fleet.stock.GetValueOrDefault("f4")==originalStock+(count==2?12:0),"one F4 payout");
                for(int i=1;i<=size;i++){
                    var view=View(game.Board(Pilot(i),now,null)).GetProperty("world");
                    Assert(view.GetProperty("player_node").GetString()==node&&view.GetProperty("wins").GetInt32()==count&&
                        view.GetProperty("pending_flights").GetInt32()==0,$"board {folder} seat {i}");
                    var supply=view.GetProperty("supply");
                    var order=count==2?supply.GetProperty("previous"):supply.GetProperty("orders").EnumerateArray()
                        .Single(o=>o.GetProperty("reward").GetString()=="f4");
                    Assert(order.GetProperty("success").GetInt32()==(count==2?10000:points)&&
                        order.GetProperty("node").GetString()==node,$"shared F4 progress {folder} seat {i}");
                }
            }
            // Keep the same Director for the live sequence. Other cases reload before settlement and retry.
            if(folder=="delayed")now=now.AddMinutes(16);
            using(var session=live==null?new Campaign(path,cfg,spec,maps,lang,now):null){
                var game=live??session!;
                Reject(()=>game.Submit(Pilot(2),result,now));
                var report=game.Submit(host,result,now);
                Assert(report.delta!.flight_pilots==size&&report.delta.operation==(node=="hakata"?count:1)&&
                    Math.Abs(report.delta.kills-800*report.delta.weight)<1&&report.delta.loadout!.war==100,"wing totals "+folder);
                game.Submit(host,result,now);
                Verify(game);
            }
            using(var session=live==null?new Campaign(path,cfg,spec,maps,lang,now):null){
                var game=live??session!;
                game.Submit(host,result,now);
                Reject(()=>game.Submit(Pilot(2),result,now));
                Verify(game);
                if(count==4){
                    now=now.AddMinutes(11);
                    game.Tick(now);
                    game.Submit(host,result,now);
                    Verify(game);
                }
            }
            Console.WriteLine($"PASS {folder} wins={count} F4={(count==2?10000:points)} pilots={size}");
        }
        foreach(var id in active.Order()){
            string node=id=="shiomi"||maps["shiomi"].attacks.Contains(id)?"hakata":"oita";
            Fly(id,node,id,1,2);
        }
        for(int n=1;n<=4;n++)Fly("repeat",n==4?"oita":"hakata",null,n,8);
        using(var live=new Campaign(root+"-live",cfg,spec,maps,lang,start)){
            for(int n=1;n<=4;n++)Fly("live",n==4?"oita":"hakata",null,n,8,live:live);
        }
        for(int size=4;size<=8;size++)Fly("tracking"+size,"oita",null,1,size);
        Fly("mixed","oita",null,1,8,true);
        Fly("delayed","oita",null,1,8);
        Console.WriteLine("PASS all 11 stock multiplayer zones, 12 bases, repeated Hakata to Oita");
    }
    static void CheckPersonalCampaign(string dir,Config cfg,Scenario spec,Dictionary<string,Terrain> maps,Dictionary<string,string> lang,DateTimeOffset now){
        using var game=new Campaign(dir,cfg with{player_supply=false},spec,maps,lang,now);
        var board=System.Text.Json.JsonSerializer.SerializeToElement(game.Board("solo",now,null),Json.Opt).GetProperty("world");
        Assert(!board.GetProperty("player_supply").GetBoolean()&&board.GetProperty("supply").ValueKind==System.Text.Json.JsonValueKind.Null,"personal campaign");
        Reject(()=>game.Team("solo",new("supply",supply:new("j8")),now));
        var offer=game.OffersFor("solo").Values.First();
        var claim=new Claim(offer.mission_id,offer.file_hash,Json.Random());
        Assert(game.Reserve("solo",claim,now).allocation==null,"personal launch without stock");
        var result=game.Submit("solo",new(offer.mission_id,offer.file_hash,claim.sortie_id,true,0,0),now);
        Assert(result.delta!.weight==1,"personal campaign full credit");
    }
    static void CheckWingCredit(string dir,Config cfg,Scenario spec,Dictionary<string,Terrain> maps,Dictionary<string,string> lang,DateTimeOffset now){
        foreach(var (joined,stock,observed) in new[]{(8,0,8),(8,7,8),(8,8,8),(7,7,8),(7,7,7)}){
            using var game=new Campaign($"{dir}-{joined}-{stock}-{observed}",cfg,spec,maps,lang,now);
            game.World.fleet!.stock["j8"]=20;
            var offer=game.OffersFor("1").Values.First(p=>p.beta>=800);
            var proof=Json.Random(32);
            var lead=System.Text.Json.JsonSerializer.SerializeToElement(game.Team("1",new("share",offer.mission_id,proof:proof),now),Json.Opt);
            string code=lead.GetProperty("team").GetProperty("code").GetString()!;
            for(int seat=2;seat<=joined;seat++)
                game.Team(seat.ToString(),new("join",code:code,proof:proof,peer:seat),now);
            if(joined==8)Reject(()=>game.Team("9",new("join",code:code,proof:proof,peer:9),now));
            for(int seat=1;seat<=stock;seat++)
                game.Team(seat.ToString(),new("supply",supply:new("j8")),now);
            var fleet=game.World.fleet!;
            fleet.order=new(offer.node,"f4",12,ticket:fleet.next_ticket++);
            var claim=new Claim(offer.mission_id,offer.file_hash,Json.Random(),wing_peers:Enumerable.Range(2,observed-1).ToArray());
            if(stock<observed){
                Reject(()=>game.Reserve("1",claim,now));
                continue;
            }
            var lease=game.Reserve("1",claim,now);
            Assert(lease.allocation!.percent==100&&lease.allocation.order_percent==lease.allocation.percent,"wing launch credit");
            game.Board("8",now,null);
            var rows=Enumerable.Range(1,8).Select(peer=>new PilotRow(peer,peer,100)).ToArray();
            var result=new Result(offer.mission_id,offer.file_hash,claim.sortie_id,true,800,0,flight_kills:800,pilot_rows:rows);
            var report=game.Submit("1",result,now);
            var applied=report.delta!;
            Assert(applied.flight_pilots==joined&&applied.kills==800&&Math.Abs(applied.weight-1)<1e-9,
                $"combined wing credit {joined}/{stock}/{observed}");
            Assert(game.Submit("1",result,now).delta==applied&&game.World.reports.Count==1,"wing replay");
            Assert(game.World.fleet!.order!.success==5000,"eight-person Nina progress and replay");
            Assert(applied.loadout==new LoadoutCredit(100,100),"full credit for both bars");
        }
        Console.WriteLine("PASS eight-seat war credit, missing lobby guests, matched Nina rates and replay");
    }
    static void CheckHangar(string dir,Config cfg,Scenario spec,Dictionary<string,Terrain> maps,Dictionary<string,string> lang,DateTimeOffset start){
        using var game=new Campaign(dir,cfg,spec,maps,lang,start);
        System.Text.Json.JsonElement Stock(object reply)=>System.Text.Json.JsonSerializer.SerializeToElement(reply,Json.Opt)
            .GetProperty("world").GetProperty("supply");
        var fleet=game.World.fleet!;
        fleet.stock["j8"]=1;
        fleet.guns["type87v3"]=2;
        var last=new TeamRequest("supply",supply:new("j8",["j8","j8","f4","missing"],["type87v3","type87v3"]));
        var relief=new TeamRequest("supply",supply:new(Fleet.Starter,guns:[Fleet.StarterGun],emergency:true));
        Reject(()=>game.Team("B",relief,start));
        var own=Stock(game.Team("A",last,start));
        Assert(!own.TryGetProperty("hold",out _),"no reservation");
        var target=own.GetProperty("ballot")[0].GetProperty("id").GetString()!;
        var vote=new TeamRequest("vote",campaign:game.World.campaign,research:target);
        Reject(()=>game.Team("A",vote with{campaign="stale"},start));
        var voted=Stock(game.Team("A",vote,start));
        Assert(voted.GetProperty("loadout").GetProperty("model").GetString()=="j8"&&voted.GetProperty("ballot")[0].GetProperty("mine").GetBoolean(),"ballot preserves fit");
        for(int i=0;i<5;i++)game.Team("A",vote,start);
        Assert(!Stock(game.Board("A",start,null)).GetProperty("tired").GetBoolean(),"repeat requests ignored");
        for(int i=0;i<4;i++){
            var voter="voter"+i;
            game.Board(voter,start,null);
            game.Team(voter,vote,start);
        }
        var observed=Stock(game.Board("B",start,null));
        Assert(observed.GetProperty("tired").GetBoolean()&&!observed.GetProperty("ballot")[0].GetProperty("mine").GetBoolean()&&
               observed.GetProperty("ballot")[0].GetProperty("count").GetInt32()==5,"shared voting burst and private selection");
        var now=start.AddSeconds(65);
        var proof=Json.Random(32);
        var rival=Stock(game.Team("B",last,now));
        Assert(rival.GetProperty("global_stock").GetProperty("available").GetProperty("j8").GetInt32()==1&&
            rival.GetProperty("guns").GetProperty("type87v3").GetInt32()==2,"two selections never debit stock");
        Claim Mission(string pilot){
            var plan=game.OffersFor(pilot).Values.First();
            return new(plan.mission_id,plan.file_hash,Json.Random());
        }
        var a=Mission("A");
        var b=Mission("B");
        game.Reserve("A",a,now);
        game.Reserve("B",b,now);
        Assert(game.World.fleet!.stock["j8"]==1,"independent launches share the last aircraft");
        foreach(var (pilot,claim) in new[]{("A",a),("B",b)}){
            var loss=new Result(claim.mission_id,claim.file_hash,claim.sortie_id,false,0,0,lost_peers:[1,99]);
            game.Submit(pilot,loss,now);
            game.Submit(pilot,loss,now);
        }
        Assert(game.World.fleet!.stock["j8"]==0&&game.World.fleet.guns["type87v3"]==0,"overlapping losses floor at zero");
        game.World.fleet.stock["j8"]=1;
        game.World.fleet.guns["type87v3"]=2;
        var c=Mission("C");
        var group=System.Text.Json.JsonSerializer.SerializeToElement(game.Team("C",new("share",c.mission_id,proof:proof),now),Json.Opt);
        game.Team("D",new("join",code:group.GetProperty("team").GetProperty("code").GetString(),proof:proof,peer:3),now);
        game.Team("C",last,now);
        var preview=Stock(game.Team("D",last,now));
        Assert(preview.GetProperty("wing_issue").GetString()=="aircraft","same wing needs two aircraft");
        Reject(()=>game.Reserve("C",c,now));
        game.World.fleet.stock["j8"]=2;
        Assert(Stock(game.Board("C",now,null)).GetProperty("wing_issue").GetString()=="guns","wing gun shortage");
        Reject(()=>game.Reserve("C",c,now));
        game.World.fleet.guns["type87v3"]=4;
        Assert(game.Reserve("C",c,now).allocation!.seats.Count==2,"exact fit ignores NPCs");
        var e=Mission("E");
        var otherProof=Json.Random(32);
        var other=System.Text.Json.JsonSerializer.SerializeToElement(game.Team("E",new("share",e.mission_id,proof:otherProof),now),Json.Opt);
        game.Team("F",new("join",code:other.GetProperty("team").GetProperty("code").GetString(),proof:otherProof,peer:3),now);
        game.Team("F",last,now);
        var second=game.Reserve("E",e with{loadout=last.supply},now);
        Assert(second.allocation!.seats.Count==2&&game.World.fleet.stock["j8"]==2&&game.World.fleet.guns["type87v3"]==4,
            "two concurrent two-pilot wings each fit the same two TSFs and four guns");
        game.Cancel("C",c.sortie_id,now);
        game.Cancel("E",e.sortie_id,now);
        // Exercise actual board, lease and settlement together, including a lost HTTP reply.
        var orderPlan=game.OffersFor("G").Values.First();
        var stock=game.World.fleet!;
        stock.order=new(orderPlan.node,"f4",12,ticket:stock.next_ticket++);
        game.Accept("G",orderPlan.mission_id,now);
        orderPlan=game.OffersFor("G")[orderPlan.node];
        var lobby=System.Text.Json.JsonSerializer.SerializeToElement(game.Team("G",new("share",orderPlan.mission_id,proof:proof),now),Json.Opt);
        game.Team("H",new("join",code:lobby.GetProperty("team").GetProperty("code").GetString(),proof:proof,peer:7),now);
        foreach(var id in new[]{"G","H"})game.Team(id,new("supply",supply:new("f4")),now);
        var coop=new Claim(orderPlan.mission_id,orderPlan.file_hash,Json.Random());
        var ticket=game.Reserve("G",coop,now).allocation!;
        Assert(ticket.order_percent==100&&ticket.objective>=0,"two human stock pilots");
        var win=new Result(coop.mission_id,coop.file_hash,coop.sortie_id,true,0,0,pilot_rows:[new(1,1,0),new(7,2,0)]);
        game.Submit("G",win,now);
        game.Submit("G",win,now);
        Reject(()=>game.Submit("H",win,now));
        foreach(var id in new[]{"G","H"}){
            var orders=Stock(game.Board(id,now,null)).GetProperty("orders").EnumerateArray();
            Assert(orders.Single(o=>o.GetProperty("ticket").GetInt64()==ticket.objective).GetProperty("success").GetInt32()==5000,
                "both boards show exactly one F4 step");
        }
        Console.WriteLine("PASS independent flight leaders, shared stock, launch and sortie cancellation");
        Console.WriteLine("PASS hangar competition, cancel, disconnect expiry, co-op transfer");
    }
    static void TestGraph(string dir,Config cfg,Scenario original,Dictionary<string,Terrain> maps,Dictionary<string,string> lang,DateTimeOffset start){
        if(original.detachments.Count==0)return;
        if(original.nodes.Values.Any(n=>n.facility!=null)){
            var sim=new World{nodes=Json.Clone(original.nodes),stock=Json.Clone(original.stock)};
            foreach(var (k,node) in sim.nodes){
                var units=Formations.At(original,k,node);
                Assert(units.ContainsKey("aircraft")== (node.aircraft>0)&&units.ContainsKey("mbt")== (node.mbt>0),"branch presence");
            }
            new Director(original).Reconcile(sim,new Front());
            var raid=sim.nodes.First(x=>x.Value.defending!=null);
            var parent=raid.Value.defending!;
            var orders=new Generator(original,maps,lang,System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)).Orders(sim);
            Assert(orders[raid.Key].kind=="Defense"&&orders[raid.Key].priority==2,"raid defense");
            Assert(Formations.At(original,raid.Key,raid.Value)["mbt"]==Formations.At(original,parent,sim.nodes[parent])["mbt"],"parent command");
            Console.WriteLine("PASS formations, raid inheritance and P1 defense");
        }
        var s=Json.Clone(original);
        var (id,rule)=s.detachments.First();
        s.detachments=new(){[id]=rule with{days=1,open_beta=8000,close_beta=500,icon="hive"}};
        s.nodes[rule.source].beta=80000;
        var director=new Director(s);
        var w=new World{nodes=Json.Clone(s.nodes),stock=Json.Clone(s.stock)};
        static int[] Totals(World w)=>[w.nodes.Values.Sum(n=>n.beta),w.nodes.Values.Sum(n=>n.mbt),
            w.nodes.Values.Sum(n=>n.mlrs),w.nodes.Values.Sum(n=>n.tsf),w.nodes.Values.Sum(n=>n.ammo)];
        var totals=Totals(w);
        int held=w.held;
        director.Reconcile(w,new Front());
        Assert(w.nodes[id].icon=="hive"&&w.held==held&&Totals(w).SequenceEqual(totals),"split conservation");
        w.nodes[id].beta=0;
        w.player_node=id;
        totals=Totals(w);
        director.Reconcile(w,new Front());
        Assert(Totals(w).SequenceEqual(totals)&&!w.nodes.ContainsKey(id)&&w.player_node==rule.source,"depleted merge");
        var day2=start.AddMinutes(10);
        using(var c=new Campaign(dir,cfg,s,maps,lang,start)){
            c.Tick(day2);
            Assert(c.World.front!.opened.Contains(id)&&c.Offers.ContainsKey(id),"field mission");
        }
        using(var c=new Campaign(dir,cfg,s,maps,lang,day2)){
            var p=c.Offers[id];
            var claim=new Claim(p.mission_id,p.file_hash,Json.Random());
            c.Reserve("pilot",claim,day2);
            var day3=day2.AddMinutes(11);
            c.Tick(day3);
            Assert(c.World.day==2&&c.World.nodes.ContainsKey(id),"pinned graph");
            c.Submit("pilot",new(p.mission_id,p.file_hash,claim.sortie_id,true,30,0,0,30),day3);
            Assert(c.World.front!.closed.Contains(id)&&!c.Offers.ContainsKey(id)&&!c.World.nodes.ContainsKey(id)&&
                c.World.nodes.Values.All(n=>!n.links.Contains(id))&&c.World.player_node==rule.source,"retire after return");
            Reject(()=>c.Reserve("pilot",claim,day3));
        }
        Console.WriteLine("PASS graph split, reload, pinned sortie and merge "+cfg.scenario);
    }
    static System.Text.Json.JsonElement PilotRoster(Campaign game,DateTimeOffset now)=>
        System.Text.Json.JsonSerializer.SerializeToElement(game.Board("pilot",now,null),Json.Opt).GetProperty("squadrons");

    static void CheckFreshSquadrons(Campaign game,DateTimeOffset now){
        var roster=PilotRoster(game,now);
        var units=roster.GetProperty("units");
        Assert(units.GetArrayLength()==8&&roster.GetProperty("squadron").GetInt32()==-1&&
            roster.GetProperty("squadronless").GetArrayLength()==1&&
            roster.GetProperty("squadronless")[0].GetProperty("engagements").GetInt32()==0&&
            units.EnumerateArray().All(u=>u.GetProperty("members").GetArrayLength()==0&&
                u.GetProperty("last_crew").GetArrayLength()==0&&u.GetProperty("stats").GetProperty("engagements").GetInt32()==0&&
                u.GetProperty("stats").GetProperty("kills").GetInt64()==0),"new campaign clears custom units, pilots, crews and scores");
        Assert(game.SquadronPatches(game.World.campaign,[8]).Count==0,"new war wipes patches");
        Reject(()=>game.Squadron("pilot",new(game.World.campaign,squadron:8),now));
    }

    static void TestRecovery(string dir,Config config,Scenario s,Dictionary<string,Terrain> maps,Dictionary<string,string> lang,DateTimeOffset start){
        var cfg=config with{restart_minutes=3};
        var rules=Json.Clone(s);
        rules.days=1;
        var end=start.AddMinutes(10);
        var restart=end.AddMinutes(3);
        Plan offered;
        string war,issuer;
        using(var c=new Campaign(dir,cfg,rules,maps,lang,start)){
            war=c.World.campaign;
            c.Squadron("pilot",new(war,"Blue Finch"),start);
            Assert(PilotRoster(c,start).GetProperty("max_png_kb").GetInt32()==64,"default squadron PNG limit");
            foreach(int? bytes in new int?[]{null,0,65537})
                Reject(()=>c.Squadron("pilot",new(war,create:"Bad Size",confirmed:true,patch:new byte[SquadronBoard.PatchBytes],png_bytes:bytes),start));
            foreach(int size in new[]{0,SquadronBoard.PatchBytes-1,SquadronBoard.PatchBytes+1})
                Reject(()=>c.Squadron("pilot",new(war,create:"Bad Patch",confirmed:true,patch:new byte[size],png_bytes:1024),start));
            c.Squadron("pilot",new(war,create:"Blue Patrol",confirmed:true,patch:new byte[SquadronBoard.PatchBytes],png_bytes:65536),start);
            Reject(()=>c.Squadron("second",new(war,squadron:8,patch:new byte[SquadronBoard.PatchBytes],png_bytes:65536),start));
            Reject(()=>c.SquadronPatches(war,[1,2,3,4,5,6,7]));
            c.Squadron("second",new(war,"Blue Two"),start);
            c.Squadron("second",new(war,squadron:8),start);
            var replacement=new byte[SquadronBoard.PatchBytes];
            replacement[0]=42;
            var update=new SquadronRequest(war,patch_for:8,patch:replacement,png_bytes:4096);
            Reject(()=>c.Squadron("second",update,start));
            Reject(()=>c.Squadron("pilot",update with{patch_for=1},start));
            Reject(()=>c.Squadron("pilot",update with{squadron=8},start));
            Reject(()=>c.Squadron("pilot",update with{png_bytes=65537},start));
            c.Squadron("pilot",update,start);
            Assert(c.SquadronPatches(war,[8])[8][0]==42,"founder can replace patch");
            var legacy=new SquadronBoard();
            legacy.Edit("founder",new(war,"Pilot"));
            legacy.Edit("founder",new(war,create:"Empty Patch",confirmed:true));
            legacy=Json.Clone(legacy);
            legacy.Edit("founder",new(war,squadron:-1));
            legacy.Edit("founder",new(war,"Renamed"));
            Assert(legacy.Edit("founder",update,limit:8)&&legacy.pilots["founder"].squadron==-1,"later upload at capacity after transfer and rename");
            legacy.creators.Clear();
            Reject(()=>legacy.Edit("founder",update));
            offered=c.Offers.Values.First();
            using var doc=System.Text.Json.JsonDocument.Parse(offered.body);
            var meta=doc.RootElement.GetProperty("_uf");
            issuer=meta.GetProperty("server_id").GetString()!;
            Assert(meta.GetProperty("war_id").GetString()==war&&meta.GetProperty("expires_at").GetInt64()==end.ToUnixTimeMilliseconds(),"operation identity");
            c.Team("pilot",new("share",offered.mission_id,proof:Json.Random(32)),start);
            c.Tick(end);
            Assert(c.World.outcome!=""&&c.World.restart_at==restart&&c.Offers.Count==0,"intermission");
            c.Checkpoint();
        }
        File.WriteAllText(StatePaths.Under(dir,"world.json"),"{");
        using(var c=new Campaign(dir,cfg,rules,maps,lang,restart.AddSeconds(-1))){
            Assert(c.World.campaign==war&&c.World.restart_at==restart,"backup restores countdown");
            Assert(c.SquadronPatches(war,[8])[8].Length==SquadronBoard.PatchBytes,"patch survives recovery");
            Assert(PilotRoster(c,restart.AddSeconds(-1)).GetProperty("units")[8].GetProperty("can_edit_patch").GetBoolean(),"creator survives recovery");
            Assert(PilotRoster(c,restart.AddSeconds(-1)).GetProperty("units")[8].GetProperty("members").GetArrayLength()==2,
                "same war retains custom squadron through recovery and intermission");
            c.Tick(restart);
            CheckFreshSquadrons(c,restart);
            Reject(()=>c.SquadronPatches(war,[8]));
            Assert(!File.ReadAllText(Path.Combine(dir,"last-war.json")).Contains("Blue Patrol"),"archive excludes player squadrons");
            c.Squadron("pilot",new(c.World.campaign,create:"Blue Patrol",confirmed:true),restart);
            Assert(PilotRoster(c,restart).GetProperty("squadron").GetInt32()==8,"new war releases names and restarts IDs");
            Assert(c.World.campaign!=war&&c.World.day==1&&c.World.outcome==""&&c.World.reports.Count==0&&
                c.Offers.Count>0&&File.Exists(Path.Combine(dir,"last-war.json")),"new war");
            Reject(()=>c.Squadron("pilot",new(war,"Blue Finch"),restart));
            Assert(!Json.Encode(c.Board("pilot",restart,null)).Contains("Blue Finch")&&
                !File.ReadAllText(Path.Combine(dir,"last-war.json")).Contains("Blue Finch"),"war clears roster");
            var fresh=c.Offers[offered.node];
            Assert(fresh.mission_id!=offered.mission_id&&fresh.body.Contains(issuer),"fresh mission, same director");
            Reject(()=>c.Reserve("pilot",new(offered.mission_id,offered.file_hash,Json.Random()),restart));
        }
        using var second=new Campaign(dir+"-other",cfg,rules,maps,lang,start);
        Assert(!second.Offers.Values.First().body.Contains(issuer),"independent director");
        Console.WriteLine("PASS recovery, war rotation, issuer isolation "+cfg.scenario);
    }
    static void TestMultiplayer(string dir,Config solo,Scenario s,Dictionary<string,Terrain> maps,Dictionary<string,string> lang,DateTimeOffset start){
        var cfg=solo with{mode="multiplayer"};
        Assert(solo.Folder(dir)!=cfg.Folder(dir),"mode saves");
        static Claim Pick(Plan p)=>new(p.mission_id,p.file_hash,Json.Random());
        static Result Win(Plan p,Claim claim)=>new(p.mission_id,p.file_hash,claim.sortie_id,true,10,0,0,10);
        Plan slow;
        Claim delayed;
        var tomorrow=start.AddMinutes(10);
        using(var c=new Campaign(dir,cfg,s,maps,lang,start)){
            var war=c.World.campaign;
            var initialRoster=System.Text.Json.JsonSerializer.SerializeToElement(c.Board("slow",start,null),Json.Opt).GetProperty("squadrons");
            var beforePractice=Json.Encode(c.World);
            var source=c.OffersFor("practice")[s.beach];
            var requestId=Json.Random();
            System.Text.Json.JsonElement Practice()=>System.Text.Json.JsonSerializer.SerializeToElement(
                c.Board("practice",start,null,practice:true,mission:source.mission_id,request:requestId),Json.Opt);
            var practice=Practice();
            var copy=Json.Parse<Plan>(practice.GetProperty("plans").GetProperty(s.beach).GetRawText());
            Assert(practice.GetProperty("practice").GetBoolean()&&practice.GetProperty("squadrons").GetRawText()=="null"&&
                practice.GetProperty("world").GetProperty("supply").GetRawText()=="null"&&
                copy.issue==null&&copy.cost==0&&copy.body.Contains("\"practice\":true")&&copy.mission_id!=source.mission_id&&
                Practice().GetProperty("plans").GetProperty(s.beach).GetProperty("mission_id").GetString()==copy.mission_id,
                "unprovisioned practice copy and retry");
            Reject(()=>c.RequireDispatch("practice",copy.mission_id));
            Reject(()=>c.Reserve("practice",Pick(copy),start));
            Assert(Json.Encode(c.World)==beforePractice&&Json.Encode(c.Board("slow",start,null)).Contains(initialRoster.GetRawText()),
                "practice leaves campaign and pilot roster unchanged");
            var issued=c.IssuePilot();
            Assert(c.PilotOwner(issued)!=null&&issued!=c.IssuePilot()&&c.PilotOwner(issued[..^1]+(issued[^1]=='1'?"2":"1"))==null,"pilot credential");
            var legacy="guest."+Json.Random(32);
            var owner="guest:"+Json.Digest("Bearer "+legacy);
            c.Board(owner,start,null);
            var replacement=c.IssuePilot(legacy);
            Assert(c.PilotOwner(replacement)==owner && c.IssuePilot(legacy)=="","one-time pilot migration");
            Assert(initialRoster.GetProperty("squadronless")[0].GetProperty("self").GetBoolean(),"personal roster flag");
            var anon=initialRoster.GetProperty("nickname").GetString();
            Assert(anon!.StartsWith("Anon-")&&initialRoster.GetProperty("squadron").GetInt32()==-1&&
                initialRoster.GetProperty("squadronless")[0].GetProperty("nickname").GetString()==anon,"anonymous pilot in default roster");
            var blank=System.Text.Json.JsonSerializer.SerializeToElement(c.Squadron("slow",new(war,"   "),start),Json.Opt);
            Assert(blank.GetProperty("nickname").GetString()==anon,"stable anonymous name");
            c.Squadron("slow",new(war,"Talon"),start);
            Reject(()=>c.Squadron("wing",new(war,"talon"),start));
            Reject(()=>c.Squadron("wing",new(war,"<script>"),start));
            c.Squadron("wing",new(war,"Falcon"),start);
            foreach(var pilot in new[]{"slow","wing"})c.Squadron(pilot,new(war,squadron:3),start);
            var a=c.OffersFor("one")[s.beach];
            var b=c.OffersFor("two")[s.beach];
            slow=c.OffersFor("slow")[s.beach];
            delayed=Pick(slow);
            Assert(a.mission_id!=b.mission_id&&a.seed!=b.seed,"personal offers");
            Reject(()=>c.Reserve("two",Pick(a),start));
            var queued=c.OffersFor("waiting")[s.beach];
            c.Accept("waiting",queued.mission_id,start);
            queued=c.OffersFor("waiting")[queued.node];
            var first=Pick(a);
            var second=Pick(b);
            c.Board("one",start,null);
            c.Squadron("one",new(war,squadron:1),start);
            c.Reserve("one",first,start);
            c.Reserve("two",second,start);
            var proof=Json.Random(32);
            var host=System.Text.Json.JsonSerializer.SerializeToElement(c.Team("slow",new("share",slow.mission_id,proof:proof),start),Json.Opt);
            var code=host.GetProperty("team").GetProperty("code").GetString();
            c.Team("wing",new("join",code:code,proof:proof,peer:42),start);
            Reject(()=>c.Reserve("wing",Pick(slow),start));
            c.Reserve("slow",delayed,start);
            Reject(()=>c.Team("late",new("join",code:code,proof:proof,peer:43),start));
            Reject(()=>c.Squadron("wing",new(war,squadron:4),start));
            foreach(int population in new[]{1,10,100}){
                var sample=new Participation();
                for(int j=0;j<population;j++)sample.Track(j.ToString(),j*2<population?a.node:"elsewhere",start);
                var trial=Json.Clone(c.World);
                var simulation=new Director(s,true);
                int initial=trial.nodes[a.node].beta;
                for(int j=0;j<(population+1)/2;j++){
                    var impact=sample.Score(new(j.ToString(),a,start.AddHours(1),"test"),start);
                    simulation.Settle(trial,a,Win(a,first),impact);
                }
                Assert(initial-trial.nodes[a.node].beta==(population==1?10:5),"population-independent casualties");
                Assert(sample.Score(new("0",a,start.AddHours(1),"test"),start.AddMinutes(4)).active==1,"stale presence");
            }
            var count=c.World.nodes[s.beach].beta;
            Reject(()=>c.Submit("two",Win(b,second) with{beta=1000},start));
            var r1=c.Submit("two",Win(b,second),start);
            Reject(()=>c.Submit("one",Win(a,first) with{file_hash=new string('0',64)},start));
            var r2=c.Submit("one",Win(a,first),start);
            Reject(()=>c.Submit("one",Win(a,first) with{file_hash=new string('0',64)},start));
            c.Submit("one",Win(a,first),start);
            var missingRows=System.Text.Json.JsonSerializer.SerializeToElement(c.Board("one",start,null),Json.Opt)
                .GetProperty("squadrons").GetProperty("units")[1];
            var submittingPilot=missingRows.GetProperty("members")[0];
            Assert(missingRows.GetProperty("stats").GetProperty("engagements").GetInt32()==1&&
                submittingPilot.GetProperty("engagements").GetInt32()==1&&
                submittingPilot.GetProperty("measured").GetInt32()==0&&
                submittingPilot.GetProperty("kills").GetInt32()==0,"accepted host credited once without borrowing NPC kills");
            Assert(c.World.reports.Count==2&&c.World.nodes[s.beach].beta==count-5,"normalized casualties and replay");
            Assert(r1.delta!.weight==.25&&r2.delta!.weight==.25&&r2.delta.operation==2,"equal contribution per pilot");
            Assert(!c.World.played.Contains(s.beach),"no daily lock");
            Reject(()=>c.Reserve("one",Pick(a),start));
            var ids=new HashSet<string>{a.mission_id,b.mission_id};
            for(int i=0;i<70;i++){
                var p=c.OffersFor("one")[s.beach];
                Assert(ids.Add(p.mission_id),"fresh offer");
                var claim=Pick(p);
                c.Reserve("one",claim,start);
                c.Submit("one",Win(p,claim),start);
            }
            Assert(c.OffersFor("waiting")[s.beach].file_hash==queued.file_hash,"accepted file survives other settlements");
            var waiting=Pick(queued);
            c.Reserve("waiting",waiting,start);
            c.Cancel("waiting",waiting.sortie_id,start);
            Reject(()=>c.Reserve("waiting",Pick(queued),start));
            var abort=Pick(c.OffersFor("one")[s.beach]);
            c.Reserve("one",abort,start);
            Assert(c.OffersFor("one").Count==0,"claim blocks duplicate sorties");
            c.Cancel("two",abort.sortie_id,start);
            Assert(c.OffersFor("one").Count==0,"other pilot cannot release");
            c.Cancel("one",abort.sortie_id,start);
            Assert(c.OffersFor("one")[s.beach].mission_id!=abort.mission_id,"abort replenishes");
            var board=System.Text.Json.JsonSerializer.SerializeToElement(c.Board("wing",tomorrow,null),Json.Opt);
            Assert(c.World.day==2&&board.GetProperty("offer_day").GetInt32()==1&&
                board.GetProperty("briefings").GetProperty(s.beach).GetProperty("mission_id").GetString()==slow.mission_id,"flight spans midnight");
            Assert(board.GetProperty("world").GetProperty("reports").GetArrayLength()==64,"bounded board");
        }
        using(var c=new Campaign(dir,cfg,s,maps,lang,tomorrow)){
            var scored=Win(slow,delayed) with {pilot_rows=[new(1,2,3),new(42,4,6),new(99,3,1)]};
            var r=c.Submit("slow",scored,tomorrow);
            c.Submit("slow",Win(slow,delayed),tomorrow);
            Assert(r.delta?.flight_pilots==2,"verified wing survives missed heartbeats");
            var otherSector=c.World.nodes.Keys.First(k=>k!=slow.node);
            c.World.player_node=otherSector;
            foreach(var id in new[]{"slow","wing","outsider"}){
                var view=System.Text.Json.JsonSerializer.SerializeToElement(c.Board(id,tomorrow,null),Json.Opt);
                Assert(view.GetProperty("world").GetProperty("player_node").GetString()==
                    (id=="outsider"?otherSector:slow.node),"wing sector independent of other settlements");
            }
            var board=System.Text.Json.JsonSerializer.SerializeToElement(c.Board("wing",tomorrow,null),Json.Opt);
            var roster=board.GetProperty("squadrons");
            var unit=roster.GetProperty("units")[3];
            Assert(roster.GetProperty("nickname").GetString()=="Falcon"&&
                unit.GetProperty("stats").GetProperty("wins").GetInt32()==1&&
                unit.GetProperty("members").EnumerateArray().All(m=>m.GetProperty("engagements").GetInt32()==1)&&
                unit.GetProperty("last_crew").GetArrayLength()==2,"shared operation credited once across restart");
            foreach(var member in unit.GetProperty("members").EnumerateArray()){
                int expected=member.GetProperty("nickname").GetString()=="Falcon"?6:3;
                Assert(member.GetProperty("kills").GetInt32()==expected&&member.GetProperty("last_kills").GetInt32()==expected&&
                    member.GetProperty("measured").GetInt32()==1,"pilot scores by peer across restart");
            }
            Assert(unit.GetProperty("stats").GetProperty("kills").GetInt32()==9&&r.beta==10,"unmatched kills excluded only from player board");
            c.Squadron("wing",new(c.World.campaign,squadron:-1),tomorrow);
            var returned=System.Text.Json.JsonSerializer.SerializeToElement(c.Squadron("wing",new(c.World.campaign,""),tomorrow),Json.Opt);
            Assert(returned.GetProperty("squadronless").EnumerateArray().Any(p=>p.GetProperty("nickname").GetString()!.StartsWith("Anon-")&&
                p.GetProperty("kills").GetInt32()==6),"squadronless anonymous pilot retains kills");
            var compact=Json.Encode(c.Board("wing",tomorrow,board.GetProperty("rev").GetString(),roster.GetProperty("revision").GetInt64()));
            var capped=new SquadronBoard();
            capped.Edit("founder",new(c.World.campaign,"Founder"));
            for(int i=8;i<50;i++)capped.Edit("founder",new(c.World.campaign,create:"Unit "+i,confirmed:true));
            Reject(()=>capped.Edit("founder",new(c.World.campaign,create:"Overflow",confirmed:true)));
            capped=Json.Clone(capped);
            capped.Edit("founder",new(c.World.campaign,squadron:8),limit:8);
            Assert(capped.units.Length==50&&capped.pilots["founder"].squadron==8,"join after lowering squadron limit");
            Reject(()=>capped.Edit("founder",new(c.World.campaign,create:"Blocked",confirmed:true),limit:8));
            capped.Edit("founder",new(c.World.campaign,create:"Overflow",confirmed:true),limit:51);
            Assert(capped.units.Length==51,"increased squadron limit");
            var activeWar=c.World.campaign;
            Reject(()=>c.Squadron("wing",new(activeWar,create:"Night Owls"),tomorrow));
            Reject(()=>c.Squadron("wing",new(activeWar,create:"<bad>",confirmed:true),tomorrow));
            Reject(()=>c.Squadron("wing",new(activeWar,squadron:8),tomorrow));
            c.Squadron("wing",new(activeWar,create:"Night Owls",confirmed:true),tomorrow);
            Reject(()=>c.Squadron("slow",new(activeWar,create:"night owls",confirmed:true),tomorrow));
            c.Squadron("slow",new(activeWar,create:"Sun Dogs",confirmed:true),tomorrow);
            var joined=System.Text.Json.JsonSerializer.SerializeToElement(c.Squadron("slow",new(activeWar,squadron:8),tomorrow),Json.Opt);
            var custom=joined.GetProperty("units");
            Assert(custom[8].GetProperty("members").GetArrayLength()==2&&custom[8].GetProperty("name").GetString()=="Night Owls"&&
                custom[9].GetProperty("id").GetInt32()==9&&custom[9].GetProperty("members").GetArrayLength()==0,"permanent player units and transfer");
            Assert(compact.Contains("squadrons")&&!compact.Contains("plans"),"roster-only update");
            Assert(r.delta!.launch_day==1&&r.day==2&&c.World.stock.ammo>=0&&c.World.nodes.Values.All(n=>n.mbt>=0&&n.beta>=0&&n.tsf>=0&&n.mlrs>=0),"late delta after restart");
        }
        var empty=Json.Clone(s);
        empty.stock.ammo=0;
        using var supply=new Campaign(dir+"-supply",cfg,empty,maps,lang,start);
        var relief=supply.OffersFor("one")[s.beach];
        Assert((relief.kind=="Escort"||relief.wall_delivery)&&relief.cost==0&&relief.npc==0,"emergency resupply");
        var ticket=Pick(relief);
        supply.Reserve("one",ticket,start);
        supply.Submit("one",Win(relief,ticket),start);
        Assert(supply.World.stock.ammo>0,"supply restored");
        Console.WriteLine("PASS overlapping operations, repeated delta, co-op, continuous clock, supply and restart "+cfg.scenario);
    }
    static void TestGrace(string dir,Config cfg,Scenario template,Dictionary<string,Terrain> maps,Dictionary<string,string> lang,DateTimeOffset start){
        var s=Json.Clone(template);
        s.days=1;
        cfg=cfg with{mode="multiplayer",final_minutes=20,restart_minutes=5};
        var end=start.AddMinutes(10);
        Plan p;
        var sortie=Json.Random();
        string war;
        using(var c=new Campaign(dir,cfg,s,maps,lang,start)){
            war=c.World.campaign;
            c.Squadron("pilot",new(war,"Test Ace"),start);
            c.Squadron("pilot",new(war,squadron:2),start);
            p=c.OffersFor("pilot")[s.beach];
            c.Reserve("pilot",new(p.mission_id,p.file_hash,sortie),start);
            // Reproduce a single contested objective just below the required threshold.
            foreach(var n in c.World.nodes.Values.Where(n=>n.objective))n.control=100;
            c.World.nodes[s.beach].control=60;
            c.Tick(end);
            Assert(c.World.phase=="final"&&c.World.reason=="insufficient_objectives"&&c.World.final_until==end.AddMinutes(20),"provisional defeat");
            Assert(c.OffersFor("other").Count==0,"no offers during grace");
            Reject(()=>c.Reserve("other",new(p.mission_id,p.file_hash,Json.Random()),end));
        }
        using(var c=new Campaign(dir,cfg,s,maps,lang,end)){
            Assert(c.World.phase=="final","resume grace");
            var result=new Result(p.mission_id,p.file_hash,sortie,true,10,0,0,10);
            var now=end.AddMinutes(3);
            c.Submit("pilot",result,now);
            c.Submit("pilot",result,now);
            Assert(c.World.phase=="reset"&&c.World.outcome=="win"&&c.World.reports.Count==1&&c.World.restart_at==now.AddMinutes(5),"final sortie reverses defeat once");
            Assert(PilotRoster(c,now).GetProperty("units")[2].GetProperty("stats").GetProperty("engagements").GetInt32()==1,"score before reset");
            c.Tick(now.AddMinutes(5));
            CheckFreshSquadrons(c,now.AddMinutes(5));
            Assert(c.World.campaign!=war&&File.Exists(Path.Combine(dir,"archive",war+".json")),"retained archive");
        }
        foreach(string policy in new[]{"discard","failed"}){
            using var c=new Campaign(dir+policy,cfg with{timeout_outcome=policy},s,maps,lang,start);
            var a=c.OffersFor("pilot")[s.beach];
            c.Reserve("pilot",new(a.mission_id,a.file_hash,sortie),start);
            c.Tick(end);
            c.Tick(end.AddMinutes(20));
            Assert(c.World.phase=="reset"&&c.World.reports.Count==(policy=="failed"?1:0),"final timeout "+policy);
            Reject(()=>c.Submit("pilot",new(a.mission_id,a.file_hash,sortie,true,10,0,0,10),end.AddMinutes(21)));
        }
        Console.WriteLine("PASS final grace, reversal, recovery, replay, expiry and archive");
    }
    static void CheckParallelOrders(){
        Assert(Enumerable.Range(0,13).Select(Fleet.Capacity).SequenceEqual(new[]{2,2,2,2,3,4,5,6,7,7,7,7,7}),
            "two supply slots, eight allied sectors open all seven");
        var fleet=new Fleet();
        fleet.Initialize(true);
        var offers=Enumerable.Range(0,12).ToDictionary(i=>"N"+i,_=>4);
        var lean=Json.Clone(fleet);
        lean.Schedule(offers,Fleet.Capacity(0),"research",[]);
        for(int round=0;round<6;round++){
            var gun=lean.orders.Single(o=>o.kind=="supply");
            var aircraft=lean.orders.Single(o=>o.kind=="resupply");
            Assert(!lean.Schedule(offers,2,"research",[]),"inventory tickets stable");
            foreach(var job in new[]{gun,aircraft}){
                var claim=new Allocation([],100,lean.Ticket(job.node));
                for(int i=0;i<10;i++)lean.Apply(claim,job.node,round%2==0,4);
            }
            Assert(lean.orders.Count==0,"inventory deliveries settled");
            lean.Schedule(offers,2,"research",[]);
        }
        lean.Schedule(new(){{"last",1}},2,null,[]);
        Assert(lean.orders.Single().kind=="supply","single mission prioritizes gun supply");
        lean.Schedule(offers,2,null,[]);
        Assert(lean.orders.Any(j=>j.kind=="resupply"),"aircraft supply resumes");
        var packed=Json.Clone(fleet);
        packed.orders=Enumerable.Range(0,7).Select(i=>new SupplyOrder("N"+i,"project"+i,6,2500,kind:"research",ticket:i)).ToList();
        packed.next_ticket=7;
        packed.Schedule(offers,7,"research",["N0"]);
        Assert(packed.Ticket("N0")==0&&packed.paused.Count==2&&packed.paused.All(o=>o.success==2500)&&
            packed.orders.Any(o=>o.kind=="supply")&&packed.orders.Any(o=>o.kind=="resupply"),"full board protects flight and pauses research");
        packed.Schedule(offers,2,null,[]);
        Assert(packed.orders.All(o=>o.kind is "supply" or "resupply")&&packed.paused.Count==7,"territory loss protects deliveries");
        packed.Schedule(offers,7,null,[]);
        Assert(packed.orders.Count(o=>o.kind=="research"&&o.success==2500)==5,"research progress resumes");
        Console.WriteLine("PASS continuous inventory deliveries through wins, failures and territory loss");
        fleet.Schedule(offers,Fleet.Capacity(12));
        Assert(fleet.orders.Count==7&&fleet.orders.Select(j=>j.node).Distinct().Count()==7&&
            fleet.orders.Select(j=>j.reward).Distinct().Count()==7,"one order per location and reward");
        Assert(fleet.orders.Any(j=>j.kind=="research")&&fleet.orders.Any(j=>j.kind=="supply"),
            "shared research and supply limit");
        Assert(!fleet.Schedule(offers,7),"unchanged board polls are stable");
        foreach(int held in new[]{4,6,10}){
            var front=Json.Clone(fleet);
            front.Schedule(offers,Fleet.Capacity(held));
            var job=front.orders[0];
            var sortie=new Allocation([],30,front.Ticket(job.node));
            front.Apply(sortie,job.node,true,4);
            front.Apply(sortie,job.node,false,4);
            Assert(front.orders[0].success==5000&&front.orders[0].failure==5000,
                "territory changes slots only, never flight credit");
        }
        var lead=fleet.orders[0];
        var wing=fleet.orders[1];
        var a=new Allocation([],100,fleet.Ticket(lead.node));
        var b=new Allocation([],100,fleet.Ticket(wing.node));
        fleet.Apply(a,lead.node,true,4);
        fleet.Apply(b,wing.node,false,4);
        var partial=fleet.orders[1];
        Assert(fleet.orders[0].success>0&&fleet.orders[0].failure==0&&partial.failure>0&&partial.success==0,
            "independent progress on concurrent sorties");
        fleet=Json.Clone(fleet);
        fleet.Initialize(true);
        Assert(fleet.orders.Count==7&&fleet.orders[1]==partial,"parallel orders survive restart");
        fleet.Schedule(offers,1);
        Assert(fleet.orders.Count==1&&fleet.paused.Count==6,"territory loss suspends excess work");
        fleet.Schedule(offers,0);
        Assert(fleet.orders.Count==0&&fleet.paused.Count==7,"below threshold all jobs pause");
        fleet=Json.Clone(fleet);
        fleet.Schedule(offers,7);
        Assert(fleet.orders.Count==7&&fleet.orders[1].failure==partial.failure,"recapture resumes progress");
        fleet.Apply(b,wing.node,false,4);
        Assert(fleet.orders[1].failure==partial.failure,"old reservation cannot settle resumed work");
        var survivor=fleet.orders[1];
        var active=new Allocation([],100,fleet.Ticket(survivor.node));
        var finish=new Allocation([],100,fleet.Ticket(lead.node));
        for(int i=0;i<20;i++)fleet.Apply(finish,lead.node,true,4);
        Assert(fleet.orders.Count==6&&fleet.guns[lead.reward]==20,"only one completed reward");
        fleet.Schedule(offers,7);
        fleet.Apply(active,survivor.node,true,4);
        Assert(fleet.orders.Single(j=>j.node==survivor.node).success>0,"other flights keep their tickets");
        fleet.Schedule(new(){{"only",1}},7);
        Assert(fleet.orders.Count==1&&fleet.orders[0].grade=="C","small boards honor grade and location limits");
        var old=Json.Parse<Fleet>("{\"sequence\":8,\"order\":{\"node\":\"N0\",\"reward\":\"old\",\"success\":1200,\"quantity\":12}}");
        old.Schedule(offers,2);
        Assert(old.Ticket("N0")==8&&old.orders[0].success==1200,"single-order save and outstanding ticket migrate");
        Console.WriteLine("PASS Nina shared limit, independent orders, suspension, save migration and stale results");
    }
    static void CheckSupply(){
        CheckParallelOrders();
        Dictionary<string,double> carry=[];
        int Step(int amount,bool daily,double weight=1)=>Director.ControlStep(carry,"front",amount,weight,daily);
        Assert(Step(-10,true)==-15&&Step(-10,false)==-10,"BETA gains apply only to daily advances");
        Assert(Step(10,false)==3&&Step(10,true)==4&&carry["front"]==0,"human advances retain 35% across turns");
        Assert(Enumerable.Range(0,20).Sum(_=>Step(1,false))==7,"small victories accumulate");
        Assert(Step(20,false,.5)==3&&Step(20,false,.5)==4,"flight credit scales before control rounding");
        var personal=new Fleet{order=new("home","test",6,kind:"research")};
        var personalFlight=personal.Allocate([]);
        personal.Apply(personalFlight,"home",true,1);
        Assert(personalFlight.percent==100&&personal.order!.success==5000,"full research credit");
        var depleted=new Fleet{stock=new(){{Fleet.Starter,0}},guns=new(){{Fleet.StarterGun,0}}};
        var emergencyFit=new Requisition(Fleet.Starter,["f14"],["type87v3"],true);
        var reliefFlight=depleted.Allocate(new(){{1,emergencyFit},{2,emergencyFit}});
        Assert(reliefFlight.percent==100&&depleted.stock[Fleet.Starter]==0,
            "loaners receive flight credit without consuming TSFs");
        Reject(()=>depleted.Allocate(new(){{1,emergencyFit with{guns=[]}}}));
        Reject(()=>depleted.Allocate(new(){{1,emergencyFit with{guns=[Fleet.StarterGun,Fleet.StarterGun]}}}));
        Assert(depleted.guns[Fleet.StarterGun]==0,"loan guns do not reserve normal copies");
        depleted.Losses(reliefFlight,[1,2]);
        Assert(depleted.stock[Fleet.Starter]==0&&depleted.guns[Fleet.StarterGun]==0,"loan losses leave both inventories intact");
        Console.WriteLine("PASS emergency aircraft, weapon losses and BETA control");
        var fleet=new Fleet{stock=new(){{"j8",1}}};
        var one=fleet.Allocate(new(){{1,new("j8",["j8","j8"])}});
        Assert(one.percent==100&&one.order_percent==100&&one.seats.Count==1,"NPC wings do not dilute mixed order credit");
        var rates=new Fleet{stock=new(){{"j8",8}}};
        for(int humans=1;humans<=8;humans++)
            for(int stock=0;stock<=humans;stock++){
                var fit=rates.Allocate(Enumerable.Range(1,stock).ToDictionary(peer=>peer,peer=>new Requisition("j8")));
                Assert(fit.order_percent==100,"Nina human wing rates");
            }
        foreach(var kind in new[]{"research","supply","aircraft","resupply","upgrade"}){
            var nina=new Fleet{order=new("test","item",6,kind:kind)};
            var locked=Json.Clone(one);
            nina.Apply(locked,"test",true,1);
            nina.Apply(locked,"test",false,1);
            Assert(nina.order!.success==nina.order.step*100&&nina.order.failure==nina.order.step*100,
                "Nina credit for "+kind+" on both result bars");
        }
        Console.WriteLine("PASS Nina full credit, shared war rate, NPC exclusion and save round-trip");
        Reject(()=>fleet.Allocate(new(){{1,new("j8")},{2,new("j8")}}));
        fleet.stock["f4"]=1;
        var npcWing=fleet.Allocate(new(){{1,new("j8",["f14","f4","f4"])}});
        Assert(npcWing.seats.Count==1&&npcWing.percent==100&&npcWing.order_percent==100,"one free copy allows NPCs without changing player credit");
        var priority=fleet.Allocate(new(){{1,new("j8",["f4"])},{2,new("f4")}});
        Assert(priority.seats.Count==2&&priority.percent==100,"last copy goes to human pilot");
        fleet.stock.Remove("f4");
        Assert(npcWing.seats.Count==1&&npcWing.seats[1]=="j8","unstocked NPCs cannot block a stocked pilot");
        Reject(()=>fleet.Allocate(new(){{1,new("f14",["j8"])}}));
        fleet.Losses(one,[2,3]);
        Assert(fleet.stock["j8"]==1,"NPC loss");
        Assert(fleet.Losses(one,[1,1])==1,"one inventory loss per peer");
        Assert(fleet.stock["j8"]==0,"one human loss");
        fleet.Initialize(true);
        fleet.Schedule(new(){{"A",1}});
        var full=new Allocation([],100,0);
        fleet.Apply(full,"B",true,1);
        fleet.Apply(one,"A",true,1);
        Assert(fleet.order!.success==5000,"full research step");
        for(int i=0;i<4;i++)fleet.Apply(full,"A",false,1);
        Assert(!fleet.stock.ContainsKey("f14")&&fleet.previous!.failure==10000,"failed delivery");
        var japan=new Fleet();
        japan.Initialize(true);
        Assert(japan.stock["f4"]==60&&japan.stock["f4usa"]==20&&japan.guns["type87v3"]==60,"Japan opening inventory");
        japan.Schedule(new(){{"A",1}});
        Assert(japan.order!.kind=="research","research first");
        for(int i=0;i<5;i++)japan.Apply(full,"B",true,1);
        Assert(japan.guns.Values.Sum()==140&&japan.order!.success==0,"ordinary victories do not issue guns");
        var failed=Json.Clone(japan);
        for(int i=0;i<4;i++)failed.Apply(full,"A",false,1);
        Assert(failed.guns.Count==3&&failed.guns.Values.Sum()==140,"failed research grants nothing");
        japan.Apply(full,"A",true,1);
        Assert(japan.guns.Count==3&&japan.order!.success==5000,"research still locked before completion");
        japan.Apply(full,"A",true,1);
        Assert(japan.guns["amws21"]==6&&japan.guns.Values.Sum()==146,"shared research issues only its first batch");
        var delivery=Json.Clone(japan);
        delivery.Schedule(new(){{"B",1}});
        for(int i=0;i<4;i++)delivery.Apply(full with{objective=1},"B",true,1);
        delivery.Schedule(new(){{"C",1}});
        Assert(delivery.order!.kind=="supply"&&delivery.order.reward=="amws21","resupply chooses unlocked low stock");
        var shipment=full with{objective=2};
        for(int i=0;i<4;i++)delivery.Apply(shipment,"C",false,1);
        Assert(delivery.guns["amws21"]==6,"failed convoy adds no guns");
        delivery.guns["amws21"]=0;
        while(delivery.sequence<=9){
            delivery.Schedule(new(){{"C",1}});
            if(delivery.order!.kind=="supply")break;
            for(int i=0;i<4;i++)delivery.Apply(full with{objective=delivery.sequence},"C",false,1);
        }
        Assert(delivery.order?.kind=="supply"&&delivery.order.reward=="amws21","zero inventory retains unlock");
        var retry=full with{objective=delivery.sequence};
        delivery.Apply(shipment,"C",true,1);
        Assert(delivery.order!.success==0,"expired flight cannot credit replacement order");
        for(int i=0;i<5;i++)delivery.Apply(retry,"C",true,1);
        Assert(delivery.guns["amws21"]==12,"one doubled resupply batch only");
        foreach(var (grade,batch) in new[]{(1,12),(2,20),(3,30),(4,40)}){
            var op=Json.Clone(japan);
            op.order=new("N","amws21",6,kind:"supply");
            for(int i=0;i<4;i++)op.Apply(full with{objective=op.sequence},"N",true,grade);
            Assert(op.guns["amws21"]==6+batch,"difficulty-scaled convoy");
        }
        foreach(var (tier,required) in new[]{("C",2),("B",4),("A",7),("S",10)})
        foreach(var kind in new[]{"research","supply"}){
            var op=new Fleet{order=new("N","test",6,kind:kind,grade:tier)};
            if(kind=="supply")op.guns["test"]=0;
            for(int i=1;i<required;i++){
                op.Apply(full,"N",true,4);
                op.Apply(full,"N",false,4);
            }
            Assert(op.order!.success==op.order.failure&&op.guns.GetValueOrDefault("test")==0,"no early issue");
            var defeat=Json.Clone(op);
            defeat.Apply(full,"N",false,4);
            defeat.Apply(full,"N",true,4);
            Assert(defeat.previous!.failure==10000&&defeat.guns.GetValueOrDefault("test")==0&&
                defeat.guns.ContainsKey("test")==(kind=="supply"),"failure first preserves unlock status");
            op.Apply(full,"N",true,4);
            op.Apply(full,"N",false,4);
            Assert(op.previous!.success==10000&&op.guns["test"]==(kind=="supply"?40:20),"success first issues exactly one batch");
        }
        var resumed=Json.Clone(japan);
        resumed.order=new("N","amws21",6,success:5000,kind:"supply",gun_points:30000);
        resumed.Initialize(true);
        resumed.Initialize(true);
        Assert(resumed.order!.quantity==12,"saved gun supply preview doubles once");
        resumed.Apply(full with{objective=resumed.sequence},"N",true,3);
        Assert(resumed.guns["amws21"]==6+22,"mixed C/A rounds 10.5 to 11 before doubling");
        var mixed=Json.Clone(japan);
        mixed.order=new("N","amws21",6,kind:"supply");
        var credit=full with{objective=mixed.sequence};
        mixed.Apply(credit,"N",true,1);
        mixed.Apply(credit with{percent=65},"N",true,1);
        mixed=Json.Clone(mixed);
        mixed.Apply(credit,"N",true,4);
        Assert(mixed.guns["amws21"]==18,"legacy rate ignored, two C steps yield twelve once");
        var load=japan.Allocate(new(){{1,new("f4",["f4"],["amws21","amws21"])}});
        japan.Losses(load,[2,1,1]);
        Assert(japan.guns["amws21"]==4&&japan.stock["f4"]==59,"mounted guns lost once");
        var saved=Json.Clone(japan);
        saved.Initialize(true);
        Assert(saved.stock["f4"]==59&&saved.guns["amws21"]==4,"inventory restart");
        saved.guns["amws21"]=1;
        Reject(()=>saved.Allocate(new(){{1,new("f4",guns:["amws21"])},{2,new("j8",guns:["amws21"])}}));
        Reject(()=>saved.Allocate(new(){{1,new("f4",guns:["rail99"])}}));
        saved.order=new("A","rail99",12,kind:"research",grade:"S");
        for(int i=0;i<4;i++)saved.Apply(full with{objective=1},"A",true,3);
        Assert(!saved.guns.ContainsKey("rail99"),"hard cannot deliver S");
        for(int i=0;i<10;i++)saved.Apply(full with{objective=1},"A",true,4);
        Assert(saved.guns["rail99"]==20,"S delivery without rank");
        var legacy=new Fleet{stock=new(){{"f4",2},{"f14",4}},upgrades=["xb_gun_amws21"]};
        legacy.Initialize(true);
        Assert(legacy.stock["f4"]==58&&legacy.stock["f14"]==4&&legacy.guns["amws21"]==12,"preview migration");
        foreach(var (id,grade,wins,batch) in new[]{
            ("f5","C",2,12),("f14","B",4,8),("t97","A",7,4),
            ("f22a","S",10,2),("xfj01","S",20,1),("su57_022","S",20,1)})
        foreach(var kind in new[]{"aircraft","resupply"}){
            var op=new Fleet{inventory_version=1,order=new("N",id,4,kind:kind,grade:grade)};
            if(kind=="resupply")op.stock[id]=0;
            op.Initialize(true);
            Assert(op.order!.quantity==batch,"rebalance pending preview");
            for(int i=1;i<wins;i++){
                op.Apply(full,"N",true,4);
                op.Apply(full,"N",false,4);
            }
            Assert(op.order!.success==op.order.failure&&op.stock.GetValueOrDefault(id)==0,"TSF pending");
            var lost=Json.Clone(op);
            lost.Apply(full,"N",false,4);
            lost.Apply(full,"N",true,4);
            Assert(lost.previous!.failure==10000&&lost.stock.GetValueOrDefault(id)==0&&
                lost.stock.ContainsKey(id)==(kind=="resupply"),"failed TSF operation preserves prior research");
            op.Apply(full,"N",true,4);
            op.Apply(full,"N",true,4);
            Assert(op.previous!.success==10000&&op.stock[id]==batch,"one grade-specific TSF batch");
        }
        var partial=new Fleet{inventory_version=1,order=new("N","yf23",4,1500,2000,"aircraft","S")};
        partial.Initialize(true);
        partial.Apply(full with{percent=30},"N",true,4);
        Assert(partial.order!.success==2000&&partial.order.failure==2000&&partial.order.quantity==1,"mixed flight and save progress");
        var poll=new Fleet();
        poll.Initialize(true);
        var mapsForVote=new Dictionary<string,int>{{"B",2},{"C",1}};
        poll.Schedule(mapsForVote,2);
        Assert(poll.orders.Any(o=>o.reward=="f14"),"B-grade TSF in opening research pair");
        poll.Vote("one","f5");
        poll.Vote("one","f15");
        poll.Vote("two","f15");
        poll.Vote("three","f5");
        poll=Json.Clone(poll);
        Assert(poll.votes.Count==3&&!poll.Schedule(mapsForVote,2),"votes survive reload without interrupting jobs");
        try{poll.Vote("one","f22a");throw new Exception("locked vote");}catch(InvalidOperationException){}
        mapsForVote.Add("B2",2);
        poll.Schedule(mapsForVote,3);
        Assert(poll.orders.Last().reward=="f15"&&poll.votes.Count==1&&poll.Vote("three",""),"plurality, consume and withdraw");
        poll.Vote("one","su27");
        mapsForVote.Add("C2",1);
        poll.Schedule(mapsForVote,4);
        Assert(poll.orders.Last().reward=="f4jusa"&&poll.votes.Count==1,"C fallback retains pending B vote");
        var special=new Fleet();
        special.Initialize(true);
        try{special.Vote("pilot","cocoon_su37ub");throw new Exception("missing model");}catch(InvalidOperationException){}
        special.stock["su37ub"]=2;
        special.Vote("pilot","cocoon_su37ub");
        special.Schedule(new(){{"home",2}});
        for(int n=0;n<4;n++)special.Apply(full,"home",true,2);
        Assert(special.upgrades.SequenceEqual(["cocoon_su37ub"])&&special.stock["su37ub"]==2,"specific trait awarded without delivery");
        var tree=new Fleet();
        tree.Initialize(true);
        for(int n=0;n<180;n++){
            tree.Schedule(new(){{"S",4}});
            var job=tree.order!;
            Assert(job.reward!="f22a"||tree.stock.ContainsKey("f16w"),"prerequisite");
            for(int i=0;i<20&&tree.order!=null;i++)tree.Apply(full with{objective=n},"S",true,4);
            Assert(tree.sequence==n+1,"order completed within twenty full wins");
        }
        Assert(tree.guns.Count==18&&tree.stock.Count==48,"all available models and guns reachable without rank");
        foreach(string reward in new[]{"tsf_armor","gun_damage","tsf_turn","gun_accuracy","tsf_endurance","gun_cadence","tsf_speed"})
            Assert(tree.upgrades.Count(x=>x==reward)==1,"fleet retrofit once per campaign: "+reward);
        Console.WriteLine("PASS live fleet, node gun deliveries, rank-free research and migration");
    }
    public static void Run(string root,Dictionary<string,Terrain> maps,Dictionary<string,string> lang){
        CheckSupply();
        foreach(decimal pressure in new[]{0m,0.01m,0.5m,1m,60m})
            Assert(Enumerable.Range(0,10000).Count(i=>Generator.ReaverWave(pressure,i/100m))==pressure*100,"four-Reaver probability");
        var hp=Setup.Health(new(){["spitter"]=555});
        Assert(hp.Count==7 && hp["spitter"]==555 && hp["tunneler"]==3600 && Setup.Health(null)["spitter"]==250,"special HP defaults and override");
        foreach(var invalid in new[]{"unknown","tunneler","reaver"}){
            try{Setup.Health(new(){[invalid]=invalid=="unknown"?300:1});throw new Exception("Invalid HP accepted");}
            catch(InvalidDataException){}
        }
        foreach(string path in Directory.GetFiles(Path.Combine(root,"scenarios"),"*.json")){
            var s=Json.Load<Scenario>(path);
            // General fixtures launch without hangar holds. Shared inventory is exercised separately.
            var cfg=new Config(Path.GetFileNameWithoutExtension(path),10,player_supply:false);
            if(cfg.scenario=="Japan1998Front"){
                Assert(s.nodes.Values.Sum(x=>x.Personnel)==100000&&s.nodes.Values.Sum(x=>x.beta)==1000000,"opening forces");
                var idle=new World{nodes=Json.Clone(s.nodes),stock=Json.Clone(s.stock)};
                var ai=new Director(s,false,cfg);
                var unit=idle.nodes[s.@base];
                var backup=Json.Clone(unit);
                var picture=new Theater(s,idle);
                unit.mbt=0;unit.tsf=8;
                Assert(ai.Readiness(idle,picture,s.@base)=="groupReady","TSF maneuver without tanks");
                var target=Json.Clone(unit);
                var before=unit.Personnel+target.Personnel;
                var column=ai.Column(s.@base,s.beach,unit);
                column.Transfer(unit,target);
                Assert(unit.Personnel+target.Personnel==before&&column.infantry>0&&column.logistics>0&&column.mlrs>0&&column.tsf>0,"combined force transfer");
                unit.mbt=100;unit.logistics=0;
                Assert(ai.Readiness(idle,picture,s.@base)=="needTransport","armor alone cannot push");
                idle.nodes[s.@base]=backup;
                while(idle.day<s.days&&idle.outcome=="")ai.Advance(idle);
                Assert(idle.day==s.days&&idle.held<s.hold,"unattended front needs player intervention");
                Console.WriteLine($"PASS opening forces. Unattended day {idle.day} held {idle.held}");
            }
            if(cfg.scenario=="Japan1998"){
                var preset=Setup.Online(new Settings(cfg),s);
                var scenario=preset.rules!;
                var simulation=new Director(scenario,true,preset.director);
                var w=new World{nodes=Json.Clone(scenario.nodes),stock=Json.Clone(scenario.stock)};
                var g=new Generator(scenario,maps,lang,new byte[32]);
                int empty=0;
                for(int d=1;d<=90&&w.outcome=="";d++){
                    if(!g.Orders(w,"test").Any())empty++;
                    simulation.Advance(w);
                }
                Assert(w.day==90&&w.outcome=="loss"&&empty==0&&preset.director.minutes_per_day==120,"online campaign duration and offers");
                Console.WriteLine($"PASS Online91 day {w.day} objectives {w.held} empty boards {empty}");
            }
            string dir=StatePaths.Under(StatePaths.Root(Environment.GetEnvironmentVariable("UF_STATE")??Path.GetTempPath()),"checks-"+Json.Random());
            var start=DateTimeOffset.UtcNow;
            StrategicChecks.Run(dir+"-strategic",cfg with{strategic=true,restart_minutes=0},s,maps,lang,start);
            if(cfg.scenario=="Japan1998")TestGrace(dir+"-final",cfg,s,maps,lang,start);
            var previous=lang.Where(k=>!k.Key.StartsWith("wall",StringComparison.Ordinal)).ToDictionary();
            var legacyRadio=lang.Where(k=>k.Key=="hunt"||!k.Key.StartsWith("hunt",StringComparison.Ordinal)).ToDictionary();
            Assert(legacyRadio.Count==lang.Count-9,"previous release radio keys");
            using(var old=new Campaign(dir+"-radio",cfg with{mode="multiplayer"},s,maps,legacyRadio,start))old.Checkpoint();
            using(var migrated=new Campaign(dir+"-radio",cfg with{mode="multiplayer"},s,maps,lang,start)){
                Assert(migrated.World.day==1,"preserve 0.100.1 save");
                migrated.Checkpoint();
            }
            using(var before=new Campaign(dir+"-upgrade",cfg with{mode="multiplayer"},s,maps,previous,start))before.Checkpoint();
            using(var after=new Campaign(dir+"-upgrade",cfg with{mode="multiplayer"},s,maps,lang,start)){
                Assert(after.World.day==1,"preserve previous radio catalog save");
                after.Checkpoint();
            }
            using(var restored=new Campaign(dir+"-upgrade",cfg with{mode="multiplayer"},s,maps,lang,start))Assert(restored.World.day==1,"persist catalog upgrade");
            var logistics=cfg with{player_supply=true,mode="multiplayer"};
            var defaults=new Config(cfg.scenario,60);
            Assert(defaults.player_supply&&Json.Parse<Config>("{}").player_supply,"shared inventory defaults on");
            Assert(!Json.Parse<Config>("{\"player_supply\":false}").player_supply,"explicit personal inventory retained");
            var tunedMetal=defaults with{metal_capacity=1,metal_earn_percent=33};
            tunedMetal.ValidateMissions();
            var reduced=new Fleet();
            for(int i=0;i<4;i++)reduced.EarnMetal(tunedMetal);
            Assert(reduced.metal_cloud==1&&reduced.metal_progress==0,"custom rate and capacity");
            var ammoTest=new Fleet{metal_progress=0.6m}; // Fraction from a legacy save.
            for(int i=0;i<9;i++)ammoTest.EarnMetal(defaults);
            Assert(ammoTest.metal_cloud==0&&ammoTest.metal_progress==90.6m,"nine victories cannot fund a salvo");
            ammoTest=Json.Parse<Fleet>(System.Text.Json.JsonSerializer.Serialize(ammoTest,Json.Opt));
            ammoTest.EarnMetal(defaults);
            Assert(ammoTest.metal_cloud==1&&ammoTest.metal_progress==0.6m,"tenth delivery preserves fraction across save");
            for(int i=0;i<998*10;i++)ammoTest.EarnMetal(defaults);
            Assert(ammoTest.metal_cloud==999&&ammoTest.metal_progress==0,"fill Metal Cloud inventory");
            for(int i=0;i<10;i++)ammoTest.EarnMetal(defaults);
            Assert(ammoTest.metal_cloud==999&&ammoTest.metal_progress==0,"no banking at capacity");
            ammoTest.metal_cloud--;
            ammoTest.EarnMetal(defaults);
            Assert(ammoTest.metal_cloud==998&&ammoTest.metal_progress==10,"earn again after spending");
            var legacyStock=Json.Parse<Fleet>("{\"metal_cloud\":1000,\"metal_progress\":75}");
            legacyStock.EarnMetal(defaults);
            Assert(legacyStock.metal_cloud==1000&&legacyStock.metal_progress==75,"preserve legacy surplus without growth");
            if(cfg.scenario=="Japan1998Front"){
                var paid=logistics with{artillery_support=true,metal_capacity=1,metal_earn_percent=25};
                string receipt=Json.Random();
                using(var shop=new Campaign(dir+"-metal",paid,s,maps,lang,start)){
                    var offer=shop.OffersFor("lead").Values.First(x=>Generator.MetalEligible(x,Json.Parse<System.Text.Json.JsonElement>(x.body).GetProperty("changes")));
                    Reject(()=>shop.Accept("lead",offer.mission_id,start,receipt,true));
                    var fleet=shop.World.fleet!;
                    for(int i=0;i<4;i++)fleet.EarnMetal(paid);
                    var unpaid=shop.OffersFor("second").Values.First(x=>Generator.MetalEligible(x,Json.Parse<System.Text.Json.JsonElement>(x.body).GetProperty("changes")));
                    shop.Accept("lead",offer.mission_id,start,receipt,true);
                    var shot=shop.OffersFor("lead")[offer.node];
                    Assert(shot.body.Contains("uf_metal_notice")&&Json.Digest(shot.body)==shot.file_hash,"Metal Cloud included before hash");
                    shop.Accept("lead",offer.mission_id,start,receipt,true);
                    Reject(()=>shop.Accept("second",unpaid.mission_id,start,Json.Random(),true));
                    shop.Accept("second",unpaid.mission_id,start,Json.Random());
                    Assert(!shop.OffersFor("second")[unpaid.node].body.Contains("uf_metal_notice"),"no free Metal Cloud");
                    Assert(shop.World.fleet!.metal_cloud==0,"one debit across retries");
                }
                using var resumed=new Campaign(dir+"-metal",paid,s,maps,lang,start);
                Assert(resumed.World.fleet!.metal_cloud==0,"persistent Metal Cloud spend");
                for(int i=0;i<4;i++)resumed.World.fleet.EarnMetal(paid);
                Reject(()=>resumed.Accept("lead",resumed.OffersFor("lead").Values.First().mission_id,start,receipt,true));
                Console.WriteLine("PASS Metal Cloud inventory, dispatch, retry, contention and restart");
            }
            var dispatchDir=dir+"-dispatch";
            var seeds=new HashSet<int>();
            var identities=new HashSet<string>();
            for(int run=0;run<2;run++){
                using var dispatch=new Campaign(dispatchDir,cfg,s,maps,lang,start);
                var template=dispatch.Offers.Values.First();
                foreach(var owner in new[]{"leader-a","leader-b"}){
                    var request=Json.Random();
                    dispatch.Accept(owner,template.mission_id,start,request);
                    var plan=dispatch.OffersFor(owner)[template.node];
                    Assert(seeds.Add(plan.seed)&&identities.Add(plan.mission_id),"distinct same-sector solo requests across restart");
                    Assert(Json.Digest(plan.body)==plan.file_hash&&plan.title.EndsWith(plan.mission_id[..12]),"dispatch signature");
                    dispatch.Accept(owner,template.mission_id,start,request);
                    Assert(dispatch.OffersFor(owner)[template.node]==plan,"idempotent dispatch");
                    Reject(()=>dispatch.RequireDispatch(owner,template.mission_id));
                    dispatch.RequireDispatch(owner,plan.mission_id);
                }
            }
            var envelope=Json.Load<Envelope>(StatePaths.Under(dispatchDir,"world.json"));
            var journal=Json.Parse<Snapshot>(envelope.body).terrainHistory;
            Assert(journal.Count==2&&journal.Values.All(list=>list.Length==2&&list.All(e=>e.origins.Length==3)),
                "persist separate terrain histories without adding retries");
            Console.WriteLine("PASS isolated solo dispatches, terrain history, retries and restart");
            CheckHangar(dir+"-hangar",logistics,s,maps,lang,start);
            CheckPersonalCampaign(dir+"-personal",logistics,s,maps,lang,start);
            CheckWingCredit(dir+"-wing",logistics,s,maps,lang,start);
            if(cfg.scenario=="Japan1998Front")CheckMapWings(dir+"-maps",logistics,s,maps,lang,start);
            using(var sim=new Campaign(dir+"-fleet",logistics,s,maps,lang,start)){
                var control=sim.World.nodes.Values.Select(n=>n.control).ToArray();
                foreach(var n in sim.World.nodes.Values)n.control=0;
                var emergencyOrders=System.Text.Json.JsonSerializer.SerializeToElement(sim.Board("lead",start,null),Json.Opt)
                    .GetProperty("world").GetProperty("supply");
                Assert(emergencyOrders.GetProperty("capacity").GetInt32()==2&&emergencyOrders.GetProperty("orders").EnumerateArray()
                    .Select(o=>o.GetProperty("kind").GetString()).ToHashSet().SetEquals(["supply","resupply"]),
                    "gun and aircraft orders survive loss of allied control");
                int idx=0;
                foreach(var n in sim.World.nodes.Values)n.control=control[idx++];
                sim.Board("lead",start,null);
                var fleet=sim.World.fleet!;
                var target=sim.OffersFor("lead")[fleet.order!.node];
                var choice=new TeamRequest("supply",supply:new("j8",["j8","j8"],["type87v3","type87v3"]));
                sim.Team("lead",choice,start);
                var ticket=new Claim(target.mission_id,target.file_hash,Json.Random());
                var held=sim.Reserve("lead",ticket,start);
                sim.Board("lead",start,null);
                Assert(held.allocation!.seats.ContainsKey(1),"Polling cannot rewrite the launched flight");
                Assert(held.allocation!.percent==100&&sim.World.fleet!.stock["j8"]==20,"launch leaves stock unchanged");
                var issued=sim.World.fleet!.guns["type87v3"];
                Assert(held.allocation.weapons![1].Length==2,"launch records mounted guns");
                sim.Submit("lead",new(target.mission_id,target.file_hash,ticket.sortie_id,true,0,0,lost_peers:[2,3]),start);
                Assert(sim.World.inventory_losses==0 && sim.World.reaver_pressure==0,"only inventory losses increase Reaver odds");
                Assert(sim.World.fleet!.order!.success==5000&&sim.World.fleet.stock["j8"]==20,"supply settlement");
                Assert(sim.World.fleet.guns["type87v3"]==issued,"NPC guns returned");
                sim.Team("lead",new("supply"),start);
                var other=sim.OffersFor("lead")[target.node];
                var id=Json.Random();
                sim.Team("lead",choice,start);
                sim.Reserve("lead",new(other.mission_id,other.file_hash,id),start);
                var loss=new Result(other.mission_id,other.file_hash,id,false,0,0);
                var report=sim.Submit("lead",loss,start);
                sim.Submit("lead",loss,start);
                Assert(report.delta!.loadout!.war==100&&sim.World.fleet!.order!.failure==5000,"full credit and replay");
            }
            using(var restored=new Campaign(dir+"-fleet",logistics,s,maps,lang,start))
                Assert(restored.World.fleet!.order!.success==5000,"fleet restart");
            TestMultiplayer(dir+"-multiplayer",cfg,s,maps,lang,start);
            TestRecovery(dir+"-rotation",cfg,s,maps,lang,start);
            if(cfg.scenario=="Japan1998Front"){
                var a=Json.Clone(s);
                var b=Json.Load<Scenario>(Path.Combine(root,"scenarios","kyoto98.json"));
                a.days=b.days=1;
                var rotating=cfg with{mode="multiplayer",restart_minutes=3};
                var path2=dir+"-alternate";
                using(var firstWar=new Campaign(path2,rotating,a,maps,lang,start,alternate:b)){
                    firstWar.Squadron("pilot",new(firstWar.World.campaign,"Test Ace"),start);
                    firstWar.Squadron("pilot",new(firstWar.World.campaign,create:"Blue Patrol",confirmed:true,patch:new byte[SquadronBoard.PatchBytes],png_bytes:65536),start);
                    firstWar.Tick(start.AddMinutes(10));
                    Assert(firstWar.Title==a.title&&firstWar.World.outcome!="","rotation waits for countdown");
                    firstWar.Tick(start.AddMinutes(13));
                    CheckFreshSquadrons(firstWar,start.AddMinutes(13));
                    firstWar.Squadron("pilot",new(firstWar.World.campaign,create:"Blue Patrol",confirmed:true,patch:new byte[SquadronBoard.PatchBytes],png_bytes:65536),start.AddMinutes(13));
                    Assert(firstWar.Title==b.title&&firstWar.World.day==1&&firstWar.OffersFor("lead").Values.All(p=>b.nodes.ContainsKey(p.node)),"Kyoto rotation");
                }
                using var secondWar=new Campaign(path2,rotating,a,maps,lang,start.AddMinutes(14),alternate:b);
                Assert(secondWar.Title==b.title&&secondWar.OffersFor("lead").Count>0,"resume Kyoto operations");
                Assert(PilotRoster(secondWar,start.AddMinutes(14)).GetProperty("squadron").GetInt32()==8,"same Kyoto war retains squadron");
                secondWar.Tick(start.AddMinutes(23));
                secondWar.Tick(start.AddMinutes(26));
                CheckFreshSquadrons(secondWar,start.AddMinutes(26));
                Assert(secondWar.Title==a.title&&secondWar.World.day==1,"return to northern front");
                Console.WriteLine("PASS multiplayer scenario rotation and restart");
            }
            TestGraph(dir+"-graph",cfg,s,maps,lang,start);
            using(var c=new Campaign(dir,cfg,s,maps,lang,start)){
                var offers=c.Offers.Values.ToArray();
                Assert(offers.Length>=2,"opening");
                var picture=new Theater(s,c.World);
                foreach(var plan in offers){
                    var intel=System.Text.Json.JsonSerializer.SerializeToElement(picture.Intel(plan),Json.Opt);
                    var sampleSupport=new{
                        grade="S",changes=new{director=new{sets=new{}},place=new{add=new{
                            escort=new{kind="flight",count=2},wing=new{kind="flight",count=3},
                            armor=new{kind="ally",type="mbt",count=3,reserve=true},
                            battery=new{kind="ally",type="mlrs",count=1}
                        }}}
                    };
                    var changed=plan with{body=Json.Encode(sampleSupport),npc=99,mbt=99,guns=99};
                    for(int level=0;level<3;level++){
                        var allied=System.Text.Json.JsonSerializer.SerializeToElement(Theater.Project(changed,level,7000,s.mix),Json.Opt);
                        Assert(allied.GetProperty("npc").GetInt32()==5 && allied.GetProperty("mbt").GetInt32()==3 &&
                            allied.GetProperty("reserve_tanks").GetInt32()==3 && allied.GetProperty("guns").GetInt32()==1,
                            "Rei reads allied deployments at every recon level");
                        var report=System.Text.Json.JsonSerializer.SerializeToElement(Theater.Project(plan,level,7000,s.mix),Json.Opt);
                        if(report.TryGetProperty("tunnel_start",out _))continue;
                        var types=report.GetProperty("types").EnumerateObject().ToArray();
                        var signals=report.GetProperty("signatures").GetArrayLength();
                        Assert(level==2||types.Length==0,"hide exact specialists");
                        Assert(level==1||signals==0,"partial signatures only");
                        if(level==1)Assert(report.GetProperty("enemy").GetInt32()==7000,"use survey estimate");
                        var regular=report.GetProperty("regular").EnumerateObject().ToArray();
                        Assert(level==2||regular.Length==0,"hide regular estimates");
                        if(level==2){
                            using var doc=System.Text.Json.JsonDocument.Parse(plan.body);
                            var changes=doc.RootElement.GetProperty("changes");
                            var units=changes.GetProperty("place").GetProperty("add").EnumerateObject().Select(u=>u.Value).ToArray();
                            var sets=changes.GetProperty("director").GetProperty("sets").EnumerateObject().Select(x=>x.Value).ToArray();
                            int slots=sets.Sum(x=>x.GetProperty("size").GetInt32()*x.GetProperty("waves").GetInt32());
                            int herds=units.Where(x=>x.GetProperty("kind").GetString()=="herd").Sum(x=>x.GetProperty("count").GetInt32());
                            Assert(regular.Length==4&&regular.Sum(x=>x.Value.GetInt32())==slots+herds,"regular BETA projection");
                            int specialists=units.Where(u=>u.GetProperty("kind").GetString() is "laser" or "heavy" or "big" or "fort")
                                .Sum(u=>u.TryGetProperty("count",out var amount)?amount.GetInt32():1);
                            int escorts=sets.Sum(x=>x.TryGetProperty("lasers",out var n)?n.GetInt32()*x.GetProperty("waves").GetInt32():0)
                                +units.Sum(x=>x.TryGetProperty("lasers",out var n)?n.GetInt32():0);
                            Assert(types.Sum(t=>t.Value.GetInt32())==specialists+escorts+(maps[plan.map_id].@base=="hive_landing_horde"?2:0),"specialists including escorts");
                        }
                    }
                    var visibility=s.intelligence==null?2:picture[plan.node].confidence;
                    int? expected=visibility switch{0=>null,1=>picture[plan.node].estimate,_=>plan.beta};
                    Assert(intel.GetProperty("enemy").GetRawText()==Json.Encode(expected),"sector intelligence");
                    Assert((intel.GetProperty("waves").ValueKind==System.Text.Json.JsonValueKind.Number)==(visibility==2&&plan.map_id!="marrow"),"wave disclosure");
                    Assert(!intel.TryGetProperty("body",out _)&&!intel.TryGetProperty("seed",out _),"dispatch redaction");
                }
                foreach(var p in offers)File.WriteAllText(StatePaths.Under(dir,p.title+".json"),p.body);
                var gen=new Generator(s,maps,lang,new byte[32]);
                var custom=cfg with{reaver_start_percent=11,reaver_cap_percent=12,reaver_watch_percent=1,
                    reaver_high_percent=5,reaver_critical_percent=10,reaver_radius=650,reaver_pincer_percent=100,
                    airstrikes=false,artillery_support=false,a_tunneler=0,a_artillery=0,a_fort_laser=0,
                    s_tunneler=100,s_artillery=0,s_fort_laser=0};
                foreach(var invalid in new[]{custom with{reaver_watch_percent=5},custom with{reaver_cap_percent=10},
                    custom with{reaver_cull_percent=100.01m},custom with{reaver_radius=0},
                    custom with{metal_capacity=0},custom with{metal_capacity=10000},custom with{metal_earn_percent=0},custom with{metal_earn_percent=101},
                    custom with{s_tunneler=0},custom with{a_types=5}}){
                    try{invalid.ValidateMissions();throw new Exception("Invalid mission setting accepted");}
                    catch(InvalidDataException){}
                }
                using(var configured=new Campaign(dir+"-missions",custom,s,maps,lang,start)){
                    Assert(configured.World.reaver_pressure==11,"starting Reaver chance");
                    var board=System.Text.Json.JsonSerializer.SerializeToElement(configured.Board("1",start,null),Json.Opt);
                    Assert(board.GetProperty("world").GetProperty("reaver_alerts").EnumerateArray().Select(v=>v.GetDecimal()).SequenceEqual(new decimal[]{1,5,10}),"Rei host thresholds");
                }
                using(var restored=new Campaign(dir+"-missions",custom with{reaver_start_percent=0,reaver_cap_percent=8},s,maps,lang,start))
                    Assert(restored.World.reaver_pressure==8,"resumed Reaver pressure respects new cap without resetting");
                Assert(Generator.Specials("A",new Random(1),custom with{a_types=1,a_brute=0,a_alpha=0}).Single()=="spitter","configured type count");
                Assert(Generator.Specials("A",new Random(1),custom).ToHashSet().SetEquals(["aberrant_alpha","aberrant_brute","spitter"])
                    && Generator.Specials("S",new Random(1),custom).Contains("tunneler"),"host special weights");
                var remnant=Json.Clone(c.World);
                foreach(var sector in remnant.nodes.Values)sector.beta=999;
                Assert(gen.Orders(remnant).Count==0,"small remnants");
                Assert(gen.Orders(remnant,"pilot").Count==1,"multiplayer remnant sweep");
                var fresh=Json.Clone(c.World);
                fresh.reaver_pressure=0;
                string freshNode=fresh.nodes.Keys.First();
                var surface=new Generator(s,maps,lang,new byte[32],settings:cfg with{surface_operations=true});
                var inland=surface.Catalog["basin"];
                Assert(!gen.Catalog.ContainsKey("hive")&&!gen.Catalog.ContainsKey("city_lab")&&
                    !inland.attacks.Contains("marrow"),"surface maps opt in, no underground maps");
                foreach(var (zone,kind) in new[]{("city_lab","Attack"),("city_lab","Defense"),("city_lab","Escort"),("hive","Attack")}){
                    var world=Json.Clone(fresh);
                    world.day=kind=="Attack"?1+Array.IndexOf(inland.attacks,zone):2+Array.IndexOf(inland.defenses,zone);
                    var template=surface.Build(world,freshNode,Ranked(world.nodes[freshNode],3),inland,kind,1,s.costs[1]);
                    Assert(template.map_id==zone,"surface rotation "+zone+" "+kind);
                    CheckVariants(surface,world,template,s,dir);
                }
                Console.WriteLine("PASS optional City Lab and surface Hive dispatches");
                var attackMap=maps.Values.First(x=>x.attacks.Length>0);
                for(int tier=0;tier<3;tier++)
                    for(int day=1;day<=48;day++){
                        fresh.day=day;
                        var offer=gen.Build(fresh,freshNode,fresh.nodes[freshNode],attackMap,"Attack",tier,s.costs[tier]);
                        Assert(!offer.cull && !offer.body.Contains("\"reaver\""),"zero pressure excludes Reavers at every priority");
                    }
                static Node Ranked(Node original,int level){
                    var copy=Json.Clone(original);
                    copy.control=80;
                    copy.beta=Math.Max(1,copy.mbt)*new[]{40,65,100,170}[level-1];
                    Assert(copy.level==level,"rank fixture");
                    return copy;
                }
                for(int level=1;level<=4;level++){
                    var unit=Ranked(fresh.nodes[freshNode],level);
                    var ranks=new HashSet<string>();
                    var grade="CBAS"[level-1].ToString();
                    var trialWorld=Json.Clone(fresh);
                    trialWorld.reaver_pressure=60;
                    bool stress=false;
                    for(int day=1;day<=120;day++){
                        trialWorld.day=day;
                        var plan=gen.Build(trialWorld,freshNode,unit,attackMap,"Attack",0,s.costs[0]);
                        var doc=Json.Parse<System.Text.Json.JsonElement>(plan.body);
                        Assert(Generator.Rank(doc)==grade,"signed rank");
                        Assert(plan.map_id!="marrow","no tunnel attacks during investigation");
                        CheckLaserStart(doc,maps[plan.map_id]);
                        var add=doc.GetProperty("changes").GetProperty("place").GetProperty("add");
                        var big=add.EnumerateObject().Select(x=>x.Value).Where(x=>x.GetProperty("kind").GetString()=="big")
                            .Select(x=>x.GetProperty("beta").GetString()!).ToArray();
                        var selected=big.Where(x=>x!="reaver").ToHashSet();
                        Assert(big.Length<=12&&big.Count(x=>x=="reaver") is 0 or 4&&selected.Count==new[]{0,2,3,4}[level-1],"special slots");
                        if(selected.Contains("tunneler")){
                            var change=doc.GetProperty("changes");
                            var target=add.EnumerateObject().Single(x=>x.Value.TryGetProperty("beta",out var type)&&type.ToString()=="tunneler");
                            Assert(!change.GetProperty("events").GetRawText().Contains("op_"+target.Name+"\""),"no Tunneler target");
                            var waveSets=change.GetProperty("director").GetProperty("sets");
                            int pushSize=waveSets.GetProperty("sector2").GetProperty("size").GetInt32();
                            foreach(string key in new[]{"flank","vanguard"}){
                                var wave=waveSets.GetProperty(key);
                                int limit=wave.GetProperty("max_total").GetInt32();
                                int count=wave.GetProperty("size").GetInt32()+(wave.TryGetProperty("lasers",out var lasers)?lasers.GetInt32():0);
                                Assert(limit>40&&limit+count+pushSize+40+100<=change.GetProperty("active_cap").GetInt32(),"room for sector wave and Tunneler batches");
                            }
                        }
                        if(level==2)Assert(selected.SetEquals(["aberrant_alpha","aberrant_brute"]),"B rank pairing");
                        ranks.UnionWith(selected);
                        if(day<=4){
                            var urgent=gen.Build(trialWorld,freshNode,unit,attackMap,"Attack",2,s.costs[0]);
                            Assert(Json.Parse<System.Text.Json.JsonElement>(urgent.body).GetProperty("changes").GetRawText()==doc.GetProperty("changes").GetRawText(),"priority independent mission");
                        }
                        if(selected.Contains("artillery")){
                            var guns=big.Count(x=>x=="artillery");
                            Assert(guns is 2 or 3&&Enumerable.Range(0,guns).All(i=>(add.TryGetProperty("gun_screen"+i,out var screen)?screen.GetProperty("count"):add.GetProperty("gun_guard"+i).GetProperty("lasers")).GetInt32()==2),"screened artillery");
                        }
                        if(selected.Contains("fort_laser")){
                            Assert(big.Count(x=>x=="fort_laser")==1&&add.GetProperty("fort_screen").GetProperty("count").GetInt32()==8&&
                                add.GetProperty("fort_guard").GetProperty("kind").GetString()=="herd"&&
                                add.GetProperty("fort_heavy0").GetProperty("kind").GetString()=="heavy"&&
                                add.GetProperty("fort_heavy1").GetProperty("kind").GetString()=="heavy","fort screen");
                            if(!stress&&selected.Contains("artillery")&&big.Contains("reaver")){
                                File.WriteAllText(StatePaths.Under(dir,"rank-"+grade+".json"),gen.Dispatch(plan,trialWorld.campaign,"test",day,0).body);
                                stress=true;
                            }
                        }
                    }
                    Assert(ranks.Count==new[]{0,2,6,6}[level-1],"rank coverage "+grade);
                }
                Console.WriteLine("PASS rank, priority, independent Reavers, artillery and Fort-Laser guards");
                var templates=new HashSet<string>();
                foreach(var m in maps.Values.Where(x=>x.attacks.Length>0)){
                    var pressureWorld=Json.Clone(c.World);
                    pressureWorld.reaver_pressure=60;
                    string node=pressureWorld.nodes.Keys.First();
                    for(int day=1;day<=48 && templates.Count<2;day++){
                        pressureWorld.day=day;
                        var trial=gen.Build(pressureWorld,node,pressureWorld.nodes[node],m,"Attack",1,s.costs[1]);
                        if(!trial.cull)continue;
                        using var parsed=System.Text.Json.JsonDocument.Parse(trial.body);
                        var changes=parsed.RootElement.GetProperty("changes");
                        Assert(parsed.RootElement.GetProperty("grade").GetString()=="B","compatible cull grade");
                        var added=changes.GetProperty("place").GetProperty("add").EnumerateObject().Select(x=>x.Value).ToArray();
                        var specials=added.Where(x=>x.GetProperty("kind").GetString()=="big").ToArray();
                        Assert(specials.Length<=12&&specials.Count(x=>x.GetProperty("beta").GetString()=="reaver")==4,"independent Reavers");
                        var marks=changes.GetProperty("events").EnumerateArray()
                            .Where(x=>x.GetProperty("id").GetString()!.StartsWith("track"))
                            .Select(x=>x.GetProperty("when").GetProperty("t").GetInt32()).ToArray();
                        foreach(int confidence in new[]{0,1,2}){
                            var brief=System.Text.Json.JsonSerializer.SerializeToElement(Theater.Project(trial,confidence,500,s.mix),Json.Opt);
                            Assert(brief.GetProperty("cull").GetBoolean()&&
                                brief.GetProperty("types").TryGetProperty("reaver",out _)==(confidence==2),"Rei culling orders respect reconnaissance");
                        }
                        foreach(int route in new[]{0,100}){
                            var tuned=custom with{reaver_pincer_percent=route,reaver_cap_percent=60};
                            var generated=new Generator(s,maps,lang,new byte[32],settings:tuned)
                                .Build(pressureWorld,node,pressureWorld.nodes[node],m,"Attack",1,s.costs[1]);
                            var intel=System.Text.Json.JsonSerializer.SerializeToElement(Theater.Project(generated,0,0,s.mix),Json.Opt);
                            Assert(generated.cull&&generated.title.Contains(route==100?"Reaver Pincer":"Reaver Sweep")&&
                                intel.GetProperty("cull_radius").GetInt32()==650&&generated.body.Contains("650 m"),"configured cull route and radius");
                            var normal=new Generator(s,maps,lang,new byte[32],settings:tuned with{reaver_cull_percent=0})
                                .Build(pressureWorld,node,pressureWorld.nodes[node],m,"Attack",1,s.costs[1]);
                            Assert(!normal.cull&&normal.guns==0&&!normal.body.Contains("air_support")&&normal.body.Contains("\"reaver\""),"optional culls and allied support");
                        }
                        bool pincer=trial.title.Contains("Reaver Pincer");
                        Assert(marks.Length==4 && marks.Distinct().Count()==(pincer?2:1),"cull contact timing");
                        var mixed=new Lease("lead",trial,start,Json.Random(),["lead","wing"],
                            new(){{"lead",1},{"wing",2}},new(new(){{2,"j8"}},50,0));
                        var personalOnly=new Result(trial.mission_id,trial.file_hash,mixed.sortie,true,0,0,
                            pilot_rows:[new(1,1,0)],lost_peers:[1,1,8],intercepted:true);
                        var testWorld=Json.Clone(pressureWorld);
                        testWorld.fleet=new Fleet();
                        testWorld.reaver_pressure=0;
                        var rates=cfg with{reaver_loss_percent=1.25m};
                        var rejected=Campaign.ApplyReaverParticipation(testWorld,mixed,personalOnly,rates);
                        Assert(!rejected.intercepted && testWorld.reaver_pressure==2.5m,"personal loss counts twice and cannot cull");
                        var both=personalOnly with{pilot_rows=[new(1,1,0),new(2,2,0)],lost_peers=[]};
                        Assert(Campaign.ApplyReaverParticipation(testWorld,mixed,both,rates).intercepted,"stock wing can cull");
                        foreach(int size in Enumerable.Range(1,8)){
                            var peers=Enumerable.Range(1,size).ToDictionary(i=>i.ToString(),i=>i);
                            var wing=new Lease("1",trial,start,Json.Random(),peers.Keys.ToArray(),peers,
                                new(peers.Values.ToDictionary(i=>i,_=>"j8"),100,0));
                            var rows=peers.Values.Select(i=>new PilotRow(i,i,0)).ToArray();
                            foreach(var (won,pyrrhic,expected) in new[]{(false,false,60m),(true,true,59.8m),(true,false,59.5m)}){
                                var settlement=Json.Clone(pressureWorld);
                                var result=new Result(trial.mission_id,trial.file_hash,wing.sortie,won,0,0,
                                    pyrrhic:pyrrhic,intercepted:true,pilot_rows:rows);
                                var eligible=Campaign.ApplyReaverParticipation(settlement,wing,result,cfg);
                                var adjudicator=size==1?new Director(s):new Director(s,true,cfg);
                                var credit=adjudicator.Settle(settlement,trial,eligible,size==1?null:new Impact(1,size,size,size));
                                Assert(credit.cull_complete && settlement.reaver_pressure==expected,
                                    $"single cull credit for {size} pilots, victory={won}, pyrrhic={pyrrhic}");
                            }
                        }
                        templates.Add(pincer?"pincer":"sweep");
                    }
                }
                Assert(templates.Count==2,"both Reaver culls");
                Console.WriteLine("PASS one Reaver reduction per cull for 1–8 pilots, victory, Pyrrhic victory and defeat");
                foreach(var m in maps.Values.Where(x=>x.attacks.Length>0)){
                    var id=c.World.nodes.Keys.First();
                    if(c.World.nodes[id].level==0)continue;
                    for(int i=0;i<m.attacks.Length+2*(m.defenses.Length+1);i++){
                        var w=Json.Clone(c.World);
                        w.day=(i<m.attacks.Length?i:i-m.attacks.Length)+1;
                        var kind=i<m.attacks.Length?"Attack":i<m.attacks.Length+m.defenses.Length+1?"Escort":"Defense";
                        var test=gen.Build(w,id,Ranked(w.nodes[id],2),m,kind,1,s.costs[1]);
                        Assert(test.map_id!="marrow","Black Marrow is out of rotation");
                        for(int spin=0;spin<12;spin++){
                            var high=Json.Clone(w);
                            high.day+=spin*(kind=="Attack"?m.attacks.Length:m.defenses.Length+1);
                            high.reaver_pressure=60;
                            // Exercise air cover on S even when the starting scenario has no airfield.
                            if(spin%2==0){
                                var airfield=high.nodes[id];
                                airfield.facility="airfield";
                                airfield.control=80;
                                airfield.integrity=100;
                                airfield.aircraft=3;
                                airfield.logistics=1;
                                airfield.mbt=25;
                                airfield.beta=5000;
                                high.stock.ammo=100;
                            }
                            var order=gen.Build(high,id,Ranked(high.nodes[id],4),m,kind,spin%3,s.costs[1]);
                            var flight=gen.Dispatch(order,high.campaign,"laser",spin+1,spin);
                            var laserDoc=Json.Parse<System.Text.Json.JsonElement>(flight.body);
                            CheckLaserStart(laserDoc,maps[flight.map_id]);
                            var change=laserDoc.GetProperty("changes");
                            var units=change.GetProperty("place").GetProperty("add").EnumerateObject().ToArray();
                            var heavies=units.Where(x=>x.Value.GetProperty("kind").GetString()=="heavy").ToArray();
                            var native=laserDoc.GetProperty("base").GetString()=="hive_landing_horde"?2:0;
                            var triggers=change.GetProperty("events").EnumerateArray().ToDictionary(x=>x.GetProperty("id").GetString()!);
                            string label=order.map_id+" "+kind+" "+spin;
                            Assert(heavies.Length+native is 2 or 3,"S heavy budget "+label);
                            bool air=triggers.ContainsKey("air_support");
                            if(spin%2==0)Assert(air==(native==0&&!order.cull&&new Theater(s,high).AirCover(id)),"airfield eligibility "+label);
                            Assert((order.guns>0)==triggers.ContainsKey("arty_call"),"MLRS availability "+label);
                            if(air){
                                var summary=Json.Parse<System.Text.Json.JsonElement>(Json.Encode(Theater.Project(flight,0,0,s.mix))).GetProperty("support");
                                Assert(summary.GetProperty("air").GetString()=="clear"&&summary.GetProperty("push").GetInt32()==flight.seconds*3/4,
                                    "shared optional bomber task under fog");
                                var all=triggers["sky_clear"].GetProperty("after").EnumerateArray().Select(v=>v.GetString()).ToHashSet();
                                foreach(var u in units){
                                    var piece=u.Value;
                                    Assert(!piece.TryGetProperty("lasers",out var escortCount)||escortCount.GetInt32()==0,"untracked escort");
                                    string? target=piece.GetProperty("kind").GetString() switch{
                                        "heavy"=>"heavy","laser"=>"group","big" when piece.GetProperty("beta").GetString()=="fort_laser"=>"fort",_=>null
                                    };
                                    if(target==null)continue;
                                    var gate=triggers["clear_"+u.Name];
                                    var loss=gate.GetProperty("when").GetProperty("loss");
                                    Assert(all.Remove("clear_"+u.Name)&&loss.GetProperty("of").GetString()==target+":op_"+u.Name&&
                                        loss.GetProperty("pct").GetInt32()==100&&triggers.ContainsKey(gate.GetProperty("after")[0].GetString()!),"complete air clearance "+label);
                                }
                                Assert(all.Count==0&&triggers["air_support"].GetProperty("after").EnumerateArray().Select(v=>v.GetString())
                                    .SequenceEqual(new[]{"sky_clear","push_in"})&&change.GetProperty("director").GetProperty("sets").GetProperty("flank").GetProperty("lasers").GetInt32()==0,"gated bombers "+label);
                                var bombing=triggers["air_support"].GetProperty("do").EnumerateArray().Single(a=>a[0].GetString()=="bombers");
                                var countdown=triggers["air_eta"];
                                Assert(bombing[1].GetString()=="op_push"&&bombing[2].GetInt32()==20&&
                                    countdown.GetProperty("after")[0].GetString()=="air_support"&&
                                    countdown.GetProperty("when").GetProperty("t").GetInt32()==bombing[2].GetInt32()&&
                                    countdown.GetProperty("show").GetString()!.Length is >0 and <=24,"bomber warning "+label);
                                if(spin==0)File.WriteAllText(StatePaths.Under(dir,$"air-{order.map_id}-{kind}.json"),flight.body);
                            }
                            Assert(triggers.Count<=116&&units.Length<=58&&units.Count(u=>u.Value.GetProperty("kind").GetString()=="flight")<=1,
                                "S friendly reinforcement capacity "+label);
                            // Close escorts stay with their artillery pieces. Spacing applies to independent pods.
                            foreach(var escort in units.Where(u=>u.Name.StartsWith("gun_screen")))
                                Assert(escort.Value.GetProperty("at").GetRawText()==change.GetProperty("place").GetProperty("add")
                                    .GetProperty(escort.Name.Replace("gun_screen","gun_guard")).GetProperty("at").GetRawText(),"gun escort position");
                            var batteries=units.Where(u=>!u.Name.StartsWith("gun_screen")&&u.Value.GetProperty("kind").GetString()=="laser")
                                .Select(u=>u.Value.GetProperty("at").EnumerateArray().Select(x=>x.GetInt32()).ToArray()).ToArray();
                            for(int siteIndex=0;siteIndex<batteries.Length;siteIndex++){
                                var pos=batteries[siteIndex];
                                if(order.map_id=="basin")Assert(LaserSites.ClearOfLine(pos),"Line battery near native herd "+label);
                                Assert(batteries.Skip(siteIndex+1).All(q=>Math.Pow(q[0]-pos[0],2)+Math.Pow(q[1]-pos[1],2)>=950*950),"battery separation "+label);
                            }
                            var arrivals=new HashSet<int>();
                            foreach(var h in heavies){
                                var ev=triggers[h.Name+"_in"];
                                Assert(h.Value.GetProperty("reserve").GetBoolean()&&ev.GetProperty("do")[0][1].GetString()=="op_"+h.Name&&
                                    arrivals.Add(ev.GetProperty("when").GetProperty("t").GetInt32()),"staggered Heavy Lasers "+label);
                            }
                            foreach(var pod in units.Where(x=>x.Name.StartsWith("pod"))){
                                string guard="cover"+pod.Name[3];
                                Assert(triggers[guard+"_in"].GetProperty("when").GetProperty("t").GetInt32()+12==
                                    triggers[pod.Name+"_in"].GetProperty("when").GetProperty("t").GetInt32()&&
                                    pod.Value.GetProperty("at").GetRawText()==change.GetProperty("place").GetProperty("add").GetProperty(guard).GetProperty("at").GetRawText(),"guarded pod "+label);
                            }
                            if(spin==0||heavies.Length==3)File.WriteAllText(StatePaths.Under(dir,$"laser-{order.map_id}-{kind}.json"),flight.body);
                        }
                        CheckVariants(gen,w,test,s,dir);
                        for(int variant=0;variant<3;variant++){
                            var sample=Json.Clone(w);
                            sample.nodes[id]=Ranked(sample.nodes[id],variant+1);
                            sample.day+=(kind=="Attack"?m.attacks.Length:m.defenses.Length+1)*variant;
                            var run=gen.Build(sample,id,sample.nodes[id],m,kind,variant,s.costs[variant]);
                            Assert(run.seconds==new[]{600,720,900}[variant]&&run.map_id==test.map_id,"rotation and duration");
                            File.WriteAllText(StatePaths.Under(dir,$"route-{run.map_id}-{kind}-{variant}.json"),run.body);
                            if(kind=="Attack"&&maps[run.map_id].zone is "sakaigawa" or "coast" or "kitayama"){
                                for(int spin=0;spin<4;spin++){
                                    sample.day=w.day+m.attacks.Length*spin;
                                    var hunt=gen.Build(sample,id,sample.nodes[id],m,kind,variant,s.costs[variant]);
                                    var doc=Json.Parse<System.Text.Json.JsonElement>(hunt.body);
                                    var add=doc.GetProperty("changes").GetProperty("place").GetProperty("add");
                                    Assert(add.TryGetProperty("heavy",out _)==(spin%2==0),"Laserjagd rotation");
                                    Assert(Generator.Rank(doc)=="CBAS"[variant].ToString(),"rank rotation");
                                    if(spin%2==0)File.WriteAllText(StatePaths.Under(dir,$"hunt-{run.map_id}-{spin}-{variant}.json"),hunt.body);
                                }
                            }
                        }
                        bool wall=maps[test.map_id].@base=="seawall";
                        var terrain=maps[test.map_id];
                        var chart=GroundSurvey.For(terrain);
                        var added=Json.Parse<System.Text.Json.JsonElement>(test.body).GetProperty("changes").GetProperty("place").GetProperty("add");
                        if(chart!=null){
                            File.WriteAllText(StatePaths.Under(dir,$"survey-{terrain.id}-{test.kind}.json"),test.body);
                            foreach(var site in new[]{"front","rear","relay","garrison","support","rockets"}){
                                if(!added.TryGetProperty(site,out var item))continue;
                                var coords=item.GetProperty("at").EnumerateArray().Select(x=>x.GetInt32());
                                Assert((site=="rear"&&chart.lines?.Any(l=>coords.SequenceEqual(l.post))==true)||coords.SequenceEqual(chart.sites[site=="rockets"?"guns":site].at),"survey placement "+site);
                            }
                            if(added.TryGetProperty("armor",out var mbt)){
                                var lane=chart.Approach(terrain.@base,test.mbt,w.day-1+w.nodes.Keys.ToList().IndexOf(id));
                                bool moves=mbt.TryGetProperty("from",out var spawn);
                                Assert(moves==(lane!=null&&test.mbt==4),"route gating");
                                Assert(mbt.GetProperty("at").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(
                                    moves?lane!.at:chart.sites["armor"].at),"armor destination");
                                if(moves)Assert(spawn.EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(lane!.from),"armor departure");
                            }
                        }
                        Assert(test.body.Contains("\"phase2\"")&&(wall||test.body.Contains("\"salvaged\"")),"native objectives");
                        var generated=Json.Parse<System.Text.Json.JsonElement>(test.body).GetProperty("changes");
                        var triggersById=generated.GetProperty("events").EnumerateArray().ToDictionary(e=>e.GetProperty("id").GetString()!);
                        if(triggersById.TryGetValue("wp3",out var lastPoint)){
                            Assert(!lastPoint.GetRawText().Contains("cp_op_success") &&
                                !generated.GetRawText().Contains("cp_op_success"),"intermediate objectives cannot call return to base");
                            foreach(var trigger in triggersById.Values)
                                if(trigger.TryGetProperty("after",out var parents))
                                    Assert(!parents.EnumerateArray().Any(p=>p.GetString()=="wp3"),"WP3 never gates mission outcomes");
                            if(!wall&&kind!="Escort"&&(triggersById.ContainsKey("rotation_end")||triggersById.ContainsKey("extract"))){
                                var end=kind=="Defense"?"rotation_end":"extract";
                                Assert(generated.GetProperty("objectives").GetProperty("win").GetString()=="events" &&
                                    triggersById["fallback"].GetRawText().Contains("obj_add") &&
                                    triggersById["salvaged"].GetRawText().Contains("obj_done") &&
                                    !triggersById[end].GetProperty("show").GetString()!.Contains("WP 1-3") &&
                                    (!triggersById.ContainsKey("withdraw")||triggersById["withdraw"].GetProperty("when").GetProperty("t").GetInt32()==90),
                                    "hold, recovery and withdrawal objectives");
                                foreach(var key in new[]{"relieved","hunt_extract","clearance","recon_complete","withdraw"})
                                    if(triggersById.TryGetValue(key,out var ending))
                                        Assert(ending.GetProperty("when").GetProperty("objectives").GetString()=="done","recovery gates "+key);
                            }
                        }
                        Assert(!test.body.Contains("op_convoy")&&!test.body.Contains("\"truck\""),"no unverified truck routes");
                        foreach(var ev in Json.Parse<System.Text.Json.JsonElement>(test.body).GetProperty("changes").GetProperty("events").EnumerateArray()){
                            foreach(var action in ev.GetProperty("do").EnumerateArray()){
                                var verb=action[0].GetString();
                                Assert((verb!="mark"||ev.GetProperty("id").GetString() is "route" or "wp1" or "wp2") && (verb!="objective" || action.GetArrayLength()==2 && action[1].ValueKind==System.Text.Json.JsonValueKind.String),
                                    "custom waypoint redirects native flight lead");
                            }
                            if(ev.GetProperty("when").TryGetProperty("enter",out _))
                                Assert(ev.GetProperty("id").GetString() is "wp1" or "wp2" or "wp3" || kind=="Defense" && ev.GetProperty("id").GetString()=="bonus","flight checkpoint");
                        }
                        Console.WriteLine($"PASS native flight navigation {test.map_id} {test.kind}");
                        if(wall){
                            for(int tier=0;tier<3;tier++){
                                var line=gen.Build(w,id,Ranked(w.nodes[id],tier+1),m,kind,tier,s.costs[tier]);
                                var changes=Json.Parse<System.Text.Json.JsonElement>(line.body).GetProperty("changes");
                                var events=changes.GetProperty("events").EnumerateArray().ToDictionary(ev=>ev.GetProperty("id").GetString()!);
                                var hold=new[]{600,720,900}[tier];
                                var units=changes.GetProperty("place").GetProperty("add");
                                Assert(events.ContainsKey("fort_down")==units.TryGetProperty("guard_fort",out _) &&
                                    (tier!=2||events["fort_down"].GetProperty("when").GetProperty("loss").GetProperty("of").GetString()=="fort:op_guard_fort") &&
                                    (tier!=0||!events.ContainsKey("fort_in")),"tiered independent Fort relief");
                                Assert(changes.GetProperty("no_end").GetBoolean() && events["rotation_end"].GetProperty("when").GetProperty("t").GetInt32()==hold && line.seconds==hold &&
                                    events["hunt_in"].GetProperty("when").GetProperty("t").GetInt32()==hold/4 &&
                                    events["wall_in"].GetProperty("when").GetProperty("t").GetInt32()==hold*2/3 &&
                                    units.GetProperty("lookout").GetProperty("kind").GetString()=="laser" &&
                                    units.GetProperty("lookout").GetProperty("count").GetInt32()==tier+2 &&
                                    events["bonus"].GetProperty("after")[0].GetString()=="hunt_in" &&
                                    events["bonus"].GetProperty("when").GetProperty("loss").GetProperty("of").GetString()=="group:op_lookout" &&
                                    events["overrun"].GetProperty("do")[1][0].GetString()=="lose" &&
                                    events.ContainsKey("relieved")&&!line.body.Contains("\"op_convoy\""),"wall hold and hunt timing");
                                File.WriteAllText(StatePaths.Under(dir,$"wall-{tier}-{i}.json"),line.body);
                            }
                            Assert(test.kind=="Defense" && test.wall_delivery==(kind=="Escort") && test.seconds==720 &&
                                test.body.Contains("\"relieved\"") && !test.body.Contains("\"kills\"") &&
                                test.body.Contains("group:op_lookout") && test.body.Contains("post:op_front") &&
                                (test.mbt==0||test.body.Contains("ally_spawn")),"timed wall defense");
                        }else if(kind=="Escort"){
                            var events=Json.Parse<System.Text.Json.JsonElement>(test.body).GetProperty("changes").GetProperty("events")
                                .EnumerateArray().ToDictionary(x=>x.GetProperty("id").GetString()!);
                            Assert(events["arrived"].GetProperty("after").GetArrayLength()==1 &&
                                events["arrived"].GetProperty("when").GetProperty("kills").GetInt32()==180 &&
                                events["fallback"].GetProperty("when").GetProperty("t").GetInt32()==720 &&
                                events["salvaged"].GetProperty("when").GetProperty("kills").GetInt32()==90,"mobile resupply");
                            var order=events.Keys.ToList();
                            Assert(order.IndexOf("salvaged")<order.IndexOf("arrived") &&
                                events["salvaged"].GetProperty("after").GetArrayLength()==1 &&
                                events["cutoff"].GetProperty("when").GetProperty("t").GetInt32()==75 &&
                                new[]{"guide","fallback"}.All(k=>!events[k].GetProperty("do")[0][1].GetString()!.Contains("WP 1-3")) &&
                                new[]{"fallback","cutoff"}.All(k=>events[k].GetProperty("show").GetString()!.Length is >0 and <=24),
                                "escort deadlines and recovery priority");
                        }
                        var director=new Director(s);
                        var recovery=new Result(test.mission_id,test.file_hash,"check",true,0,0,pyrrhic:true,bonus:true,setback:true);
                        Reject(()=>director.Settle(w,test,recovery with{win=false}));
                        var full=director.Settle(Json.Clone(w),test,recovery with{pyrrhic=false});
                        var partial=director.Settle(w,test,recovery);
                        Assert(partial.pyrrhic&&partial.bonus&&partial.setback&&partial.ammo==-test.cost&&
                               partial.after.control<=full.after.control,"fallback and delivery");
                        File.WriteAllText(StatePaths.Under(dir,$"sample-{m.id}-{i}.json"),test.body);
                    }
                }
                var a=offers[0];var b=offers[1];
                Claim Pick(Plan p)=>new(p.mission_id,p.file_hash,Json.Random());
                var one=Pick(a);var two=Pick(b);
                System.Text.Json.JsonElement Board(object value)=>System.Text.Json.JsonSerializer.SerializeToElement(value,Json.Opt);
                var proof=Json.Random(32);
                var lead=Board(c.Team("A",new("share",a.mission_id,proof:proof),start));
                var code=lead.GetProperty("team").GetProperty("code").GetString();
                Reject(()=>c.Team("B",new("join",code:"wrong"),start));
                Reject(()=>c.Team("B",new("join",code:code),start));
                Reject(()=>c.Team("B",new("join",code:code,proof:Json.Random(32)),start));
                var follower=Board(c.Team("B",new("join",code:code,proof:proof),start));
                Assert(!follower.GetProperty("team").GetProperty("leader").GetBoolean() &&
                    !follower.GetProperty("plans").EnumerateObject().Any()&&
                    !follower.GetProperty("briefings").GetProperty(a.node).TryGetProperty("body",out _),"briefing only");
                string Support(System.Text.Json.JsonElement board)=>board.GetProperty("briefings").GetProperty(a.node).GetProperty("support").GetRawText();
                Assert(Support(lead)==Support(follower),"leader and wing share support orders before guest acceptance");
                Reject(()=>c.Accept("B",Json.Random(),start));
                Assert(Board(c.Accept("B",a.mission_id,start)).GetProperty("plans").EnumerateObject().Single().Value.GetProperty("body").GetString()==a.body,"shared mission");
                Reject(()=>c.Reserve("B",Pick(a),start));
                Reject(()=>c.Reserve("A",two,start));
                c.Reserve("A",one,start);
                Assert(Support(lead)==Support(Board(c.Board("B",start,null))),"wing support orders remain pinned after launch");
                Assert(Board(c.Board("B",start,null)).GetProperty("plans").GetProperty(a.node).GetProperty("file_hash").GetString()==a.file_hash,"in-flight sync");
                Assert(!Board(c.Board("C",start,null)).GetProperty("plans").TryGetProperty(a.node,out _),"other team isolation");
                c.Team("B",new("leave"),start);
                c.Team("D",new("join",code:code,proof:proof),start);
                Reject(()=>c.Reserve("B",Pick(a),start));
                c.Reserve("B",two,start);
                Result Win(Plan p,Claim cl)=>new(p.mission_id,p.file_hash,cl.sortie_id,true,p.beta,0);
                var r=Win(a,one);
                Reject(()=>c.Submit("B",r,start));
                Reject(()=>c.Submit("A",r with{beta=a.beta+1},start));
                c.Submit("A",r,start);c.Submit("A",r,start);
                Assert(c.World.day==1&&c.World.reports.Count==1,"idempotent");
                Assert(Board(c.Board("D",start,null)).GetProperty("team").ValueKind==System.Text.Json.JsonValueKind.Null,"team closed");
                Reject(()=>c.Team("C",new("join",code:code,proof:proof),start));
                c.Tick(start.AddMinutes(11));
                Assert(c.World.day==1,"pinned");
                c.Submit("B",Win(b,two),start.AddMinutes(11));
                Assert(c.World.day==2&&c.World.reports.Count==2,"day change");
                Console.WriteLine($"PASS concurrency {cfg.scenario}");
            }
            using(var c=new Campaign(dir,cfg,s,maps,lang,start.AddMinutes(11)))Assert(c.World.day==2&&c.World.reports.Count==2,"restart");
            using(var timed=new Campaign(dir+"-default",cfg,s,maps,lang,start)){
                var plan=timed.Offers.Values.First();
                var request=new Claim(plan.mission_id,plan.file_hash,Json.Random());
                var expires=start.AddMinutes(90);
                Assert(timed.Reserve("pilot",request,start).expires==expires,"default 90 minutes");
                timed.Tick(expires.AddSeconds(-1));
                Assert(timed.World.day==1,"long mission crosses midnight");
                timed.Tick(expires);
                Assert(timed.World.day==2&&timed.World.reports.Count==0,"discard on exact cutoff");
                Reject(()=>timed.Submit("pilot",new(plan.mission_id,plan.file_hash,request.sortie_id,true,plan.beta,0),expires));
            }
            foreach(var outcomeMode in new[]{"discard","failed"}){
                var options=cfg with{grace_minutes=1,timeout_outcome=outcomeMode};
                var folder=dir+"-lease-"+outcomeMode;
                using(var c=new Campaign(folder,options,s,maps,lang,start)){
                    var plan=c.Offers.Values.First();
                    var proof=Json.Random(32);
                    c.Team("leader",new("share",plan.mission_id,proof:proof),start);
                    var id=Json.Random();
                    var old=Json.Encode(c.World.nodes);
                    var ammo=c.World.stock.ammo;
                    var claim=new Claim(plan.mission_id,plan.file_hash,id);
                    c.Reserve("leader",claim,start);
                    var end=start.AddMinutes(1);
                    c.Tick(end);c.Tick(end);
                    Assert(!c.Offers.ContainsKey(plan.node),"expired plan returned");
                    Reject(()=>c.Reserve("leader",claim,end));
                    Reject(()=>c.Submit("leader",new(plan.mission_id,plan.file_hash,id,true,plan.beta,0),end));
                    if(outcomeMode=="discard")Assert(c.World.reports.Count==0&&c.World.stock.ammo==ammo&&old==Json.Encode(c.World.nodes)&&c.World.played.Count==0,"no discard effects");
                    else Assert(c.World.reports.Single().reason=="timeout"&&c.World.stock.ammo==ammo-plan.cost,"one loss");
                    var second=c.Offers.Values.First();
                    var ticket=Json.Random();
                    c.Reserve("solo",new(second.mission_id,second.file_hash,ticket),end);
                    c.Cancel("solo",ticket,end);c.Cancel("solo",ticket,end);
                    Assert(!c.Offers.ContainsKey(second.node),"abort retirement");
                }
                using var restored=new Campaign(folder,options,s,maps,lang,start.AddMinutes(2));
                Assert(outcomeMode=="discard"?restored.World.discarded.Count==2:restored.World.reports.Count==2,"retirement persists");
                restored.Tick(start.AddMinutes(11));
                Assert(restored.World.day==2&&restored.World.discarded.Count==0,"rollover after expiry");
                Console.WriteLine($"PASS lobby proof and {outcomeMode} retirement {cfg.scenario}");
            }
            foreach(bool fly in new[]{false,true}){
                using var c=new Campaign(dir+"-"+fly,cfg,s,maps,lang,start);
                for(int day=1;day<=s.days&&c.World.outcome=="";day++){
                    var now=start.AddMinutes(10*(day-1));
                    while(fly&&c.Offers.Count>0){
                        var p=c.Offers.Values.OrderByDescending(p=>p.priority).First();
                        var claim=new Claim(p.mission_id,p.file_hash,Json.Random());
                        c.Reserve("A",claim,now);
                        int before=c.World.nodes[p.node].beta;
                        c.Submit("A",new(p.mission_id,p.file_hash,claim.sortie_id,true,400,0,0,400),now);
                        Assert(c.World.nodes[p.node].beta==before-400,"credit only observed kills");
                    }
                    c.Tick(now.AddMinutes(10));
                    Assert(c.World.stock.ammo>=0&&c.World.nodes.Values.All(n=>n.mbt>=0&&n.tsf>=0&&n.mlrs>=0&&n.beta>=0&&n.control is >=0 and <=100),"nonnegative");
                    Console.Write($"{c.World.held}({c.World.nodes.Count}) ");
                }
                Console.WriteLine($"fly={fly} {c.World.outcome} after {c.World.reports.Count} sorties");
                var oldWar=c.World.campaign;
                Assert(c.Offers.Count==0&&c.World.restart_at!=null,"finished board empty");
                c.Tick(c.World.restart_at!.Value);
                Assert(c.World.campaign!=oldWar&&c.World.played.Count==0&&c.World.discarded.Count==0,"fresh roster");
            }
            var policy=Json.Clone(s);
            policy.npc_flights=false;
            policy.extensions["ndiv_research"]=new(true,true,"res://data/research/xb_10_tsf.json");
            using(var c=new Campaign(dir+"-policy",cfg,policy,maps,lang,start)){
                var p=c.Offers.Values.First();Assert(c.Offers.Values.All(o=>o.npc==0),"NPC switch");
                var cl=new Claim(p.mission_id,p.file_hash,Json.Random());
                Reject(()=>c.Reserve("A",cl,start));
                c.Reserve("A",cl with{extensions=["ndiv_research"]},start);
            }
        }
        Console.WriteLine("PASS all");
    }
}
