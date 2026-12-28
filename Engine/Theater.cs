// A daily field picture derived from the authoritative graph. Never persist projected counts.
record Intelligence(int relay_control=50,int storm_penalty=1,int sortie_days=2,int radar_tsf=4,
    int warning_seconds=45,int ambush_seconds=35,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] int contact_limit=0);
record Contact(string upstream,bool connected,int confidence,string source,int until,int estimate,string formation);

sealed class Theater(Scenario rules,World world){
    readonly Dictionary<string,Contact> contacts=Survey(rules,world);
    public Contact this[string id]=>contacts[id];
    public bool Supplied(string id)=>rules.intelligence==null||contacts[id].connected;

    public static bool Operational(Node n)=>n.control>=40&&n.integrity>=50&&n.logistics>0;
    static bool Flight(Node n)=>n.facility=="airfield"&&Operational(n)&&n.aircraft>=3;
    public bool AirCover(string id)=>Supplied(id)&&world.nodes[id].beta<10000&&
        world.nodes[id].links.Append(id).Any(k=>Supplied(k)&&Flight(world.nodes[k]));

    static Dictionary<string,Contact> Survey(Scenario s,World w){
        Dictionary<string,Contact> result=[];
        if(s.intelligence is not {} cfg)return result;
        // Breadth first, with stable tie breaking. Contested terminals receive supplies
        // but cannot relay them. A captured node cannot pass traffic or receive reserves.
        var parent=new Dictionary<string,string>();
        var queue=new Queue<string>();
        if(w.nodes[s.@base].control>=40&&(w.nodes[s.@base].facility==null||w.nodes[s.@base].integrity>=50)){
            parent[s.@base]="";
            queue.Enqueue(s.@base);
        }
        while(queue.TryDequeue(out var from)){
            foreach(var to in w.nodes[from].links.Order(StringComparer.Ordinal)){
                var n=w.nodes[to];
                if(n.control<=0||!parent.TryAdd(to,from))continue;
                if(n.defending==null&&(n.facility==null||Operational(n))&&n.control>=cfg.relay_control)queue.Enqueue(to);
            }
        }
        foreach(var (id,n) in w.nodes){
            bool connected=parent.TryGetValue(id,out var upstream);
            bool post=connected&&n.control>=cfg.relay_control&&n.mbt>0;
            bool patrol=connected&&(s.npc_flights&&n.tsf>=cfg.radar_tsf||
                n.beta<10000&&n.links.Append(id).Any(k=>parent.ContainsKey(k)&&Flight(w.nodes[k])));
            if(connected&&n.infantry>=30&&n.control>=cfg.relay_control)post=true;
            bool adjacent=n.links.Any(k=>parent.ContainsKey(k)&&w.nodes[k].control>=cfg.relay_control&&
                (w.nodes[k].mbt>=10||s.npc_flights&&w.nodes[k].tsf>=cfg.radar_tsf));
            bool secure=post&&n.control>=75;
            int quality=patrol||secure?2:post||adjacent||n.mbt>0&&n.control>0?1:0;
            if(!secure&&w.day<=s.storm_days)quality=Math.Max(0,quality-cfg.storm_penalty);
            int until=w.recon_until.GetValueOrDefault(id);
            if(until>=w.day)quality=2;
            else if(n.links.Any(k=>w.recon_until.GetValueOrDefault(k)>=w.day)){
                adjacent=true;
                quality=Math.Max(1,quality);
            }
            string source=quality==0?"intelBlind":until>=w.day?"intelSortie":patrol?"intelPatrol":
                post?"intelPost":adjacent?"intelNeighbor":"intelField";
            int estimate=quality switch{2=>n.beta,1=>n.beta==0?0:Math.Max(1000,(n.beta+500)/1000*1000),_=>0};
            string formation=quality==0?"unknown":n.beta switch{
                >=30000=>"corps",>=10000=>"division",>=3000=>"brigade",>=2000=>"regiment",
                >=300=>"battalion",>=60=>"company",>0=>"platoon",_=>"clear"};
            result[id]=new(upstream??"",connected,quality,source,until,estimate,formation);
        }
        return result;
    }
    public object Nodes(){
        if(rules.intelligence==null)return world.nodes.ToDictionary(x=>x.Key,x=>{
            var n=x.Value;
            return new{n.name,n.map_id,n.icon,n.control,n.weight,n.objective,n.opened_day,n.pos,n.links,
                n.mbt,n.mlrs,n.tsf,n.ammo,n.support,personnel=n.Personnel,n.beta,n.level,formations=Formations.At(rules,x.Key,n)};
        });
        return world.nodes.ToDictionary(x=>x.Key,x=>{
            var n=x.Value;
            var recon=contacts[x.Key];
            return new{n.name,n.map_id,n.icon,n.control,n.weight,n.objective,n.opened_day,n.pos,n.links,
                n.mbt,n.mlrs,n.tsf,n.ammo,n.support,personnel=n.Personnel,n.infantry,n.aircraft,n.logistics,n.facility,n.integrity,n.defending,formations=Formations.At(rules,x.Key,n),air_cover=AirCover(x.Key),beta=recon.estimate,level=recon.confidence>0?n.level:2,recon};
        });
    }
    public Scenario PublicRules(){
        if(rules.intelligence==null)return rules;
        var copy=Json.Clone(rules);
        foreach(var n in copy.nodes.Values)n.beta=0;
        copy.enemy_waves=[];
        return copy;
    }
    public bool Visible(Move m)=>rules.intelligence==null||m.beta==0||
        contacts.TryGetValue(m.from,out var origin)&&origin.confidence==2;
    public Front? PublicFront(Front? f){
        if(f==null||rules.intelligence==null)return f;
        var copy=Json.Clone(f);
        copy.moves.RemoveAll(m=>!Visible(m));
        if(contacts[rules.beach].confidence<2)copy.wave=0;
        return copy;
    }
    public Plan Brief(Plan p){
        if(rules.intelligence==null||contacts[p.node].confidence==2)return p;
        return p with{beta=0,level=contacts[p.node].confidence==0?0:p.level};
    }
    public static Report Debrief(Report r){
        // Results disclose credited casualties, not the enemy order of battle.
        var before=Json.Clone(r.before);
        var after=Json.Clone(r.after);
        before.beta=after.beta=0;
        return r with{before=before,after=after};
    }
}
