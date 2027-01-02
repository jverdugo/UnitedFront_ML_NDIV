using System.Security.Cryptography;
using System.Text;

sealed partial class Generator(Scenario s, Dictionary<string,Terrain> catalog, Dictionary<string,string> text, byte[] key,string locale="en",Config? settings=null) {
    readonly Dictionary<string,Terrain> maps=settings?.surface_operations==true?SurfaceCatalog(catalog):catalog;
    internal Dictionary<string,Terrain> Catalog=>maps;
    static Dictionary<string,Terrain> SurfaceCatalog(Dictionary<string,Terrain> source){
        var result=new Dictionary<string,Terrain>(source);
        var inland=source["basin"];
        result["basin"]=inland with{attacks=[..inland.attacks,"city_lab","hive"],defenses=[..inland.defenses,"city_lab"]};
        foreach(var zone in new[]{"city_lab","hive"}){
            int z=zone=="hive"?5500:0;
            var map=new Terrain(zone,"open_"+zone,zone,"deploy",[0,z],[0,z-450],[],[]);
            if(GroundSurvey.For(map)?.axes is not {Length:>=2})throw new InvalidDataException("Missing surface survey for "+zone);
            result.Add(zone,map);
        }
        return result;
    }
    // Mission Kit flight_start in NDIV 0.8.1. The friendly formation center
    // can be several kilometres from the pilot's native launch.
    internal static int[] NativeStart(Terrain m)=>m.@base switch{
        "open_asagiri"=>[-7600,1600],"ashfall_city"=>[0,3000],
        "line_cull" or "open_sakaigawa"=>[2700,-900],"open_coast"=>[-5600,3100],
        "open_dustbowl"=>[-400,9200],"open_kunihara"=>[-1120,8700],
        "hive_landing_horde"=>[0,11700],"sado_island"=>[-35,3350],
        "seawall"=>[7140,-13125],"open_takane"=>[-1200,8000],"open_kitayama"=>[-250,3900],
        "open_city_lab"=>[0,5000],"open_hive"=>[0,9000],_=>m.allies
    };
    const int LaserBuffer=3000,ScreenDelay=60,HeavyDelay=90;
    readonly Config missions=settings??new Config("",10);
    internal static bool ReaverWave(decimal pressure,decimal roll)=>roll<pressure;
    public string ServerId=>Sign("UnitedFront/issuer/v1")[..32];
    string Sign(string data)=>Json.Hex(HMACSHA256.HashData(key,Encoding.UTF8.GetBytes(data)));
    string T(string id,params int[] values){
        var str=text[id];
        foreach(int v in values){int i=str.IndexOf("%d",StringComparison.Ordinal); if(i<0) throw new InvalidDataException(id);str=str.Remove(i,2).Insert(i,v.ToString());}
        return str;
    }
    // Finalize the variant before hashing the file shared by the lobby.
    internal Plan Dispatch(Plan offer,string campaign,string pilotKey,int serial,int step,SurveyUse[]? history=null,bool metalCloud=false){
        const int space=90_000_000;
        if(serial<1||serial>space)throw new InvalidOperationException("Mission seed space exhausted");
        // A permutation of the eight-digit range. The stride is coprime to 90M.
        long offset=Convert.ToUInt32(Sign("seed/"+campaign)[..8],16);
        int seed=10_000_000+(int)((offset+serial*15_485_863L)%space);
        var signature=Sign(Json.Encode(new{campaign,pilotKey,offer.file_hash,seed,nonce=Json.Random()}));
        // The visible title prefix also contains the entire unique seed.
        string id=signature[..4]+seed.ToString("x8")+signature[4..24];
        string title=offer.title[..^12]+id[..12];
        var op=System.Text.Json.Nodes.JsonNode.Parse(offer.body)!.AsObject();
        op["seed"]=seed;
        op["title"]=title;
        op["_uf"]!["mission"]=id;
        if(metalCloud&&maps[offer.map_id].@base=="black_marrow")throw new InvalidOperationException("No surface artillery");
        if(maps[offer.map_id].@base=="black_marrow"){
            op["changes"]!["time_of_day"]=new[]{"dawn","day","dusk","night"}[seed%4];
            op["changes"]!["weather"]=new[]{"clear","overcast","rain","fog"}[seed/4%4];
        }else{
            ApplyVariant(op,offer,seed,step,pilotKey,history??[]);
            if(metalCloud){
                if(!missions.artillery_support||!MetalEligible(offer,Json.Parse<System.Text.Json.JsonElement>(op["changes"]!.ToJsonString())))
                    throw new InvalidOperationException("Metal Cloud requires allied artillery and a Laser screen");
                // Native story cues are host-only. Operation events carry the
                // shared radio announcement without unsupported kit actions.
                op["_uf"]!["metal_cloud"]=true;
                var events=op["changes"]!["events"]!.AsArray();
                events.Add(System.Text.Json.JsonSerializer.SerializeToNode(new{id="uf_metal_notice",when=new{t=80},
                    @do=new object[][]{["packsay","Rei",T("metalNotice")]}}));
            }
            MissionCapacity.CheckDispatch(op,offer);
        }
        var body=op.ToJsonString();
        return offer with{seed=seed,title=title,mission_id=id,body=body,file_hash=Json.Digest(body)};
    }
    internal static bool MetalEligible(Plan p,System.Text.Json.JsonElement changes)=>
        p.guns>0&&changes.TryGetProperty("place",out var place)&&place.TryGetProperty("add",out var add)&&
        add.EnumerateObject().Any(x=>x.Value.GetProperty("kind").GetString() is "laser" or "heavy"||
            x.Value.TryGetProperty("beta",out var beta)&&beta.GetString()=="fort_laser");

