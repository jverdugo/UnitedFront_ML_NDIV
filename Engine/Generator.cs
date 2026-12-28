using System.Security.Cryptography;
using System.Text;

sealed class Generator(Scenario s, Dictionary<string,Terrain> maps, Dictionary<string,string> text, byte[] key) {
    public string ServerId=>Sign("UnitedFront/issuer/v1")[..32];
    string Sign(string data)=>Json.Hex(HMACSHA256.HashData(key,Encoding.UTF8.GetBytes(data)));
    string T(string id,params int[] values){
        var str=text[id];
        foreach(int v in values){int i=str.IndexOf("%d",StringComparison.Ordinal); if(i<0) throw new InvalidDataException(id);str=str.Remove(i,2).Insert(i,v.ToString());}
        return str;
    }
    public Dictionary<string,Plan> Orders(World w,string? stream=null){
        Dictionary<string,Plan> offers=[];
        if(w.phase!="active")return offers;
        var picture=new Theater(s,w);
        foreach(var (id,n) in w.nodes){
            // Smaller remnants are resolved by the daily sector battle.
            if(n.beta<1000||stream==null&&(w.discarded.Contains(id)||w.played.Contains(id)))continue;
            int p=n.defending!=null||n.level==4||n.weight==3&&n.control<55?2:n.level>=3||n.weight>=2?1:0;
            bool counterattack=n.control<=0||n.level==3&&n.control>=50;
            bool resupply=n.level==2||w.stock.ammo<2*s.costs[p]||n.level==1&&w.day%3==0;
            string kind=stream!=null&&w.stock.ammo<s.costs[p]?"Escort":counterattack?"Attack":resupply?"Escort":n.level>=3?"Defense":"Attack";
            if(!picture.Supplied(id)&&n.control>0)kind="Escort";
            int cost=kind=="Escort"?Math.Min(4,s.costs[p]):s.costs[p];
            if(w.stock.ammo<cost&&stream==null){
                if(s.intelligence==null)continue;
                kind="Escort";cost=Math.Min(4,cost);
            }
            if(n.defending!=null)kind="Defense";
            cost=Math.Min(w.stock.ammo,cost);
            offers[id]=Build(w,id,n,maps[n.map_id],kind,p,cost,stream,picture);
        }
        return offers;
    }
    internal Plan Build(World w,string id,Node n,Terrain m,string kind,int priority,int cost,string? stream=null,Theater? picture=null){
        picture??=new Theater(s,w);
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
        if(attack)m=maps[m.attacks[rotation%m.attacks.Length]];
        else if(m.defenses.Length>0&&rotation%(m.defenses.Length+1)>0)
            m=maps[m.defenses[rotation%(m.defenses.Length+1)-1]];
        bool wall=m.@base=="seawall";
        bool wallDelivery=wall && escort;
        if(wall){kind="Defense";escort=false;}
        int tanks=Math.Min(n.mbt,8-priority*2);
        bool freight=s.nodes[s.@base].facility==null||n.logistics>0;
        int guns=connected&&freight?Math.Min(n.mlrs,Math.Clamp((w.stock.ammo-cost)/3,0,2)):0;
        cost+=3*guns;
        int npc=connected&&s.npc_flights&&n.tsf>=2&&w.stock.ammo>=cost+s.flight?Math.Min(s.flight,n.tsf):0;
        cost+=npc;
        bool strike=(attack||escort)&&picture.AirCover(id)&&w.stock.ammo>=cost+3;
        if(strike)cost+=3;
        int seconds=attack?0:escort?600:600+300*priority;
        int quota=120+60*priority;
        var grade=new[]{"C","B","A","S"}[n.level-1];
        var a=m.allies;
        bool west=m.zone=="sakaigawa";
        int face=west?270:0;
        int[] Offset(int x,int z)=>west?[a[0]-z,a[1]+x]:[a[0]+x,a[1]-z];
        var place=new Dictionary<string,object>();
        var events=new List<object>();
        void Event(string label,object when,params object[][] actions)=>
            events.Add(new{id=label,when,@do=actions});
        object Loss(string of,int pct)=>new{loss=new{of,pct}};
        object Time(int t)=>new{reached=wall?"town_hold":m.beat,t};
        Event("contact",Time(1),[ "say",attack?"cp_op_move_objective":"cp_op_hold_line" ]);
        void After(string id,string parent,object when,params object[][] actions)=>
            events.Add(new{id,after=new[]{parent},when,@do=actions});
        object Radio(string label,int[] pos)=>$"{T(label)}  [{pos[0]}, {pos[1]}]";
        int[] rear=Offset(0,-1250),front=Offset(0,180),relay=Offset(-620,-100);
        int[] target=attack?Offset(1050,600):Offset(760,-100);
        place["rear"]=new{kind="fcp",at=rear,face};
        if(n.infantry>=100&&!attack)
            place["garrison"]=new{kind="defence",prefab="pillbox",at=Offset(210,180),facing=face};
        if(strike)Event("air_support",Time(40),["bombers",attack?"op_cluster":"op_raiders",15]);
        if(n.defending!=null)Event("site",Time(6),["packsay","HQ",Radio("postHold",front)+" / "+n.name]);
        if(!escort)place["front"]=new{kind="fcp",at=front,face};
        // Terrain is not available to the director. Screen an off-map delivery with the flight.
        if(escort){
            Event("guide",Time(2),["objective",T("corridor",quota)]);
            int side=rotation%2==0?1:-1;
            place["raiders"]=new{kind="herd",count=65+30*priority,at=Offset(side*1250,-850),
                mix="light",orders="advance",route=new[]{a},reserve=true};
            After("intercept","guide",new{t=8},["release","op_raiders"],["urgent","cp_op_flank"]);
            // Keep the existing telemetry event for a completed delivery.
            After("arrived","guide",new{kills=quota},["supply_drop",a,3],["say","cp_op_supply_inbound"],["win"]);
        }
        if(wall){
            // Seawall's timed mode disables physical breaches. Protect a real destructible post.
            Event("primary",Time(3),["objective",T("wallHold",seconds/60)],["packsay","HQ",Radio("postHold",front)]);
            Event("overrun",Loss("post:op_front",100),["urgent","cp_op_objective_lost"],["lose"]);
            bool fort=rotation%2==0;
            int side=rotation%4<2?-1:1;
            int[] hunt=Offset(side*1200,fort?1200:1550);
            // The Mission Kit exposes group losses for Laser-class, not individual Fort-class.
            place["lookout"]=new{kind="laser",at=hunt,count=2+priority,asleep=true};
            if(fort){
                place["guard_fort"]=new{kind="fort",at=Offset(side*950,940),count=1,awake=true,reserve=true};
                Event("fort_in",Time(seconds/4-15),["raise","op_guard_fort"],["packsay","HQ",T("wallFort")]);
            }
            Event("hunt_in",Time(seconds/4),["wake","op_lookout"],
                ["packsay","HQ",$"{Radio("wallLaser",hunt)} / {T(tanks>0?"wallArmor":"wallSupply")}"]);
            var reward=new List<object[]>{new object[]{"supply_drop",front,3}};
            if(tanks>0){
                place["armor"]=new{kind="ally",type="mbt",count=tanks,at=Offset(-180,190),orders="hold",face,reserve=true};
                reward.Add(["ally_spawn","op_armor"]);
            }
            if(guns>0)reward.Add(["barrage","op_rockets",Offset(0,1300),180,30]);
            reward.Add(["packsay","HQ",T(tanks>0?"wallReinforced":"wallSupplied")]);
            After("bonus","hunt_in",Loss("group:op_lookout",100),reward.ToArray());
            // A late attack on the land side keeps the post relevant even with the sea wall intact.
            place["infiltrators"]=new{kind="herd",count=45+25*priority,at=Offset(-side*1850,150),
                mix="light",orders="advance",route=new[]{front},reserve=true};
            Event("wall_in",Time(seconds*2/3),["release","op_infiltrators"],["urgent","cp_op_flank"],
                ["packsay","HQ",Radio("wallAlarm",front)]);
        }else{
            if(tanks>0)
                place["armor"]=new{kind="ally",type="mbt",count=tanks,at=Offset(-180,45),from=Offset(-300,-1300),orders=attack?"advance":"hold",face,reserve=true};

            // Opportunity. Keep native navigation intact while the pilot chooses a diversion.
            if(escort)Event("brief",Time(16),["packsay","HQ",T("escortBonus",quota/2)]);
            else Event("brief",Time(10),["packsay","HQ",$"{Radio(attack?"hunt":"scout",target)} / {T("reward")}"]);
            if(attack)
                place["cluster"]=new{kind="herd",count=30+15*priority,at=target,mix="mixed",spread=.5,orders="hold",reserve=true};
            else if(!escort)place["lookout"]=new{kind="defence",prefab="pillbox",at=target,facing=face};
            if(attack)Event("cluster_in",Time(30),["release","op_cluster"]);
            var bonus=new List<object[]>{new object[]{"supply_drop"},new object[]{"say","cp_op_supply_inbound"}};
            if(tanks>0)bonus.Add(["ally_spawn","op_armor"]);
            if(guns>0)bonus.Add(["barrage","op_rockets",Offset(-850,1550),180,30]);
            After("bonus",attack?"cluster_in":"brief",attack?Loss("group:op_cluster",100):
                escort?new{kills=quota/2}:new{enter=new{who="player",at=target,r=260}},bonus.ToArray());

        }
        // Risk. Only the loss of the protected asset releases this reserve herd.
        place["relay"]=new{kind="defence",prefab="command",at=relay,facing=face};
        place["counter"]=new{kind="herd",count=65+35*priority,at=Offset(-2100,1650),
            mix="heavy",orders="advance",route=new[]{a},reserve=true};
        Event("risk",Time(20),["packsay","HQ",$"{Radio("screen",relay)} / {T("warning")}"]);
        After("setback","risk",Loss("post:op_relay",100),
            ["release","op_counter"],["packsay","HQ",T("counter")]);

        // Only non-wall missions can end early through recovery.
        if(!wall && escort){
            // The full target ends the sortie immediately. At six minutes salvage half the target.
            After("fallback","guide",new{t=360},["objective",T("salvageRoute",quota/2)]);
            After("regroup","fallback",new{t=0},["supply_drop"]);
            After("salvaged","regroup",new{kills=quota/2},["win"]);
        }else if(!wall){
            Event("primary",Time(3),["packsay","HQ",Radio("postHold",front)]);
            After("fallback","contact",Loss("post:op_front",100),
                ["objective",Radio("secure",rear)],["urgent","cp_op_objective_lost"]);
            place["pursuit"]=new{kind="herd",count=45+30*priority,at=Offset(1150,-400),
                mix="light",orders="advance",route=new[]{rear},reserve=true};
            After("overrun","fallback",Loss("post:op_rear",100),["lose"]);
            // Only text and radio. A positional objective redirects the AI flight leader.
            After("regroup","fallback",new{t=0},["supply_drop",rear,2],["release","op_pursuit"]);
            string previous="regroup";
            for(int leg=1;leg<=3;leg++){
                string check=leg==3?"salvaged":"hold"+leg;
                object[] action=leg==3?["win"]:["supply_drop",rear,1];
                After(check,previous,new{t=60},["packsay","HQ",$"{T("rear")} {leg}/3  [{rear[0]}, {rear[1]}]"],action);
                previous=check;
            }
        }
        if(guns>0)place["rockets"]=new{kind="ally",type="mlrs",count=guns,at=Offset(120,-450),orders="hold",face};
        for(int i=1;i<=tanks;i++)Event("kya"+i,Loss("ally:op_armor",100*i/tanks),["packsay","HQ",$"MBT  -{i}/{tanks}"]);
        for(int i=1;i<=guns;i++)Event("ufgun"+i,Loss("ally:op_rockets",100*i/guns),["packsay","HQ",$"MLRS  -{i}/{guns}"]);
        if(npc>0)place["support"]=new{kind="flight",at=Offset(-185,-105),count=npc,face,orders=attack||escort?"escort":"hold"};
        int groups=2+priority,cap=320+120*n.level;
        place["flank_gate"]=new{kind="spawn",at=Offset(rotation%2==0?-3200:3200,1900),pace="flank"};
        var flank=new{label="FLANK",start=false,size=60*n.level,mix=priority==2?"heavy":"light",first=0,every=75,waves=groups,max_alive=cap,toward=a,speed=15};
        int flankAt=escort?55+rotation%3*10:240+rotation%3*45;
        if(s.intelligence is {} intel){
            if(confidence==0)flankAt=Math.Max(30,flankAt-intel.ambush_seconds);
            else {
                int warning=confidence==2?intel.warning_seconds:Math.Max(3,intel.warning_seconds/3);
                Event("recon_warning",Time(Math.Max(4,flankAt-warning)),["say","cp_op_flank"]);
            }
            // A reserve herd emerging behind the line represents a tunnel breakout.
            if(n.beta>=10000||n.opened_day>0){
                int[] breach=Offset(rotation%2==0?950:-950,-680);
                place["tunnel"]=new{kind="herd",count=35+20*priority,at=breach,mix="light",
                    orders="advance",route=new[]{a},reserve=true};
                int emergence=flankAt+(confidence==2?90:confidence==1?45:10);
                if(confidence==2)Event("seismic",Time(emergence-30),["packsay","HQ",Radio("hunt",breach)]);
                Event("emerge",Time(emergence),["release","op_tunnel"],["urgent","cp_op_flank"]);
            }
        }
        Event("flank_on",Time(flankAt),["waves","flank","on"],["urgent","cp_op_flank"]);
        Event("supply",Time((escort?120:330)+(connected&&freight?0:90)),["supply_drop"],["say","cp_op_supply_inbound"]);
        var changes=new Dictionary<string,object>{
            ["place"]=new{add=place},["events"]=events,["director"]=new{sets=new{flank}},
            ["active_cap"]=cap,["weather"]=new[]{"overcast","rain","clear","dusk","fog"}[rotation%5],
            ["wave_size"]=Math.Round(.6+.2*n.level,2),["wave_gap"]=Math.Round(1.3-.15*n.level,2)
        };
        foreach(var (unit,share) in s.mix)changes["wave_"+unit]=share;
        if(s.intelligence!=null){
            // Keep the four supported wave shares normalized. Specialists use native switches.
            var heavy=n.beta>=10000;
            string strain=heavy?"destroyer":"warrior";
            double shift=Math.Min(s.mix["tank"],Math.Min(.6-s.mix[strain],heavy ? .08 : .04));
            changes["wave_tank"]=s.mix["tank"]-shift;
            changes["wave_"+strain]=s.mix[strain]+shift;
            if(w.day<=s.storm_days)changes["weather"]=rotation%2==0?"rain":"fog";
        }
        if(!attack){
            changes["hold_s"]=seconds;
            changes["endless"]=true;
            if(m.@base=="seawall")changes["breach"]=false;
            if(m.@base is "line_cull" or "seawall"){
                changes["lasers"]=n.level>=2;
                changes["heavy_lasers"]=n.level>=4||s.intelligence!=null&&n.beta>=10000;
                changes["forts"]=priority==2;
            }
        }
        var signature=Json.Encode(new{w.campaign,w.deadline,w.day,id,priority,cost,seed,kind,m,changes});
        var uid=Sign(stream==null?signature:stream+"|"+signature)[..32];
        var title=$"UnitedFront P{3-priority} {n.name} {kind} {uid[..12]}";
        var body=Json.Encode(new{format="ndiv.variant.1",title,seed,m.@base,m.zone,grade,changes,
            _uf=new{server_id=ServerId,war_id=w.campaign,expires_at=w.deadline.ToUnixTimeMilliseconds(),campaign=w.campaign,mission=uid,issuer="united-front-service",node=id,day=w.day}});
        return new(id,kind,n.level,priority,cost,guns,npc,tanks,n.beta,groups,seconds,seed,w.turn,title,uid,Json.Digest(body),body,m.id,w.day,w.deadline.ToUnixTimeMilliseconds(),cap,wallDelivery);
    }
}
