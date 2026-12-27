static class Checks {
    static void Assert(bool ok,string context){if(!ok)throw new Exception(context);}
    static void Reject(Action act){try{act();}catch(InvalidOperationException){return;}throw new Exception("Should reject");}
    static void TestGraph(string dir,Config cfg,Scenario original,Dictionary<string,Terrain> maps,Dictionary<string,string> lang,DateTimeOffset start){
        if(original.detachments.Count==0)return;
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
    public static void Run(string root,Dictionary<string,Terrain> maps,Dictionary<string,string> lang){
        foreach(string path in Directory.GetFiles(Path.Combine(root,"scenarios"),"*.json")){
            var s=Json.Load<Scenario>(path);
            var cfg=new Config(Path.GetFileNameWithoutExtension(path),10);
            string dir=Path.Combine(Environment.GetEnvironmentVariable("UF_STATE")??Path.GetTempPath(),"checks-"+Json.Random());
            var start=DateTimeOffset.UtcNow;
            TestGraph(dir+"-graph",cfg,s,maps,lang,start);
            using(var c=new Campaign(dir,cfg,s,maps,lang,start)){
                var offers=c.Offers.Values.ToArray();
                Assert(offers.Length>=2,"opening");
                foreach(var p in offers)File.WriteAllText(Path.Combine(dir,p.title+".json"),p.body);
                var gen=new Generator(s,maps,lang,new byte[32]);
                var remnant=Json.Clone(c.World);
                foreach(var sector in remnant.nodes.Values)sector.beta=999;
                Assert(gen.Orders(remnant).Count==0,"small remnants");
                foreach(var m in maps.Values.Where(x=>x.attacks.Length>0)){
                    var id=c.World.nodes.Keys.First();
                    if(c.World.nodes[id].level==0)continue;
                    for(int i=0;i<m.attacks.Length+2;i++){
                        var w=Json.Clone(c.World);
                        w.day=i+1;
                        var kind=i<m.attacks.Length?"Attack":i==m.attacks.Length?"Escort":"Defense";
                        var test=gen.Build(w,id,w.nodes[id],m,kind,1,s.costs[1]);
                        Assert(!test.body.Contains("open_")&&test.body.Contains("\"salvaged\""),"native objectives");
                        var director=new Director(s);
                        var recovery=new Result(test.mission_id,test.file_hash,"check",true,0,0,pyrrhic:true,bonus:true,setback:true);
                        Reject(()=>director.Settle(w,test,recovery with{win=false}));
                        var full=director.Settle(Json.Clone(w),test,recovery with{pyrrhic=false});
                        var partial=director.Settle(w,test,recovery);
                        Assert(partial.pyrrhic&&partial.bonus&&partial.setback&&partial.ammo==-test.cost&&
                               partial.after.control<=full.after.control,"fallback and delivery");
                        File.WriteAllText(Path.Combine(dir,$"sample-{m.id}-{i}.json"),test.body);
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
                    follower.GetProperty("plans").EnumerateObject().Single().Value.GetProperty("body").GetString()==a.body,"shared mission");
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