    public Dictionary<string,Plan> Orders(World w,string? stream=null){
        Dictionary<string,Plan> offers=[];
        if(w.phase!="active")return offers;
        var picture=new Theater(s,w);
        var last=stream!=null && w.nodes.Values.All(n=>n.beta<1000) ? w.nodes.OrderByDescending(pair=>pair.Value.beta).First().Key : null;
        var eligible=w.nodes.Where(x=>x.Value.beta>=10&&(x.Value.beta>=1000||x.Key==last)&&
            (stream!=null||!w.discarded.Contains(x.Key)&&!w.played.Contains(x.Key))).ToArray();
        var ranks=w.command==null?null:Ranks(w,picture,eligible.Select(x=>x.Key));
        foreach(var (id,n) in eligible){
            int threat=picture.Threat(id);
            int level=ranks?[id]??n.level;
            // Strategic urgency uses the location and control, never the combat grade.
            int p=n.defending!=null||n.control<=20||n.weight==3&&n.control<55?2:n.control<40||n.weight>=2?1:0;
            bool counterattack=n.control<=0||threat==3&&n.control>=50;
            bool resupply=threat==2||w.stock.ammo<2*s.costs[p]||threat==1&&w.day%3==0;
            string kind=stream!=null&&w.stock.ammo<s.costs[p]?"Escort":counterattack?"Attack":resupply?"Escort":threat>=3?"Defense":"Attack";
            kind=w.command?.Mission(id,n)??kind;
            if(!picture.Supplied(id)&&n.control>0)kind="Escort";
            int cost=kind=="Escort"?Math.Min(4,s.costs[p]):s.costs[p];
            if(w.stock.ammo<cost&&stream==null){
                if(s.intelligence==null&&w.command==null)continue;
                kind="Escort";cost=Math.Min(4,cost);
            }
            if(ranks!=null&&n.control<50&&level<=2&&n.defending==null&&w.stock.ammo>=Math.Min(4,s.costs[p])){
                kind="Attack";cost=Math.Min(4,s.costs[p]);
            }
            if(n.defending!=null)kind="Defense";
            cost=Math.Min(w.stock.ammo,cost);
            offers[id]=Build(w,id,n,maps[n.map_id],kind,p,cost,stream,picture,level);
        }
        // Preserve the ordinary board unless it lacks a way to renew coverage.
        if(w.command is {} logistics&&(logistics.convoys==0||logistics.Remaining(w.day)<=3)&&
           !offers.Values.Any(p=>p.kind=="Escort"||p.wall_delivery)){
            var target=offers.Values.Where(p=>w.nodes[p.node].defending==null)
                .OrderByDescending(p=>w.nodes[p.node].control>=50||p.level>=3)
                .ThenByDescending(p=>w.nodes[p.node].control>0).ThenBy(p=>logistics.sectors[p.node].Ready(w.nodes[p.node]))
                .FirstOrDefault();
            if(target!=null){
                var node=w.nodes[target.node];
                offers[target.node]=Build(w,target.node,node,maps[node.map_id],"Escort",target.priority,
                    Math.Min(w.stock.ammo,Math.Min(4,s.costs[target.priority])),stream,picture,target.level);
            }
        }
        return offers;
    }
    internal Plan Build(World w,string id,Node n,Terrain m,string kind,int priority,int cost,string? stream=null,Theater? picture=null,int? tactical=null){
        picture??=new Theater(s,w);
        int level=tactical??(w.command==null?n.level:Ranks(w,picture,[id])[id]);
        bool connected=picture.Supplied(id);
        int confidence=s.intelligence==null?2:picture[id].confidence;
        int seed=82000000+w.day*(s.intelligence==null?32:64)+w.nodes.Keys.ToList().IndexOf(id);
        bool escort=kind=="Escort",attack=kind=="Attack";
        int rotation=w.day-1+w.nodes.Keys.ToList().IndexOf(id);
        if(stream!=null){
            var variant=Sign(Json.Encode(new{stream,w.campaign,w.day,id}));
            seed=10000000+Convert.ToInt32(variant[..7],16)%90000000;
            rotation=seed;
        }
        int cycle=rotation/(attack?m.attacks.Length:m.defenses.Length+1);
        if(attack)m=maps[m.attacks[rotation%m.attacks.Length]];
        else if(m.defenses.Length>0&&rotation%(m.defenses.Length+1)>0)
            m=maps[m.defenses[rotation%(m.defenses.Length+1)-1]];
        bool behind=w.command!=null&&attack&&n.control<50&&level<=2;
        if(behind&&m.beat!="deploy"){
            var alternative=maps[n.map_id].attacks.Select(k=>maps[k]).FirstOrDefault(x=>x.beat=="deploy"&&x.@base!="black_marrow");
            if(alternative!=null)m=alternative;
        }
        if(m.@base=="black_marrow")return Marrow(w,id,n,m,priority,cost,seed,cycle,stream,level);
        bool wall=m.@base=="seawall";
        bool wallDelivery=wall && escort;
        if(wall){kind="Defense";escort=false;}
        var chart=GroundSurvey.For(m);
        var rank=new[]{"C","B","A","S"}[level-1];
        int intensity=Math.Min(2,level-1);
        var depot=w.command?.sectors[id];
        bool freight=s.nodes[s.@base].facility==null||n.logistics>0;
        int tanks,guns,npc;
        SupportIssue? issue=null;
        if(depot!=null){
            int reserveAmmo;
            (tanks,guns,npc,issue,reserveAmmo)=Support(w,id,picture,cost);
            cost+=reserveAmmo;
        }else{
            tanks=Math.Min(4,n.mbt);
            guns=missions.artillery_support&&connected&&freight?Math.Min(n.mlrs,Math.Clamp((w.stock.ammo-cost)/3,0,2)):0;
            cost+=3*guns;
            npc=connected&&s.npc_flights&&n.tsf>=2&&w.stock.ammo>=cost+s.flight?Math.Min(s.flight,n.tsf):0;
            cost+=npc;
        }
        bool defense=!attack&&!escort;
        int seconds=w.command!=null&&level==3?840:intensity switch { 0=>600, 1=>720, 2=>900, _=>throw new ArgumentOutOfRangeException(nameof(intensity)) };
        bool scripted=m.beat=="deploy";
        bool reconRun=behind&&scripted&&level==1&&chart?.axes is {Length:>0};
        bool raid=behind&&scripted&&!reconRun;
        bool laserRaid=!behind&&attack&&scripted&&(cycle%2==0||depot?.enemy.GetValueOrDefault("laser")>=8)&&m.zone is "sakaigawa" or "coast" or "kitayama";

        if(scripted&&chart==null)throw new InvalidDataException("Missing battle area "+m.zone);
        int quota=w.command!=null&&level==3?210:120+60*intensity;
        // Only deploy templates have every wave controlled by this operation.
        bool early_clear=missions.early_clear&&scripted&&!reconRun;
        int[][]? exfil=missions.exfiltration&&scripted&&chart?.exfil is {Length:>0}?chart.exfil:null;
        var grade=scripted?"B":rank;
        var a=m.allies;
        bool west=m.zone=="sakaigawa";
        int face=west?270:0;
        int[] Offset(int x,int z)=>west?[a[0]-z,a[1]+x]:[a[0]+x,a[1]-z];
        int[] Site(string role,int x,int z)=>chart?.sites[role].at??Offset(x,z);
        // Only repeat the formation and orders actually driven in this base operation.
        var lane=chart?.Approach(m.@base,tanks,rotation);
        var line=chart?.Fallback(rotation);
        var drop=line?.supply.points[^1]??chart?.sites["front"].at??a;
        object Armor(){
            if(lane!=null)return new{kind="ally",type="mbt",count=tanks,at=lane.at,from=lane.from,orders="hold",face,reserve=true};
            return new{kind="ally",type="mbt",count=tanks,at=Site("armor",-180,wall?190:45),orders="hold",face,reserve=true};
        }
        var axis=chart?.axes is {Length:>0} axes?axes[cycle%axes.Length]:null;
        int launch=axis==null?0:(cycle%3+(chart!.axes!.Length%3==0?cycle/chart.axes.Length:0))%3;
        var place=new Dictionary<string,object>();

        // Leaving start absent preserves the native pad, hangar or carrier.
        if(launch!=0)place["insertion"]=new{kind="start",at=axis!.start,face};
        var events=new List<object>();
        void Event(string label,object when,params object[][] actions)=>
            events.Add(new{id=label,when,@do=actions});
        object Loss(string of,int pct)=>new{loss=new{of,pct}};
        object Time(int t)=>new{reached=wall?"town_hold":m.beat,t};
        Event("contact",Time(1),[ "say",attack?"cp_op_move_objective":"cp_op_hold_line" ]);
        void After(string id,string parent,object when,params object[][] actions)=>
            events.Add(new{id,after=new[]{parent},when,@do=actions});
        // Hive Beach already gates the carrier flight on its native beach, trench and gate.
        bool advance=axis!=null&&m.@base!="hive_landing_horde";
        bool rearHold=advance&&!wall&&!escort&&(defense||scripted);
        bool es=locale=="es";
        string[] Finish(params string[] parents)=>advance?[..parents,"wp3"]:parents;
        if(advance){
            int[][] path=[axis!.screen,axis.ridge,axis.gate];
            object[] Mark(int i)=>["mark",path[i],$"WP {i+1}/3",400];
            After("route","contact",new{t=1},Mark(0),["say","cp_op_move_objective"]);
            for(int i=0;i<3;i++){
                object[] next=i==2?["unmark"]:Mark(i+1);
                // cp_op_success orders an immediate return to base. WP3 only
                // completes navigation and may precede the combat objectives.
                object[] cue=i==2?["packsay","HQ",es?"WP 3/3. Sigue la misión hasta la extracción.":"WP 3/3 reached. Continue until extraction."]:
                    ["say","cp_op_move_objective"];
                After("wp"+(i+1),i==0?"route":"wp"+i,new{enter=new{who="flight",at=path[i],r=400}},next,cue);
            }
        }
        void Complete(string label,string parent,int kills,params object[][] actions)=>
            events.Add(new{id=label,after=Finish(parent),when=new{kills},@do=actions});
        object Radio(string label,int[] pos)=>$"{T(label)}  [{pos[0]}, {pos[1]}]";
        int[] rear=line?.post??Site("rear",0,-1250),front=Site("front",0,180),relay=Site("relay",-620,-100);
        int[] target=attack?Site("cluster",1050,600):Site("scout",760,-100);
        place["rear"]=new{kind="fcp",at=rear,face};
        if(!wall&&!escort&&line!=null&&n.infantry>=400)
            for(int i=0;i<2;i++)place["picket"+i]=new{kind="defence",prefab="pillbox",at=line.flanks[i],facing=face};
        if(n.infantry>=100&&!attack)
            place["garrison"]=new{kind="defence",prefab="pillbox",at=Site("garrison",210,180),facing=face};
        if(n.defending!=null)Event("site",Time(6),["packsay","HQ",Radio("postHold",front)+" / "+n.name]);
        if(!escort)place["front"]=new{kind="fcp",at=front,face};
        // Ground supply paths inform drop coordinates only. No truck movement gates success.
        if(escort){
            string route=advance?"WP 1-3 / ":"";
            Event("guide",Time(2),["objective",route+T("corridor",quota,seconds/60)]);
            int side=rotation%2==0?1:-1;
            place["raiders"]=new{kind="herd",count=65+30*intensity,at=Offset(side*1250,-850),
                mix="light",orders="advance",route=new[]{drop},reserve=true};
            After("intercept","guide",new{t=8},["release","op_raiders"],["urgent","cp_op_flank"]);
            // Keep the existing telemetry event for a completed delivery.
            After("delivery_window","guide",new{t=seconds-10},["say","cp_op_supply_inbound"]);
            // NDIV takes the first ending. Once cargo is lost, a late WP3 can
            // satisfy both quotas. Resolve recovery first so telemetry sees salvaged.
            events.Add(new{id="fallback",after=new[]{"guide"},when=new{t=seconds},
                show=locale=="es"?"ENTREGA":"DELIVERY",
                @do=new[]{new[]{"objective",route+T("salvageRoute",quota/2)}}});
            After("regroup","fallback",new{t=0},["supply_drop"]);
            Complete("salvaged","regroup",quota/2,["win"]);
            Complete("arrived","delivery_window",quota,["supply_drop",drop,3],["say","cp_op_supply_inbound"],["win"]);
            events.Add(new{id="cutoff",after=new[]{"regroup"},when=new{t=75},
                show=locale=="es"?"RETIRADA":"EXTRACTION",@do=new[]{new[]{"lose"}}});
        }
        int[]? wallNest=null;
        if(wall){
            // Seawall's timed mode disables physical breaches. Protect a real destructible post.
            Event("primary",Time(3),["objective",T("wallHold",seconds/60)],["packsay","HQ",Radio("postHold",front)]);
            Event("overrun",Loss("post:op_front",100),["urgent","cp_op_objective_lost"],["lose"]);
            bool fort=intensity==2 || (intensity==1 && rotation%2==0);
            int side=rotation%4<2?-1:1;
            int[] hunt=Offset(side*1200,fort?1200:1550);
            // Independent Fort and Laser rewards. Neither objective ends the hold.
            wallNest=hunt;
            Guard(hunt,seconds/4);
            place["lookout"]=new{kind="laser",at=hunt,count=2+intensity,asleep=true};
            if(fort){
                place["guard_fort"]=new{kind="fort",at=Offset(side*950,940),count=1,awake=true,reserve=true};
                Event("fort_in",Time(seconds/4-15),["raise","op_guard_fort"],["packsay","HQ",T("wallFort")]);
                After("fort_down","fort_in",Loss("fort:op_guard_fort",100),
                    ["supply_drop",relay,2],["packsay","HQ",Radio("wallSupplied",relay)]);
            }
            Event("hunt_in",Time(seconds/4),["wake","op_lookout"],
                ["packsay","HQ",$"{Radio("wallLaser",hunt)} / {T(tanks>0?"wallArmor":"wallSupply")}"]);
            var reward=new List<object[]>{new object[]{"supply_drop",front,3}};
            if(tanks>0){
                place["armor"]=Armor();
                reward.Add(["ally_spawn","op_armor"]);
            }
            if(guns>0)reward.Add(["barrage","op_rockets",Offset(0,1300),180,30]);
            reward.Add(["packsay","HQ",T(tanks>0?"wallReinforced":"wallSupplied")]);
            After("bonus","hunt_in",Loss("group:op_lookout",100),reward.ToArray());
            // A late attack on the land side keeps the post relevant even with the sea wall intact.
            place["infiltrators"]=new{kind="herd",count=45+25*intensity,at=Offset(-side*1850,150),
                mix="light",orders="advance",route=new[]{front},reserve=true};
            Event("wall_in",Time(seconds*2/3),["release","op_infiltrators"],["urgent","cp_op_flank"],
                ["packsay","HQ",Radio("wallAlarm",front)]);
        }else{
            if(tanks>0)
                place["armor"]=Armor();

            // Opportunity. Keep native navigation intact while the pilot chooses a diversion.
            if(escort)Event("brief",Time(16),["packsay","HQ",T("escortBonus",quota/2)]);
            else Event("brief",Time(10),["packsay","HQ",$"{Radio(attack?"hunt":"scout",target)} / {T("reward")}"]);
            if(attack)
                place["cluster"]=new{kind="herd",count=30+15*intensity,at=target,mix="mixed",spread=.5,orders="hold",reserve=true};
            else if(!escort)place["lookout"]=new{kind="defence",prefab="pillbox",at=target,facing=face};
            if(attack)Event("cluster_in",Time(30),["release","op_cluster"]);
            var bonus=new List<object[]>{new object[]{"supply_drop"},new object[]{"say","cp_op_supply_inbound"}};
            if(tanks>0)bonus.Add(["ally_spawn","op_armor"]);
            if(guns>0)bonus.Add(["barrage","op_rockets",Offset(-850,1550),180,30]);
            After("bonus",attack?"cluster_in":"brief",attack?Loss("group:op_cluster",100):
                escort?new{kills=quota/2}:new{enter=new{who="flight",at=target,r=260}},bonus.ToArray());

        }
        // Risk. Only the loss of the protected asset releases this reserve herd.
        place["relay"]=new{kind="defence",prefab="command",at=relay,facing=face};
        place["counter"]=new{kind="herd",count=65+35*intensity,at=Offset(-2100,1650),
            mix="heavy",orders="advance",route=new[]{a},reserve=true};
        Event("risk",Time(20),["packsay","HQ",$"{Radio("screen",relay)} / {T("warning")}"]);
        After("setback","risk",Loss("post:op_relay",100),
            ["release","op_counter"],["packsay","HQ",T("counter")]);

        // Recovery credit must never terminate the operation on its own.
        if(!wall&&!escort){
            Event("primary",Time(3),["packsay","HQ",Radio("postHold",front)]);
            if(rearHold)
                After("fallback","contact",Loss("post:op_front",100),
                    ["obj_add","rear_hold"],["packsay","HQ",Radio("secure",rear)],["urgent","cp_op_objective_lost"]);
            else After("fallback","contact",Loss("post:op_front",100),
                ["objective",Radio("secure",rear)],["urgent","cp_op_objective_lost"]);
            place["pursuit"]=new{kind="herd",count=45+30*intensity,at=Offset(1150,-400),
                mix="light",orders="advance",route=new[]{rear},reserve=true};
            After("overrun","fallback",Loss("post:op_rear",100),["lose"]);
            // Only text and radio. A positional objective redirects the AI flight leader.
            After("regroup","fallback",new{t=0},["supply_drop",rear,2],["release","op_pursuit"]);
            string previous="regroup";
            for(int leg=1;leg<=3;leg++){
                string check=leg==3?"salvaged":"hold"+leg;
                object[] action=["supply_drop",rear,1];
                object[] call=["packsay","HQ",$"{T("rear")} {leg}/3  [{rear[0]}, {rear[1]}]"];
                if(rearHold){
                    object[][] steps=leg==3?[call,action,["obj_done","rear_hold"]]:[call,action];
                    events.Add(new{id=check,after=new[]{previous},when=new{t=60},show=$"{T("rear")} {leg}/3",@do=steps});
                }else After(check,previous,new{t=60},call,action);
                previous=check;
            }
        }
        if(guns>0)place["rockets"]=new{kind="ally",type="mlrs",count=guns,at=Site("guns",120,-450),orders="hold",face};
        for(int i=1;i<=tanks;i++)Event("kya"+i,Loss("ally:op_armor",100*i/tanks),["packsay","HQ",$"MBT  -{i}/{tanks}"]);
        for(int i=1;i<=guns;i++)Event("ufgun"+i,Loss("ally:op_rockets",100*i/guns),["packsay","HQ",$"MLRS  -{i}/{guns}"]);
        if(npc>0)place["support"]=new{kind="flight",at=Site("support",-185,-105),count=npc,face,orders=attack||escort?"escort":"hold"};
        int cap=320+120*level;
        var pattern=SHA256.HashData(Encoding.UTF8.GetBytes(Json.Encode(new{seed,m.zone,kind,rank})));
        int[] flankGate=axis?.screen??Site("cluster",1100,800);
        int[] bastion=axis?.gate??front;
        // Keep the fortified group together and offset away from the insertion point.
        int outward=bastion[0]<(axis?.start??a)[0]?-1:1;

        // Big BETA can only wake by proximity. Timed herd releases provide the moving waves.
        var rng=new Random(System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(pattern.AsSpan(4)));
        var objectives=attack?new[]{axis?.screen??relay,axis?.ridge??target,axis?.gate??front}:
            escort?new[]{axis?.screen??target,relay,drop}:new[]{front,relay,Site("garrison",210,180)};
        decimal roll=rng.Next(10000)/100m;
        bool hunters=ReaverWave(w.reaver_pressure,roll);
        // Independent of the encounter roll and the rank draw. Preserve the original
        // even/odd split at 50% so default campaigns keep their existing routes.
        var routes=new Random(System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(pattern.AsSpan(16)));
        bool cull=hunters && !behind && scripted && attack && !laserRaid && routes.Next(10000)<missions.reaver_cull_percent*100;
        bool split=cull && (pattern[0]%2*5000+routes.Next(5000))<missions.reaver_pincer_percent*100;
        int contactRadius=missions.reaver_radius;
        string task=reconRun?"reconRun":raid?"strikeRaid":"";
        string template=reconRun?"Recon":raid?"Raid":split?"Reaver Pincer":cull?"Reaver Sweep":laserRaid?"Laserjagd":kind;
        // Select separated contact sites outside the initial wake radius.
        int[] insertion=launch==0?NativeStart(m):axis!.start;
        static double Distance(int[] x,int[] y)=>Math.Pow(x[0]-y[0],2)+Math.Pow(x[1]-y[1],2);
        bool NearLaunch(int[] at)=>Distance(at,insertion)<LaserBuffer*LaserBuffer;
        int[][] candidates=[..objectives,flankGate,bastion,relay,target,front,Site("scout",760,-100),Site("cluster",1100,800),Site("garrison",210,180)];
        var contacts=new List<int[]>();
        int[] Contact(int[] preferred,int dx,int dz){
            // On Seawall the outer ridges reach the shoreline. Keep offset
            // contacts inland of the surveyed -9500 gate before testing spacing.
            var choices=candidates.Prepend(preferred).Select(p=>new[]{p[0]+dx,wall?Math.Max(-9500,p[1]+dz):p[1]+dz});
            double Clearance(int[] p)=>contacts.Append(insertion).Min(q=>Distance(p,q));
            return choices.FirstOrDefault(p=>Clearance(p)>=1500*1500)??choices.MaxBy(Clearance)!;
        }
        int big=0;
        int[] Big(string beta,int[] origin,int dx,int dz,bool fixedSite=false){
            int[] at=[origin[0]+dx,origin[1]+dz];
            if(!fixedSite)at=Contact(origin,dx,dz);
            contacts.Add(at);
            string name="elite"+(++big);
            place[name]=new{kind="big",beta,at,asleep=beta!="artillery"};
            // NDIV 0.8.1 exposes Fort-Laser deaths through the fort target.
            // This is a field drop only, independent of the campaign bonus.
            if(beta=="fort_laser")
                Event("laser_fort_down",Loss("fort:op_"+name,100),["supply_drop"],["say","cp_op_supply_inbound"]);
            return at;
        }
        int[][] approaches=[flankGate,axis?.ridge??Site("scout",760,-100),axis?.gate??Site("cluster",1100,800)];
        rng.Shuffle(approaches.AsSpan());
        int specialSide=rng.Next(2)==0?-1:1;
        var sites=new LaserSites(m,chart,insertion);
        bool hive=m.@base=="hive_landing_horde";
        bool top=rank=="S";
        // Only sign a strike where all anti-air groups can be named and counted.
        bool strike=(depot==null||depot.fuel-(issue?.source==id?issue.fuel:0)>=3)&&missions.airstrikes&&!cull&&(scripted||m.@base is "seawall" or "line_cull")&&picture.AirCover(id)&&w.stock.ammo>=cost+3;
        if(strike)cost+=3;
        int nativeHeavies=hive?2:0;
        int heavyBudget=top?2+pattern[6]%2:0;
        int[] nest=axis?.ridge??Site("cluster",1100,800);
        if(m.@base=="line_cull" && chart?.axes is {Length:>0} ridges){
            var outside=ridges.Where(r=>Math.Abs(r.ridge[1])>=4000&&LaserSites.ClearOfLine(r.ridge)).ToArray();
            if(outside.Length>0)nest=outside[rotation%outside.Length].ridge;
        }
        if(laserRaid)foreach(var pos in objectives)sites.Reserve(pos);
        else if(!cull)sites.Reserve(wallNest??nest);
        var roster=Specials(rank,rng,missions,depot?.enemy);
        int remaining=12-(hunters?4:0)-roster.Length;
        if(roster.Contains("tunneler"))Big("tunneler",approaches[1],0,0);
        if(roster.Contains("artillery")){
            // Site a lateral battery behind the nearest screen, within shell range.
            var anchor=approaches.Where(p=>Distance(p,insertion)>=1500*1500)
                .OrderBy(p=>Distance(p,insertion)).FirstOrDefault()??bastion;
            double length=Math.Max(1,Math.Sqrt(Distance(anchor,insertion)));
            double x=(anchor[0]-insertion[0])/length,z=(anchor[1]-insertion[1])/length;
            int groupsOfGuns=rng.Next(2,4);
            remaining-=groupsOfGuns-1;
            for(int i=0;i<groupsOfGuns;i++){
                int lateral=(2*i-groupsOfGuns+1)*160;
                int[] pos=Big("artillery",anchor,(int)(x*420-z*lateral),(int)(z*420+x*lateral),true);
                sites.Reserve(pos);
                bool delay=NearLaunch(pos);
                place["gun_guard"+i]=new{kind="herd",at=pos,count=32,lasers=strike?0:2,mix="heavy",orders="hold",reserve=delay&&!strike};
                if(strike)place["gun_screen"+i]=new{kind="laser",at=pos,count=2,asleep=delay};
                if(delay){
                    string screenName=(strike?"gun_screen":"gun_guard")+i;
                    Event(screenName+"_in",Time(ScreenDelay),[strike?"wake":"release","op_"+screenName]);
                }
            }
        }
        string LaserCall(int[] at,bool heavy){
            string alert=locale=="es"?(heavy?"Láser pesado":"Batería láser protegida"):(heavy?"Heavy Laser":"Guarded Laser battery");
            return $"{alert}  [{at[0]}, {at[1]}]";
        }
        int fortHeavies=0;
        if(roster.Contains("fort_laser")){
            var pos=Big("fort_laser",sites.Flank(bastion,LaserBuffer)??sites.Flank(bastion)??bastion,0,0,true);
            place["fort_guard"]=new{kind="herd",at=pos,count=60,mix="light",orders="hold"};
            place["fort_screen"]=new{kind="laser",at=pos,count=8,asleep=NearLaunch(pos)};
            if(NearLaunch(pos))Event("fort_screen_in",Time(ScreenDelay),["wake","op_fort_screen"]);
            // Hive Beach already fields two mandatory Heavy Lasers.
            fortHeavies=top&&hive?1:2;
            for(int i=0;i<fortHeavies;i++){
                string name="fort_heavy"+i;
                place[name]=new{kind="heavy",at=new[]{pos[0]+(2*i-1)*110,pos[1]},reserve=true};
                Event(name+"_in",top&&hive?new{reached="hh_heavy_done",t=15}:Time(top?seconds*(i+1)/4+30:HeavyDelay+45*i),
                    ["raise","op_"+name],["packsay","HQ",LaserCall(pos,true)]);
            }
        }
        if(hunters){
            int[] ambush=approaches[rng.Next(1,3)];
            for(int i=0;i<4;i++){
                int leg=split && i<2?1:2;
                int[] pos=Big("reaver",cull?objectives[leg]:ambush,(i*2-3)*65,210*specialSide);
                if(!cull)continue;
                int reveal=12+leg*seconds/3;
                Event("track"+i,Time(reveal),["packsay","HQ",$"R{i+1} [{pos[0]}, {pos[1]}]"]);
                After("contact"+i,"track"+i,new{enter=new{who="flight",at=pos,r=contactRadius}},["say","cp_op_move_objective"]);
            }
            if(cull)events.Add(new{id="intercepted",after=new[]{"contact0","contact1","contact2","contact3"},
                when=new{t=0},@do=new object[][]{["packsay","HQ",T("cullContact",quota,seconds/60)]}});
        }
        string[] strains=["spitter","aberrant_alpha","aberrant_brute"];
        int slot=0;
        for(int i=0;i<strains.Length;i++){
            if(!roster.Contains(strains[i]))continue;
            int packs=1;
            if(i!=0&&remaining>0&&rng.Next(2)==1){packs++;remaining--;}
            for(int j=0;j<packs;j++){
                int phase=slot++%3;
                int[] pos=Big(strains[i],approaches[phase],specialSide*(j==0?-1:1)*rng.Next(240,520),rng.Next(-310,311));
                if(i==0)continue;
                string tag="pack"+i+j;
                place[tag]=new{kind="herd",at=pos,count=i==1?rng.Next(30,51):rng.Next(20,46),
                    mix=i==1?"light":"heavy",orders="advance",route=new[]{front},reserve=true};
                int arrival=phase*seconds/3+rng.Next(45,91)+(slot>3?90:0);
                Event(tag+"_in",Time(arrival),["release","op_"+tag]);
            }
        }
        // NDIV checks max_total BEFORE adding a wave, including native awake herds.
        // Keep 100 BETA slots for close combat near pilots. Scripted reserve releases are independent.
        int Threshold(int size)=>Math.Max(1,cap-100-big-size);
        int SectorSize(int leg)=>defense
            ?(wall?72:92)+intensity*22+(leg==1?-16:leg==2?24:0)
            :(scripted||m.@base is "ashfall_city" or "sado_island"?110:85)+intensity*24+leg*12;
        // Background sets yield to the largest sector wave and two Tunneler
        // batches. Never pause or restart the sector clocks for an optional foe.
        int reserve=roster.Contains("tunneler")?SectorSize(2)+40:0;
        int BackgroundThreshold(int size)=>Math.Max(1,Threshold(size)-reserve);
        int screenSize=100+30*intensity, flankSize=80+25*intensity;
        int flankAt=60+rotation%3*10;
        if(s.intelligence is {} intel){
            if(confidence==0)flankAt=Math.Max(30,flankAt-intel.ambush_seconds);
            else {
                int warning=confidence==2?intel.warning_seconds:Math.Max(3,intel.warning_seconds/3);
                Event("recon_warning",Time(Math.Max(4,flankAt-warning)),["say","cp_op_flank"]);
            }
            // A reserve herd emerging behind the line represents a tunnel breakout.
            if((w.command==null||level>=3)&&(n.beta>=10000||n.opened_day>0)){
                int[] breach=Offset(rotation%2==0?950:-950,-680);
                place["tunnel"]=new{kind="herd",count=35+20*intensity,at=breach,mix="light",
                    orders="advance",route=new[]{a},reserve=true};
                int emergence=flankAt+(confidence==2?90:confidence==1?45:10);
                if(confidence==2)Event("seismic",Time(emergence-30),["packsay","HQ",Radio("hunt",breach)]);
                Event("emerge",Time(emergence),["release","op_tunnel"],["urgent","cp_op_flank"]);
            }
        }
        // Alternate screened Laser formations with plain heavy pushes. All pilots share the roll.
        place["flank_gate"]=new{kind="spawn",at=flankGate,pace="flank"};
        place["screen_gate"]=new{kind="spawn",at=flankGate,pace="vanguard"};
        // Anchor the last flank about 90 s before extraction, leaving travel time.
        int span=seconds-flankAt-90;
        int maxGap=(defense?new[]{135,100,80}:new[]{150,110,90})[intensity];
        int groups=1+(span+maxGap-1)/maxGap;
        int interval=span/(groups-1);
        var screen=new{label="VANGUARD",start=false,size=screenSize,mix="heavy",
            first=0,every=interval,waves=groups,max_alive=320,max_total=BackgroundThreshold(screenSize),toward="flight",speed=28};
        int parity=pattern[0]%2;
        int flankLasers=cull||strike?0:2+intensity;
        var flank=new{label=flankLasers==0?"FLANK":"LASER ESCORT",start=false,size=flankSize,mix="mixed",lasers=flankLasers,
            first=Math.Max(8+parity*interval,flankLasers>0?ScreenDelay-flankAt:0),every=2*interval,waves=(groups+1-parity)/2,max_alive=300,max_total=BackgroundThreshold(flankSize+flankLasers),toward="flight",speed=24};
        Event("flank_on",Time(flankAt),["waves","vanguard","on"],["waves","flank","on"],["urgent","cp_op_flank"]);
        Event("supply",Time((escort?120:330)+(connected&&freight?0:90)+Math.Min(60,(line?.supply.metres??0)/40)),["supply_drop",drop,1],["say","cp_op_supply_inbound"]);
        // Three changing fronts. Never take control of a native flight's navigation.
        if(laserRaid){
            // Each site activates on its own clock even if the previous site was missed.
            for(int i=0;i<3;i++){
                var pos=objectives[i];
                string suffix=i==1?"":(i+1).ToString();
                string battery="battery"+suffix, guard="bodyguard"+suffix;
                int wake=i==0&&NearLaunch(pos)?ScreenDelay:10+i*seconds/3;
                place[guard]=new{kind="herd",count=60+30*intensity,at=pos,mix="heavy",orders="hold",reserve=true};
                place[battery]=new{kind="laser",count=intensity+2,at=pos,asleep=true};
                Event("guard"+suffix+"_in",Time(wake-8),["release","op_"+guard]);
                Event(battery+"_in",Time(wake),["wake","op_"+battery],["packsay","HQ",Radio("huntBattery",pos)]);
                After(battery+"_down",battery+"_in",Loss("group:op_"+battery,100),
                    ["supply_drop",pos,2],["packsay","HQ",T("huntDone",i+1)]);
            }
            var gate=objectives[2];
            place["heavy"]=new{kind="heavy",at=new[]{gate[0]+110*outward,gate[1]},reserve=true};
            Event("heavy_in",Time(10+2*seconds/3),["raise","op_heavy"],["packsay","HQ",T("huntHeavy")]);
            After("heavy_down","heavy_in",Loss("heavy:op_heavy",100),["say","cp_op_obj_done"]);
        }else if(!wall && !cull){
            // Track only this operation's battery, never roaming Lasers or a native nest.
            Guard(nest,seconds/3+10);
            place["battery"]=new{kind="laser",count=intensity+2,at=nest,asleep=true};
            Event("battery_in",Time(seconds/3+10),["wake","op_battery"],
                ["packsay","HQ",Radio("optionalLaser",nest)]);
            After("battery_down","battery_in",Loss("group:op_battery",100),
                ["supply_drop",nest,2],["say","cp_op_supply_inbound"]);
        }
        // Three phases share one Heavy Laser budget, including objective units.
        int extra=heavyBudget-nativeHeavies-fortHeavies-(laserRaid?1:0);
        if(axis!=null){
            int[][] legs=[axis.screen,axis.ridge,axis.gate];
            foreach(int leg in new[]{0,2,1}){
                bool existing=laserRaid||leg==1&&!cull;
                bool reinforce=top&&extra>0&&!(laserRaid&&leg==2)&&(!hive||leg==2);
                if(!existing&&!reinforce&&(leg==1||intensity==0||leg==0&&intensity<2))continue;
                int wake=laserRaid?10+leg*seconds/3:leg==1?(wall?seconds/4:seconds/3+10):leg==0?ScreenDelay:leg*seconds/3+55;
                int[]? pos=existing?(laserRaid?legs[leg]:wallNest??nest):sites.Flank(legs[leg]);
                if(pos==null)continue;
                if(!existing){
                    string pod="pod"+leg,guard="cover"+leg;
                    place[guard]=new{kind="herd",at=pos,count=28+10*intensity,mix="heavy",orders="hold",reserve=true};
                    place[pod]=new{kind="laser",at=pos,count=2,asleep=true};
                    Event(guard+"_in",Time(wake-12),["release","op_"+guard]);
                    Event(pod+"_in",Time(wake),["wake","op_"+pod],["packsay","HQ",LaserCall(pos,false)]);
                }
                if(!reinforce)continue;
                string name="sentinel"+leg;
                place[name]=new{kind="heavy",at=new[]{pos[0]+(pos[0]<insertion[0]?-110:110),pos[1]},reserve=true};
                Event(name+"_in",Time(Math.Max(HeavyDelay,wake+18)),["raise","op_"+name],["packsay","HQ",LaserCall(pos,true)]);
                extra--;
            }
        }
        // The fixed side objective has a local guard even if the roaming screen is delayed.
        void Guard(int[] at,int wake){
            place["bodyguard"]=new{kind="herd",count=60+30*intensity,at,mix="heavy",orders="hold",reserve=true};
            Event("guard_in",Time(wake-8),["release","op_bodyguard"]);
        }
        var sets=new Dictionary<string,object>{{"flank",flank},{"vanguard",screen}};
        for(int leg=0;leg<3;leg++){
            string name="sector"+leg;
            int[] point=objectives[leg];
            int[] origin=leg switch{0=>axis?.gate??Site("cluster",1100,800),1=>axis?.ridge??Offset(-1400,1400),_=>axis?.screen??Offset(1550,1000)};
            if(origin.SequenceEqual(point))origin=Site("cluster",1050,600);
            place[name]=new{kind="spawn",at=origin,pace=name};
            int gap=new[]{30,22,17}[intensity]-2*leg;
            int size=SectorSize(leg);
            // Opening screen, lighter centre while the pilot hunts, then a short heavy push.
            // The wall has its own waves and a land-side release, so send smaller groups.
            if(defense){
                int[] cadence=[24,30,19];
                gap=cadence[leg]-intensity*4;
            }
            // Leave time to destroy the last push before the original timer expires.
            int phaseWindow=seconds/3-(leg==2?12:1)-((early_clear||exfil!=null)&&leg==2?75:0);
            // Give the last push a persistent group ID for the bomber action.
            bool finalPush=strike&&leg==2;
            if(finalPush){
                place["push"]=new{kind="herd",count=size,at=origin,mix="heavy",orders="advance",route=new[]{point},reserve=true};
                Event("push_in",Time(3*seconds/4),["release","op_push"],["urgent","cp_op_flank"]);
            }
            sets[name]=new{label="SECTOR "+(leg+1),start=false,size,
                mix=leg==2?"heavy":leg==1?"mixed":"light",first=0,every=gap,waves=(phaseWindow+gap-1)/gap-(finalPush?1:0),
                max_alive=(defense&&leg!=2?2:3)*size,max_total=Threshold(size),toward=point,speed=26+intensity*3};
            string order=$"{leg+1}/3  {T(attack?"hunt":escort?"corridorPoint":leg==1?"screen":"postHold")}  [{point[0]}, {point[1]}]";
            var actions=new List<object[]>{new object[]{"waves",name,"on"},new object[]{"packsay","HQ",order}};
            if(leg>0)Event("retire"+leg,Time(11+leg*seconds/3),["waves","sector"+(leg-1),"off"]);
            if(scripted){

                // A native objective list hides single objective text. Keep phase orders on radio.
                object[] Order(string words)=>rearHold?["packsay","HQ",words]:["objective",words];
                if(cull)actions.Add(Order(T("cullOrder").Replace("900",contactRadius.ToString())));
                else if(laserRaid)actions.Add(Order(leg==2?T("huntExit",intensity+2):T("huntTarget",leg+1,intensity+2)));
                else if(reconRun)actions.Add(Order(locale=="es"?
                    "Reconoce los tres puntos y sobrevive 10 min":"Scout all three waypoints and survive 10 min"));
                else if(raid)actions.Add(Order(locale=="es"?
                    $"Destruye el grupo marcado por HQ y elimina {quota} BETA en {seconds/60} min":
                    $"Destroy the HQ target group and kill {quota} BETA in {seconds/60} min"));
                else if(attack)actions.Add(Order(T("sweep",quota,seconds/60)));
                else if(defense&&!rearHold)actions.Add(Order(T("sectorHold",seconds/60)));
            }
            Event("phase"+leg,Time(12+leg*seconds/3),actions.ToArray());
            if(leg>0)Event("cache"+leg,Time(20+leg*seconds/3),["supply_drop",point,1]);
        }
        // A late post loss must suspend both relief and forced withdrawal until
        // the three checks finish. WP3 stays outside this gate so a missed
        // waypoint can never prevent withdrawal. Overrun remains immediate.
        object ready=rearHold?new{objectives="done"}:new{t=0};
        void EndClock(string id){
            object[][] actions=rearHold?[["say","cp_op_hold_line"],["obj_done","rotation"]]:[["say","cp_op_hold_line"]];
            string label=(advance?"WP 1-3 / ":"")+(es?"RESISTE":"HOLD");
            events.Add(new{id,when=Time(seconds),show=label,@do=actions});
        }
        if(scripted&&attack){
            EndClock("extract");
            if(laserRaid){
                Event("hunt_brief",Time(4),["packsay","HQ",T("huntStart",seconds/60,quota)]);
                events.Add(new{id="hunt_complete",after=new[]{"battery1_down","battery_down","battery3_down","heavy_down","phase2"},
                    when=new{t=0},@do=new object[][]{["packsay","HQ",T("huntClear")],["say","cp_op_hold_line"]}});
                events.Add(new{id="hunt_extract",after=Finish("hunt_complete","extract"),when=ready,@do=new[]{new[]{"win"}}});
                After("hunt_fallback","extract",new{t=1},["packsay","HQ",T("huntFallback",quota)]);
            }
            events.Add(new{id="rear_extract",after=Finish("salvaged","extract"),when=new{t=0},@do=new[]{new[]{"win"}}});
            if(reconRun)events.Add(new{id="recon_complete",after=Finish("extract"),when=ready,@do=new[]{new[]{"win"}}});
            else if(rearHold)events.Add(new{id="clearance",after=raid?Finish("bonus","extract"):Finish("extract"),
                when=new{kills=quota,objectives="done"},show=es?"BAJAS DEL VUELO":"FLIGHT KILLS",@do=new[]{new[]{"win"}}});
            else Complete("clearance","extract",quota,["win"]);
        }
        if(defense&&advance){
            EndClock("rotation_end");
            events.Add(new{id="relieved",after=Finish("rotation_end"),when=ready,@do=new[]{new[]{"win"}}});
        }
        if(scripted&&attack||defense&&advance){
            object timeout=rearHold?new{t=90,objectives="done"}:new{t=90};
            events.Add(new{id="withdraw",after=new[]{attack?"extract":"rotation_end"},when=timeout,
                show=(advance?"WP 1-3 / ":"")+(es?"RETIRADA":"WITHDRAWAL"),@do=new[]{new[]{"lose"}}});
        }
        if(guns>0)After("arty_call","bonus",new{t=0},["say","cp_op_artillery"]);
        if(strike)AirObjective(place,events,locale=="es");
        // Budget the optional pair last so it never displaces allied groups or their triggers.
        // Standard wave sets allow four Lasers. A one-shot reserve herd can carry a larger group.
        // Choose an interior, normally Laser-free slot. Leave at least one plain flank.
        var slots=Enumerable.Range(1,groups-2).Where(i=>i%2!=parity).ToArray();
        if(MissionCapacity.FitsOffer(place.Count+2,events.Count+2)&&!cull && !strike && slots.Length>0&&groups-flank.waves>=2&&pattern[1]*100<256*(10+10*intensity)){
            int at=flankAt+interval*slots[pattern[2]%slots.Length]+8;
            var route=new[]{front};
            place["spearhead"]=new{kind="herd",at=flankGate,count=80+25*intensity,lasers=6+pattern[3]%3,
                mix="mixed",orders="advance",route,reserve=true};
            place["rearguard"]=new{kind="herd",at=flankGate,count=90+30*intensity,mix="heavy",
                orders="advance",route,reserve=true};
            Event("spearhead_in",Time(at),["release","op_spearhead"],["say","cp_op_more_coming"]);
            After("rearguard_in","spearhead_in",new{t=10},["release","op_rearguard"]);
        }
        if(!MissionCapacity.FitsOffer(place.Count,events.Count))
            throw new InvalidDataException("Mission exceeds the friendly reinforcement reserve on "+m.id);
        var changes=new Dictionary<string,object>{
            ["place"]=new{add=place},["events"]=events,["director"]=new{sets},
            ["active_cap"]=cap,["weather"]=new[]{"overcast","rain","clear","dusk","fog"}[rotation%5],
            ["wave_size"]=Math.Round(.6+.2*level,2),["wave_gap"]=Math.Round(1.3-.15*level,2)
        };
        if(rearHold){
            // Mark only the timed hold done at the bell. The route marker and
            // combat conditions are independent and can still be outstanding.
            string hold=defense?T("sectorHold",seconds/60):(es?"SOBREVIVE ":"SURVIVE ")+seconds/60+" MIN";
            changes["objectives"]=new{win="events",list=new object[]{
                new{id="rotation",words=hold},
                new{id="rear_hold",words=es?"PROTEGE EL PUESTO TRASERO 3 MIN":"HOLD REAR POST FOR 3 MIN",start=false}
            }};
        }
        if(launch==2)changes["insertion"]="orbital";
        if(!scripted){
            foreach(var (unit,share) in s.mix)changes["wave_"+unit]=share;
            if(s.intelligence!=null){
                // Keep the four supported wave shares normalized. Specialists use native switches.
                var heavy=w.command!=null?level>=3:n.beta>=10000;
                string strain=heavy?"destroyer":"warrior";
                double shift=Math.Min(s.mix["tank"],Math.Min(.6-s.mix[strain],heavy ? .08 : .04));
                changes["wave_tank"]=s.mix["tank"]-shift;
                changes["wave_"+strain]=s.mix[strain]+shift;
                if(w.day<=s.storm_days)changes["weather"]=rotation%2==0?"rain":"fog";
            }
            if(!attack){
                if(advance)changes["no_end"]=true;
                else changes["hold_s"]=seconds+(escort?90:0);
                changes["endless"]=true;
                if(wall){
                    changes["breach"]=false;
                    // Avoid multiplying native pressure twice.
                    changes["wave_size"]=new[]{.75,.9,1.05}[intensity];
                    changes["wave_gap"]=new[]{1.2,1.05,.95}[intensity];
                }
                if(m.@base is "line_cull" or "seawall"){
                    changes["lasers"]=!strike;
                    changes["heavy_lasers"]=!strike&&!top&&s.intelligence!=null&&(w.command!=null?level>=3:n.beta>=10000);
                    changes["forts"]=intensity==2;
                }
            }
        }else{
            changes.Remove("wave_size");
            changes.Remove("wave_gap");
        }

        var signature=Json.Encode(new{w.campaign,w.deadline,w.day,id,priority,cost,seed,kind,m,changes});
        if(issue!=null)signature+=Json.Encode(issue);
        var uid=Sign(stream==null?signature:stream+"|"+signature)[..32];
        var title=$"UnitedFront P{3-priority} {n.name} {template} {uid[..12]}";
        if(cull&&title.Length>60)title=$"UnitedFront P{3-priority} {id} {template} {uid[..12]}";
        var body=Json.Encode(new{format="ndiv.variant.1",title,seed,m.@base,m.zone,grade,changes,
            _uf=new{rank,task,quota,early_clear,exfil,server_id=ServerId,war_id=w.campaign,expires_at=w.deadline.ToUnixTimeMilliseconds(),campaign=w.campaign,mission=uid,issuer="united-front-service",node=id,day=w.day}});
        return new(id,kind,level,priority,cost,guns,npc,tanks,n.beta,groups,seconds,seed,w.turn,title,uid,Json.Digest(body),body,m.id,w.day,w.deadline.ToUnixTimeMilliseconds(),cap,wallDelivery,cull,issue);
    }
}
