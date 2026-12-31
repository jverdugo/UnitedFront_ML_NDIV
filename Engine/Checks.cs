static class Checks {
    static void Assert(bool ok,string context){if(!ok)throw new Exception(context);}
    static void Reject(Action act){try{act();}catch(InvalidOperationException){return;}throw new Exception("Should reject");}
    static void CheckHangar(string dir,Config cfg,Scenario spec,Dictionary<string,Terrain> maps,Dictionary<string,string> lang,DateTimeOffset start){
        using var game=new Campaign(dir,cfg,spec,maps,lang,start);
        System.Text.Json.JsonElement Stock(object reply)=>System.Text.Json.JsonSerializer.SerializeToElement(reply,Json.Opt)
            .GetProperty("world").GetProperty("supply");
        var fleet=game.World.fleet!;
        fleet.stock["j8"]=1;
        fleet.guns["type87v3"]=2;
        var last=new TeamRequest("supply",supply:new("j8",["j8","j8"],["type87v3","type87v3"]));
        var relief=new TeamRequest("supply",supply:new(Fleet.Starter,guns:[Fleet.StarterGun],emergency:true));
        Reject(()=>game.Team("B",relief,start));
        var own=Stock(game.Team("A",last,start));
        string key=own.GetProperty("hold").GetString()!;
        Assert(own.GetProperty("available").GetProperty("j8").GetInt32()==1&&
            own.GetProperty("guns").GetProperty("type87v3").GetInt32()==2,"owner may edit held copies");
        var free=own.GetProperty("global_stock");
        Assert(free.GetProperty("available").GetProperty("j8").GetInt32()==0&&
            free.GetProperty("guns").GetProperty("type87v3").GetInt32()==0,"global inventory excludes own hold");
        var rival=Stock(game.Board("B",start,null));
        var remaining=new Dictionary<string,int>(fleet.stock);
        foreach(var id in remaining.Keys)if(id!="j8")fleet.stock[id]=0;
        fleet.upgrades.Add("tsf_armor");
        var loan=Stock(game.Team("B",relief,start));
        Assert(loan.GetProperty("emergency").GetString()==Fleet.Starter&&
            loan.GetProperty("upgrades").GetArrayLength()==0&&fleet.upgrades.Contains("tsf_armor"),
            "last held TSF activates the unmodified loan without deleting upgrades");
        Reject(()=>game.Team("C",new("supply",supply:new("j8",emergency:true)),start));
        Reject(()=>game.Team("C",new("supply",supply:new(Fleet.Starter,guns:["t87s"],emergency:true)),start));
        fleet.stock=remaining;
        var pendingLoan=Stock(game.Board("B",start,null));
        Assert(pendingLoan.GetProperty("emergency").GetString()==Fleet.Starter,
            "restocking cannot silently upgrade a confirmed emergency fit");
        var returned=Stock(game.Team("B",new("supply"),start));
        Assert(returned.GetProperty("emergency").ValueKind==System.Text.Json.JsonValueKind.Null&&
            returned.GetProperty("upgrades").GetArrayLength()==fleet.upgrades.Count,
            "normal aircraft and upgrades return after the loan is released");
        fleet.upgrades.Remove("tsf_armor");
        Assert(rival.GetProperty("available").GetProperty("j8").GetInt32()==0&&
            rival.GetProperty("guns").GetProperty("type87v3").GetInt32()==0,"hangar stock hidden from rival flights");
        Reject(()=>game.Team("B",new("supply",supply:new("j8")),start));
        Reject(()=>game.Team("B",new("supply",supply:new("f4",guns:["type87v3"])),start));
        Reject(()=>game.Team("A",new("supply",supply:new("f4",guns:["type87v3","type87v3","type87v3"])),start));
        Assert(!game.Hangar("B",key,false,start)&&game.Hangar("A",key,true,start.AddSeconds(20)),"only holder renews");
        Reject(()=>game.Team("B",last,start.AddSeconds(46)));
        game.Tick(start.AddSeconds(66));
        Assert(!game.Hangar("A",key,true,start.AddSeconds(66)),"hard disconnect expires without renewal");
        var now=start.AddSeconds(67);
        var fresh=Stock(game.Team("B",last,now)).GetProperty("hold").GetString()!;
        var replacement=Stock(game.Team("B",last,now)).GetProperty("hold").GetString()!;
        Assert(!game.Hangar("B",fresh,false,now)&&game.Hangar("B",replacement,false,now),"old cancel cannot release replacement");
        game.Team("A",last,now);
        game.Team("A",new("leave"),now);
        var lead=game.OffersFor("A").Values.First();
        var proof=Json.Random(32);
        var shared=System.Text.Json.JsonSerializer.SerializeToElement(game.Team("A",new("share",lead.mission_id,proof:proof),now),Json.Opt);
        var code=shared.GetProperty("team").GetProperty("code").GetString();
        game.Team("B",new("join",code:code,proof:proof,peer:2),now);
        game.Team("B",last,now);
        game.Team("B",new("leave"),now);
        var slot=Stock(game.Team("A",last,now)).GetProperty("hold").GetString()!;
        game.Team("B",new("join",code:code,proof:proof,peer:2),now);
        var guestHold=Stock(game.Team("B",new("supply",supply:new("f4",guns:["t87s"])),now)).GetProperty("hold").GetString()!;
        var claim=new Claim(lead.mission_id,lead.file_hash,Json.Random(),hold:slot);
        Reject(()=>game.Reserve("A",claim with{hold=key},now));
        var held=game.Reserve("A",claim,now);
        Assert(held.allocation!.seats.Count==2&&held.allocation.percent==100&&
            game.Reserve("A",claim,now).sortie==held.sortie,"co-op conversion and claim retry");
        Assert(!game.Hangar("A",slot,false,now),"hangar cancel cannot free active lease");
        Reject(()=>game.Team("C",last,now));
        Assert(!game.Hangar("B",guestHold,true,now),"guest heartbeat ends when the sortie takes its hold");
        var snapshot=Stock(game.Board("C",now,null));
        Assert(snapshot.GetProperty("available").GetProperty("j8").GetInt32()==0&&
            snapshot.GetProperty("guns").GetProperty("type87v3").GetInt32()==0,"claim does not double hold");
        game.Cancel("A",claim.sortie_id,now);
        Assert(!game.Hangar("B",guestHold,true,now)&&
            Stock(game.Board("B",now,null)).GetProperty("guns").GetProperty("t87s").GetInt32()==fleet.guns["t87s"],
            "a missing guest hold after landing is independent of free inventory");
        game.Team("C",last,now);
        game.Team("C",new("supply"),now);
        game.Team("D",last,now);
        game.Team("D",new("supply"),now);
        // Two independent leaders compete for the same last aircraft and gun pair.
        var first=game.OffersFor("D").Values.First();
        var second=game.OffersFor("E").Values.First();
        game.Team("D",new("share",first.mission_id,proof:Json.Random(32)),now);
        game.Team("E",new("share",second.mission_id,proof:Json.Random(32)),now);
        var firstId=Stock(game.Team("D",last,now)).GetProperty("hold").GetString()!;
        Reject(()=>game.Team("E",last,now));
        Assert(game.Hangar("D",firstId,false,now),"first flight cancels before launch");
        var secondId=Stock(game.Team("E",last,now)).GetProperty("hold").GetString()!;
        var launch=new Claim(second.mission_id,second.file_hash,Json.Random(),hold:secondId);
        var deployed=game.Reserve("E",launch,now);
        Assert(deployed.allocation!.seats.Count==1,"NPC wings do not reserve player stock");
        Assert(!game.Hangar("E",secondId,false,now),"late release cannot free a launched flight");
        Reject(()=>game.Team("D",last,now));
        Reject(()=>game.Team("D",new("supply",supply:new("f4",guns:["type87v3"])),now));
        game.Cancel("E",launch.sortie_id,now);
        game.Team("D",last,now);
        var nextOffer=game.OffersFor("E").Values.First();
        var proof2=Json.Random(32);
        var shared2=System.Text.Json.JsonSerializer.SerializeToElement(game.Team("E",new("share",nextOffer.mission_id,proof:proof2),now),Json.Opt);
        var code2=shared2.GetProperty("team").GetProperty("code").GetString();
        game.Team("F",new("join",code:code2,proof:proof2,peer:3),now,stockChoice:true);
        game.Board("E",now,null,stockChoice:false);
        Assert(Stock(game.Board("F",now,null)).GetProperty("order_percent").GetInt32()==1,"F7 enabled still needs a hold");
        var mixed=Stock(game.Team("F",new("supply",supply:new("f4")),now));
        Assert(mixed.GetProperty("order_percent").GetInt32()==15&&mixed.GetProperty("percent").GetInt32()==30,
            "wing confirmed, leader personal: independent rates");
        var sortie=new Claim(nextOffer.mission_id,nextOffer.file_hash,Json.Random());
        var frozen=game.Reserve("E",sortie,now);
        game.Board("E",now,null,stockChoice:true);
        var guest=Stock(game.Board("F",now,null,stockChoice:false));
        Assert(frozen.allocation!.order_percent==15&&frozen.allocation.seats.ContainsKey(3)&&
            guest.GetProperty("order_percent").GetInt32()==15&&guest.GetProperty("percent").GetInt32()==30,
            "both F7 changes after launch preserve the allocation");
        game.Cancel("E",sortie.sortie_id,now);
        Console.WriteLine("PASS independent flight leaders, hangar handoff, launch and sortie cancellation");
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
            c.Squadron("pilot",new(war,squadron:2),start);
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
            c.Tick(restart);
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
            c.Tick(now.AddMinutes(5));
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
        Assert(Enumerable.Range(0,13).Select(Fleet.Capacity).SequenceEqual(new[]{0,0,0,0,1,2,3,4,5,6,7,7,7}),
            "four allied sectors open one slot, ten open all seven");
        var fleet=new Fleet();
        fleet.Initialize(true);
        var offers=Enumerable.Range(0,12).ToDictionary(i=>"N"+i,_=>4);
        fleet.Schedule(offers,Fleet.Capacity(3));
        Assert(fleet.orders.Count==0,"no orders under four");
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
            Assert(front.orders[0].success==1500&&front.orders[0].failure==1500,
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
        var personalFlight=personal.Allocate([],1,[]);
        personal.Apply(personalFlight,"home",true,1);
        Assert(personalFlight.percent==1&&personal.order!.success==50,"personal flight earns 1% research credit");
        var depleted=new Fleet{stock=new(){{Fleet.Starter,0}},guns=new(){{Fleet.StarterGun,0}}};
        var emergencyFit=new Requisition(Fleet.Starter,[Fleet.Starter],["type87v3"],true);
        var reliefFlight=depleted.Allocate(new(){{1,emergencyFit},{2,emergencyFit}},2,[]);
        Assert(reliefFlight.percent==100&&depleted.Available([],[emergencyFit])[Fleet.Starter]==0,
            "loaners receive flight credit without consuming TSFs");
        Reject(()=>depleted.Allocate(new(){{1,emergencyFit with{guns=[]}}},1,[]));
        Reject(()=>depleted.Allocate(new(){{1,emergencyFit with{guns=[Fleet.StarterGun,Fleet.StarterGun]}}},1,[]));
        Assert(depleted.AvailableGuns([],[emergencyFit])[Fleet.StarterGun]==0,"loan guns do not reserve normal copies");
        depleted.Losses(reliefFlight,[1,2]);
        Assert(depleted.stock[Fleet.Starter]==0&&depleted.guns[Fleet.StarterGun]==0,"loan losses leave both inventories intact");
        Console.WriteLine("PASS emergency aircraft, weapon losses and BETA control");
        Assert(new[]{1,15,30,40,100}.SequenceEqual(Enumerable.Range(0,5).Select(i=>Fleet.Rate(i,4))),"four human rates");
        Assert(Fleet.Rate(1,2)==30&&Fleet.Rate(2,2)==100&&Fleet.Rate(0,1)==1,"human seats only");
        var fleet=new Fleet{stock=new(){{"j8",1}}};
        var one=fleet.Allocate(new(){{1,new("j8",["j8","j8"])}},2,[]);
        Assert(one.percent==30&&one.order_percent==15&&one.seats.Count==1,"NPC wings do not dilute mixed order credit");
        Assert(new[]{1,5,15,30,100}.SequenceEqual(Enumerable.Range(0,5).Select(i=>Fleet.OrderRate(i,4))),
            "four human Nina rates");
        Assert(Fleet.OrderRate(0,1)==1&&Fleet.OrderRate(1,1)==100&&Fleet.OrderRate(0,2)==1&&
            Fleet.OrderRate(2,2)==100&&Fleet.OrderRate(2,3)==15&&Fleet.OrderRate(6,8)==30,"human-only order rates");
        foreach(var kind in new[]{"research","supply","aircraft","resupply","upgrade"}){
            var nina=new Fleet{order=new("test","item",6,kind:kind)};
            var locked=Json.Clone(one);
            nina.Apply(locked,"test",true,1);
            nina.Apply(locked,"test",false,1);
            Assert(nina.order!.success==nina.order.step*15&&nina.order.failure==nina.order.step*15,
                "Nina credit for "+kind+" on both result bars");
        }
        Console.WriteLine("PASS Nina mixed stock 15%, independent war credit, NPC exclusion and save round-trip");
        Reject(()=>fleet.Allocate(new(){{1,new("j8")},{2,new("j8")}},2,[]));
        Reject(()=>fleet.Allocate(new(){{1,new("j8",["f14"])}},1,[]));
        fleet.Losses(one,[2,3]);
        Assert(fleet.stock["j8"]==1,"NPC loss");
        Assert(fleet.Losses(one,[1,1])==1,"one inventory loss per peer");
        Assert(fleet.stock["j8"]==0,"one human loss");
        fleet.Initialize(true);
        fleet.Schedule(new(){{"A",1}});
        var full=new Allocation([],100,0);
        fleet.Apply(full,"B",true,1);
        fleet.Apply(one,"A",true,1);
        Assert(fleet.order!.success==750,"mixed research uses 15% of the 50-point step");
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
        Assert(delivery.guns["amws21"]==6,"one resupply batch only");
        foreach(var (grade,batch) in new[]{(1,6),(2,10),(3,15),(4,20)}){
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
            Assert(op.previous!.success==10000&&op.guns["test"]==20,"success first issues exactly one batch");
        }
        var mixed=Json.Clone(japan);
        mixed.order=new("N","amws21",6,kind:"supply");
        var credit=full with{objective=mixed.sequence};
        mixed.Apply(credit,"N",true,1);
        mixed.Apply(credit with{percent=65},"N",true,1);
        mixed=Json.Clone(mixed);
        mixed.Apply(credit,"N",true,4);
        Assert(mixed.guns["amws21"]==14,"82.5 percent C and 17.5 percent S yield eight once");
        var load=japan.Allocate(new(){{1,new("f4",["f4"],["amws21","amws21"])}},1,[]);
        japan.Losses(load,[2,1,1]);
        Assert(japan.guns["amws21"]==4&&japan.stock["f4"]==59,"mounted guns lost once");
        var saved=Json.Clone(japan);
        saved.Initialize(true);
        Assert(saved.stock["f4"]==59&&saved.guns["amws21"]==4,"inventory restart");
        saved.guns["amws21"]=1;
        Reject(()=>saved.Allocate(new(){{1,new("f4",guns:["amws21"])},{2,new("j8",guns:["amws21"])}},2,[]));
        Reject(()=>saved.Allocate(new(){{1,new("f4",guns:["rail99"])}},1,[]));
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
        Assert(partial.order!.success==1650&&partial.order.failure==2000&&partial.order.quantity==1,"mixed flight and save progress");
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
            var cfg=new Config(Path.GetFileNameWithoutExtension(path),10);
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
            CheckHangar(dir+"-hangar",logistics,s,maps,lang,start);
            using(var sim=new Campaign(dir+"-fleet",logistics,s,maps,lang,start)){
                var control=sim.World.nodes.Values.Select(n=>n.control).ToArray();
                foreach(var n in sim.World.nodes.Values)n.control=0;
                var disabled=System.Text.Json.JsonSerializer.SerializeToElement(sim.Board("lead",start,null),Json.Opt)
                    .GetProperty("world").GetProperty("supply");
                Assert(disabled.GetProperty("capacity").GetInt32()==0&&disabled.GetProperty("orders").GetArrayLength()==0,
                    "no allied control means no active orders");
                int idx=0;
                foreach(var n in sim.World.nodes.Values)n.control=control[idx++];
                sim.Board("lead",start,null,stockChoice:false);
                sim.Board("wing",start,null,stockChoice:true);
                Assert(sim.StockChoice("lead")==false && sim.StockChoice("wing")==true,"token-specific F7 preferences");
                sim.Board("lead",start,null,stockChoice:true);
                var fleet=sim.World.fleet!;
                var target=sim.OffersFor("lead")[fleet.order!.node];
                var choice=new TeamRequest("supply",supply:new("j8",["j8","j8"],["type87v3","type87v3"]));
                sim.Team("lead",choice,start);
                var ticket=new Claim(target.mission_id,target.file_hash,Json.Random());
                var held=sim.Reserve("lead",ticket,start);
                sim.Board("lead",start,null,stockChoice:false);
                Assert(sim.StockChoice("lead")==false && held.allocation!.seats.ContainsKey(1),"F7 changes cannot rewrite the launched flight");
                Assert(held.allocation!.percent==100&&sim.World.fleet!.Available([held])["j8"]==19,"human hold");
                var issued=sim.World.fleet!.guns["type87v3"];
                Assert(sim.World.fleet.AvailableGuns([held])["type87v3"]==issued-2,"two human guns reserved");
                sim.Submit("lead",new(target.mission_id,target.file_hash,ticket.sortie_id,true,0,0,lost_peers:[2,3]),start);
                Assert(sim.World.inventory_losses==0 && sim.World.reaver_pressure==0,"only inventory losses increase Reaver odds");
                Assert(sim.World.fleet!.order!.success==5000&&sim.World.fleet.stock["j8"]==20,"supply settlement");
                Assert(sim.World.fleet.AvailableGuns([])["type87v3"]==issued,"NPC guns returned");
                sim.Team("lead",new("supply"),start);
                var other=sim.OffersFor("lead")[target.node];
                var id=Json.Random();
                sim.Reserve("lead",new(other.mission_id,other.file_hash,id),start);
                var loss=new Result(other.mission_id,other.file_hash,id,false,0,0);
                var report=sim.Submit("lead",loss,start);
                sim.Submit("lead",loss,start);
                Assert(report.delta!.weight<=.01&&sim.World.fleet!.order!.failure==50,"personal credit and replay");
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
                    firstWar.Tick(start.AddMinutes(10));
                    Assert(firstWar.Title==a.title&&firstWar.World.outcome!="","rotation waits for countdown");
                    firstWar.Tick(start.AddMinutes(13));
                    Assert(firstWar.Title==b.title&&firstWar.World.day==1&&firstWar.OffersFor("lead").Values.All(p=>b.nodes.ContainsKey(p.node)),"Kyoto rotation");
                }
                using var secondWar=new Campaign(path2,rotating,a,maps,lang,start.AddMinutes(14),alternate:b);
                Assert(secondWar.Title==b.title&&secondWar.OffersFor("lead").Count>0,"resume Kyoto operations");
                secondWar.Tick(start.AddMinutes(23));
                secondWar.Tick(start.AddMinutes(26));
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
                            Assert(types.Sum(t=>t.Value.GetInt32())==specialists+escorts,"specialists including escorts");
                        }
                    }
                    var visibility=s.intelligence==null?2:picture[plan.node].confidence;
                    int? expected=visibility switch{0=>null,1=>picture[plan.node].estimate,_=>plan.beta};
                    Assert(intel.GetProperty("enemy").GetRawText()==Json.Encode(expected),"sector intelligence");
                    Assert((intel.GetProperty("waves").ValueKind==System.Text.Json.JsonValueKind.Number)==(visibility==2),"wave disclosure");
                    Assert(!intel.TryGetProperty("body",out _)&&!intel.TryGetProperty("seed",out _),"dispatch redaction");
                }
                foreach(var p in offers)File.WriteAllText(StatePaths.Under(dir,p.title+".json"),p.body);
                var gen=new Generator(s,maps,lang,new byte[32]);
                var remnant=Json.Clone(c.World);
                foreach(var sector in remnant.nodes.Values)sector.beta=999;
                Assert(gen.Orders(remnant).Count==0,"small remnants");
                Assert(gen.Orders(remnant,"pilot").Count==1,"multiplayer remnant sweep");
                var fresh=Json.Clone(c.World);
                fresh.reaver_pressure=0;
                string freshNode=fresh.nodes.Keys.First();
                var attackMap=maps.Values.First(x=>x.attacks.Length>0);
                for(int tier=0;tier<3;tier++)
                    for(int day=1;day<=48;day++){
                        fresh.day=day;
                        var offer=gen.Build(fresh,freshNode,fresh.nodes[freshNode],attackMap,"Attack",tier,s.costs[tier]);
                        Assert(!offer.cull && !offer.body.Contains("\"reaver\""),"zero pressure excludes Reavers at every priority");
                    }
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
                        Assert(parsed.RootElement.GetProperty("grade").GetString()=="S","S rank culling");
                        var added=changes.GetProperty("place").GetProperty("add").EnumerateObject().Select(x=>x.Value).ToArray();
                        var specials=added.Where(x=>x.GetProperty("kind").GetString()=="big").ToArray();
                        Assert(specials.Length==4 && specials.All(x=>x.GetProperty("beta").GetString()=="reaver"),"Reavers only");
                        Assert(!added.Any(x=>x.GetProperty("kind").GetString() is "heavy" or "laser" or "fort" || x.TryGetProperty("lasers",out _))
                            && changes.GetProperty("director").GetProperty("sets").GetProperty("flank").GetProperty("lasers").GetInt32()==0,"no Laser escorts on culls");
                        var marks=changes.GetProperty("events").EnumerateArray()
                            .Where(x=>x.GetProperty("id").GetString()!.StartsWith("track"))
                            .Select(x=>x.GetProperty("when").GetProperty("t").GetInt32()).ToArray();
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
                        foreach(var (won,pyrrhic,expected) in new[]{(false,false,60m),(true,true,59.5m),(true,false,59m)}){
                            var settlement=Json.Clone(pressureWorld);
                            var escaped=new Result(trial.mission_id,trial.file_hash,Json.Random(),won,0,0,pyrrhic:pyrrhic,intercepted:true);
                            var credit=new Director(s).Settle(settlement,trial,escaped);
                            Assert(credit.cull_complete && settlement.reaver_pressure==expected,"cull reward follows sortie outcome");
                        }
                        templates.Add(pincer?"pincer":"sweep");
                    }
                }
                Assert(templates.Count==2,"both Reaver culls");
                foreach(var m in maps.Values.Where(x=>x.attacks.Length>0)){
                    var id=c.World.nodes.Keys.First();
                    if(c.World.nodes[id].level==0)continue;
                    for(int i=0;i<m.attacks.Length+2*(m.defenses.Length+1);i++){
                        var w=Json.Clone(c.World);
                        w.day=(i<m.attacks.Length?i:i-m.attacks.Length)+1;
                        var kind=i<m.attacks.Length?"Attack":i<m.attacks.Length+m.defenses.Length+1?"Escort":"Defense";
                        var test=gen.Build(w,id,w.nodes[id],m,kind,1,s.costs[1]);
                        for(int variant=0;variant<3;variant++){
                            var sample=Json.Clone(w);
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
                                    Assert(doc.GetProperty("title").GetString()!.Contains("Laserjagd Ultra")==(variant==2&&spin==2),"Ultra rotation");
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
                        Assert(!test.body.Contains("op_convoy")&&!test.body.Contains("\"truck\""),"no unverified truck routes");
                        foreach(var ev in Json.Parse<System.Text.Json.JsonElement>(test.body).GetProperty("changes").GetProperty("events").EnumerateArray()){
                            foreach(var action in ev.GetProperty("do").EnumerateArray()){
                                var verb=action[0].GetString();
                                Assert((verb!="mark"||terrain.beat=="deploy") && (verb!="objective" || action.GetArrayLength()==2 && action[1].ValueKind==System.Text.Json.JsonValueKind.String),
                                    "custom waypoint redirects native flight lead");
                            }
                            if(ev.GetProperty("when").TryGetProperty("enter",out _))
                                Assert(kind=="Defense" && ev.GetProperty("id").GetString()=="bonus","mandatory proximity check");
                        }
                        Console.WriteLine($"PASS native flight navigation {test.map_id} {test.kind}");
                        if(wall){
                            for(int tier=0;tier<3;tier++){
                                var line=gen.Build(w,id,w.nodes[id],m,kind,tier,s.costs[tier]);
                                var changes=Json.Parse<System.Text.Json.JsonElement>(line.body).GetProperty("changes");
                                var events=changes.GetProperty("events").EnumerateArray().ToDictionary(ev=>ev.GetProperty("id").GetString()!);
                                var hold=new[]{600,720,900}[tier];
                                var units=changes.GetProperty("place").GetProperty("add");
                                Assert(events.ContainsKey("fort_down")==units.TryGetProperty("guard_fort",out _) &&
                                    (tier!=2||events["fort_down"].GetProperty("when").GetProperty("loss").GetProperty("of").GetString()=="fort:op_guard_fort") &&
                                    (tier!=0||!events.ContainsKey("fort_in")),"tiered independent Fort relief");
                                Assert(changes.GetProperty("hold_s").GetInt32()==hold && line.seconds==hold &&
                                    events["hunt_in"].GetProperty("when").GetProperty("t").GetInt32()==hold/4 &&
                                    events["wall_in"].GetProperty("when").GetProperty("t").GetInt32()==hold*2/3 &&
                                    units.GetProperty("lookout").GetProperty("kind").GetString()=="laser" &&
                                    units.GetProperty("lookout").GetProperty("count").GetInt32()==tier+2 &&
                                    events["bonus"].GetProperty("after")[0].GetString()=="hunt_in" &&
                                    events["bonus"].GetProperty("when").GetProperty("loss").GetProperty("of").GetString()=="group:op_lookout" &&
                                    events["overrun"].GetProperty("do")[1][0].GetString()=="lose" &&
                                    !line.body.Contains("\"win\"")&&!line.body.Contains("\"op_convoy\""),"wall hold and hunt timing");
                                File.WriteAllText(StatePaths.Under(dir,$"wall-{tier}-{i}.json"),line.body);
                            }
                            Assert(test.kind=="Defense" && test.wall_delivery==(kind=="Escort") && test.seconds==720 &&
                                !test.body.Contains("\"win\"") && !test.body.Contains("\"kills\"") &&
                                test.body.Contains("group:op_lookout") && test.body.Contains("post:op_front") &&
                                (test.mbt==0||test.body.Contains("ally_spawn")),"timed wall defense");
                        }else if(kind=="Escort"){
                            var events=Json.Parse<System.Text.Json.JsonElement>(test.body).GetProperty("changes").GetProperty("events")
                                .EnumerateArray().ToDictionary(x=>x.GetProperty("id").GetString()!);
                            Assert(!test.body.Contains("\"enter\"")&&(terrain.beat=="deploy"||!test.body.Contains("\"mark\"")) &&
                                events["arrived"].GetProperty("when").GetProperty("kills").GetInt32()==180 &&
                                events["fallback"].GetProperty("when").GetProperty("t").GetInt32()==720 &&
                                events["salvaged"].GetProperty("when").GetProperty("kills").GetInt32()==90,"mobile resupply");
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
                Reject(()=>c.Accept("B",Json.Random(),start));
                Assert(Board(c.Accept("B",a.mission_id,start)).GetProperty("plans").EnumerateObject().Single().Value.GetProperty("body").GetString()==a.body,"shared mission");
                Reject(()=>c.Reserve("B",Pick(a),start));
                Reject(()=>c.Reserve("A",two,start));
                c.Reserve("A",one,start);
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
