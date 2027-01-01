record SupplyOrder(string node,string reward,int quantity,int success=0,int failure=0,string kind="aircraft",string grade="C",int gun_points=0,long? ticket=null){
    public bool experimental=>kind is "aircraft" or "resupply" &&
        reward is "t94p3" or "su30t4" or "su57_022" or "xfj01" or "yf23" or "su47e";
    public int step=>kind=="upgrade"?25:experimental?5:grade switch{
        "C"=>50,"B"=>25,"A"=>15,"S"=>10,_=>0
    };
    // Keep earned progress when loading a four-unit preview order.
    public SupplyOrder Balance(){
        if(kind is not ("aircraft" or "resupply"))return this;
        int batch=experimental?1:grade switch{"C"=>12,"B"=>8,"A"=>4,"S"=>2,_=>throw new InvalidDataException("Unknown TSF grade")};
        return this with{quantity=batch};
    }
}
record Requisition(string model,string[]? wings=null,string[]? guns=null,bool emergency=false);
record Allocation(Dictionary<int,string> seats,int percent,long objective,Dictionary<int,string[]>? weapons=null,int[]? loaners=null,int? order_percent=null,Dictionary<int,string[]>? npc_wings=null){
    public Allocation PersonalWing()=>this with{percent=Fleet.PersonalWingRate,order_percent=Fleet.PersonalWingRate};
}
class Fleet {
    public const string Starter="f4";
    public const string StarterGun="type87v3";
    public static bool Empty(Dictionary<string,int> available)=>!available.Values.Any(count=>count>0);
    public Dictionary<string,int> stock=[];
    public Dictionary<string,int> guns=[];
    public List<string> upgrades=[];
    public List<SupplyOrder> orders=[];
    public List<SupplyOrder> paused=[];
    public long next_ticket;
    public Dictionary<string,string> votes=[];
    static readonly string[] Refits=["xb_rack_pod16","tsf_armor","gun_damage","tsf_turn","gun_accuracy","tsf_endurance","gun_cadence","tsf_speed"];

    IEnumerable<SupplyTech> Research(HashSet<string> busy){
        foreach(var tech in SupplyTech.Catalog)
            if(!busy.Contains(tech.id)&&!Known(tech.id)&&!upgrades.Contains(tech.id)&&tech.parents.All(Known))yield return tech;
        foreach(var id in Refits)
            if(!busy.Contains(id)&&!upgrades.Contains(id))yield return new(id,"upgrade","C");
    }
    HashSet<string> Busy()=>orders.Concat(paused).Select(j=>j.reward).ToHashSet();
    Dictionary<string,int> Counts()=>votes.Values.GroupBy(id=>id).ToDictionary(g=>g.Key,g=>g.Count());
    public object Ballot(string pilot){
        var totals=Counts();
        return Research(Busy()).Select(t=>new{t.id,t.kind,t.grade,count=totals.GetValueOrDefault(t.id),
            mine=votes.GetValueOrDefault(pilot)==t.id}).ToArray();
    }
    public bool Vote(string pilot,string id){
        if(id=="")return votes.Remove(pilot);
        if(!Research(Busy()).Any(t=>t.id==id))throw new InvalidOperationException("Research unavailable");
        if(votes.GetValueOrDefault(pilot)==id)return false;
        votes[pilot]=id;
        return true;
    }
    // Read single-order saves without writing a second copy of the first job.
    [System.Text.Json.Serialization.JsonPropertyName("order")]
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SupplyOrder? legacyOrder { get=>null; set{if(value!=null&&orders.Count==0)orders.Add(value);} }
    internal SupplyOrder? order {
        get=>orders.FirstOrDefault();
        set=>orders=value==null?[]:[value];
    }
    public static int Capacity(int held)=>Math.Clamp(held-3,0,7);
    public long Ticket(string node)=>orders.FirstOrDefault(o=>o.node==node) is {} job?job.ticket??sequence:-1;
    long Issue(){
        next_ticket=Math.Max(next_ticket,sequence);
        return next_ticket++;
    }
    public void Limit(int limit){
        if(orders.Count<=limit)return;
        // A legacy lease used the completion count as its ticket before the first board refresh.
        if(order is {ticket:null})next_ticket=Math.Max(next_ticket,sequence+1);
        paused.InsertRange(0,orders.Skip(limit));
        orders.RemoveRange(limit,orders.Count-limit);
    }
    public long sequence;
    public SupplyOrder? previous;
    public int inventory_version;

    public void Initialize(bool japan){
        if(inventory_version!=0){
            orders=orders.Select(o=>o.Balance()).ToList();
            paused=paused.Select(o=>o.Balance()).ToList();
            return;
        }
        // Preserve prior deliveries and casualties relative to the preview's four starter units.
        void Starter(string id,int count)=>stock[id]=stock.TryGetValue(id,out int remaining)
            ?Math.Max(0,remaining+count-4):count;
        Starter("f4",japan?60:20);
        Starter("j8",20);
        Starter("mig21",20);
        Starter("f4usa",20);
        guns=new(){{"type87v3",japan?60:20},{"t87s",japan?60:20},{"ws16c",20}};
        foreach(var key in upgrades.Where(k=>k.StartsWith("xb_gun_")).ToArray()){
            guns.TryAdd(key[7..],12);
            upgrades.Remove(key);
        }
        if(order is {} legacy){
            if(legacy.reward.StartsWith("xb_gun_"))
                order=legacy with{reward=legacy.reward[7..],kind="research",quantity=12};
            else if(legacy.quantity==0)order=legacy with{kind="upgrade"};
            else order=legacy with{grade=Grade(legacy.reward)};
        }
        order=order?.Balance();
        inventory_version=1;
    }
    public static int Rate(int supplied,int humans){
        if(humans<1||supplied<0||supplied>humans)throw new ArgumentOutOfRangeException();
        if(supplied==humans)return 100;
        return humans==1?1:PersonalWingRate;
    }
    public const int PersonalWingRate=5;
    static string Grade(string id)=>SupplyTech.Catalog.FirstOrDefault(t=>t.id==id)?.grade??"C";
    bool Known(string id)=>stock.ContainsKey(id)||guns.ContainsKey(id);
    static int Batch(int difficulty)=>difficulty switch{1=>6,2=>10,3=>15,4=>20,_=>throw new ArgumentOutOfRangeException(nameof(difficulty))};
    public bool Schedule(Dictionary<string,int> offers,int limit=1,string? priority=null){
        var before=orders.ToArray();
        if(order is {ticket:null} legacy){
            orders[0]=legacy with{ticket=sequence};
            next_ticket=Math.Max(next_ticket,sequence+1);
        }
        Limit(Math.Clamp(limit,0,7));
        var free=new Dictionary<string,int>(offers);
        // Reserve existing eligible locations before moving any displaced work.
        var displaced=new List<SupplyOrder>();
        foreach(var job in orders.ToArray()){
            if(free.GetValueOrDefault(job.node)>=SupplyTech.Difficulty(job.grade)){
                free.Remove(job.node);
                continue;
            }
            orders.Remove(job);
            displaced.Add(job);
        }
        paused.InsertRange(0,displaced);
        foreach(var job in paused.ToArray()){
            if(orders.Count>=limit)break;
            var node=free.Where(x=>x.Value>=SupplyTech.Difficulty(job.grade))
                .OrderBy(x=>x.Key==job.node?0:1).ThenBy(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal)
                .FirstOrDefault().Key;
            if(node==null)continue;
            paused.Remove(job);
            orders.Add(job with{node=node,ticket=Issue()});
            free.Remove(node);
        }
        var busy=Busy();
        while(orders.Count<Math.Min(limit,7)&&free.Count>0){
            var job=CreateOrder(free,busy,sequence+orders.Count,orders.Any(o=>o.kind==priority)?null:priority);
            if(job==null)break;
            orders.Add(job with{ticket=Issue()});
            foreach(var pilot in votes.Where(v=>v.Value==job.reward).Select(v=>v.Key).ToArray())votes.Remove(pilot);
            busy.Add(job.reward);
            free.Remove(job.node);
        }
        return !before.SequenceEqual(orders);
    }
    SupplyOrder? CreateOrder(Dictionary<string,int> offers,HashSet<string> busy,long index,string? priority){
        var nodes=offers.Keys.Order(StringComparer.Ordinal).ToArray();
        var highest=offers.Values.Max();
        // Count distinct unlocks and pending projects, never deliveries or losses.
        int Started(string grade)=>SupplyTech.Catalog.Count(t=>t.kind=="aircraft"&&t.grade==grade&&(Known(t.id)||busy.Contains(t.id)));
        bool preferB=Started("B")<=Started("C");
        var totals=Counts();
        var candidates=Research(busy).Where(t=>SupplyTech.Difficulty(t.grade)<=highest)
            .OrderByDescending(t=>totals.GetValueOrDefault(t.id))
            .ThenByDescending(t=>preferB&&t.kind=="aircraft"&&t.grade=="B").ToArray();
        var winner=candidates.FirstOrDefault(t=>totals.ContainsKey(t.id));
        // Alternate research and deliveries. Replenish the most depleted unlocked model first.
        string[] cycle=["research","aircraft","supply","aircraft","research","resupply","upgrade"];
        var sequenceKinds=cycle.Skip((int)(index%cycle.Length)).Concat(cycle);
        if(priority!=null)sequenceKinds=sequenceKinds.Prepend(priority);
        if(winner!=null)sequenceKinds=sequenceKinds.Prepend(winner.kind);
        foreach(var kind in sequenceKinds.Distinct()){
            string? reward=kind switch{
                "supply"=>guns.Where(x=>!busy.Contains(x.Key)&&SupplyTech.Difficulty(Grade(x.Key))<=highest).OrderBy(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).FirstOrDefault().Key,
                "resupply"=>stock.Where(x=>!busy.Contains(x.Key)&&SupplyTech.Difficulty(Grade(x.Key))<=highest).OrderBy(x=>x.Value).ThenBy(x=>x.Key,StringComparer.Ordinal).FirstOrDefault().Key,
                _=>candidates.FirstOrDefault(t=>t.kind==kind)?.id
            };
            if(reward==null)continue;
            string grade=Grade(reward);
            var eligible=nodes.Where(n=>offers[n]>=SupplyTech.Difficulty(grade)).ToArray();
            int quantity=kind switch{"supply" or "research"=>Batch(SupplyTech.Difficulty(grade)),_=>0};
            // Leave high-grade locations open for research with stricter requirements.
            int easiest=eligible.Min(n=>offers[n]);
            var options=eligible.Where(n=>offers[n]==easiest).ToArray();
            return new SupplyOrder(options[index%options.Length],reward,quantity,kind:kind,grade:grade).Balance();
        }
        return null;
    }
    // Personal equipment was never issued. Charge only genuinely free hulls,
    // never the personal model or its guns. Re-evaluate ties after each loss.
    public int PersonalLosses(int count,IEnumerable<Lease> deployed,IEnumerable<Requisition> holds){
        if(count<=0)return 0;
        var free=Available(deployed,holds);
        int removed=0;
        while(removed<count){
            var model=free.Where(x=>x.Value>0)
                .OrderByDescending(x=>SupplyTech.Difficulty(Grade(x.Key)))
                .ThenByDescending(x=>x.Value)
                .ThenBy(x=>x.Key,StringComparer.Ordinal)
                .FirstOrDefault().Key;
            if(model==null)break;
            free[model]--;
            stock[model]--;
            removed++;
        }
        return removed;
    }
    public int Losses(Allocation flight,int[] lostPeers){
        int removed=0;
        foreach(int peer in lostPeers.Distinct()){
            if(!flight.seats.TryGetValue(peer,out var model))continue;
            if(flight.loaners?.Contains(peer)==true)continue;
            stock[model]--;
            removed++;
            foreach(var gun in flight.weapons?.GetValueOrDefault(peer)??[])guns[gun]--;
        }
        return removed;
    }
    public bool Apply(Allocation flight,string node,bool win,int difficulty){
        int slot=orders.FindIndex(job=>job.node==node&&(job.ticket??sequence)==flight.objective);
        if(slot<0)return false;
        var current=orders[slot];
        if(difficulty<SupplyTech.Difficulty(current.grade))return false;
        current=current.Balance();
        SupplyOrder updated;
        // Sorties saved before the split keep their original launch rate.
        int points=current.step*(flight.order_percent??flight.percent);
        if(!win)updated=current with{failure=Math.Min(10000,current.failure+points)};
        else {
            // Cap the final flight at the outstanding share. A high-grade finish cannot multiply earlier credit.
            int credit=Math.Min(10000-current.success,points);
            updated=current with{success=current.success+credit};
            if(current.kind is "research" or "supply"){
                // Preview saves lack point history. Value their existing progress at the job minimum.
                int accumulated=current.gun_points==0?current.success*Batch(SupplyTech.Difficulty(current.grade)):current.gun_points;
                int total=accumulated+credit*Batch(difficulty);
                updated=updated with{gun_points=total,quantity=(total+updated.success/2)/updated.success};
            }
        }
        if(updated.success==10000){
            if(updated.kind=="upgrade")upgrades.Add(updated.reward);
            else {
                var inventory=updated.kind is "research" or "supply"?guns:stock;
                inventory[updated.reward]=inventory.GetValueOrDefault(updated.reward)+updated.quantity;
            }
        }
        if(updated.success==10000||updated.failure==10000){
            previous=updated;
            orders.RemoveAt(slot);
            sequence++;
        }else orders[slot]=updated;
        return true;
    }
    public Dictionary<string,int> Available(IEnumerable<Lease> leases,IEnumerable<Requisition>? holds=null){
        var available=new Dictionary<string,int>(stock);
        if(holds!=null)foreach(var loadout in holds)if(!loadout.emergency)available[loadout.model]--;
        foreach(var lease in leases)
            if(lease.allocation!=null)
                foreach(var (peer,model) in lease.allocation.seats)
                    if(lease.allocation.loaners?.Contains(peer)!=true)available[model]--;
        return available;
    }
    public Dictionary<string,int> AvailableGuns(IEnumerable<Lease> leases,IEnumerable<Requisition>? holds=null){
        var available=new Dictionary<string,int>(guns);
        if(holds!=null)foreach(var choice in holds)
            if(!choice.emergency)foreach(var gun in choice.guns??[])available[gun]--;
        foreach(var lease in leases)
            if(lease.allocation?.weapons is {} flight)
                foreach(var gun in flight.Values.SelectMany(loadout=>loadout))available[gun]--;
        return available;
    }
    // Nonexclusive NPC assignments only use models still free after all human seats.
    // Never put these in seats, weapons, loaners or the credit numerator.
    public static string[] NpcWings(Requisition request,Dictionary<string,int> free)=>
        request.emergency?[]:(request.wings??[]).Where(id=>!string.IsNullOrEmpty(id)&&free.GetValueOrDefault(id)>0).Take(8).ToArray();
    public Allocation Allocate(Dictionary<int,Requisition> requests,int humans,IEnumerable<Lease> leases,IEnumerable<Requisition>? holds=null){
        var available=Available(leases,holds);
        var remaining=AvailableGuns(leases,holds);
        bool Missing(string model)=>string.IsNullOrEmpty(model)||available.GetValueOrDefault(model)<=0;
        // Only the director can approve a loan at confirmation. Keep it through restock.
        // Only authenticated human seats participate. NPC assignments are resolved afterward.
        if(requests.Values.Any(x=>x.emergency ? x.model!=Starter : Missing(x.model)))
            throw new InvalidOperationException("Aircraft unavailable");
        Dictionary<int,string[]> weapons=[];
        foreach(var (peer,request) in requests){
            if(!request.emergency&&--available[request.model]<0)throw new InvalidOperationException("Insufficient aircraft for flight");
            var loadout=request.guns??[];
            if(request.emergency){
                if(loadout.Length!=1||loadout[0]!=StarterGun)
                    throw new InvalidOperationException("Emergency F-4 requires one base Type 87");
                // The loan includes its gun. No issued weapon is held or written off.
                continue;
            }
            if(loadout.Length>8)throw new InvalidOperationException("Invalid gun count");
            foreach(var gun in loadout)
                if(string.IsNullOrEmpty(gun)||remaining.GetValueOrDefault(gun)<=0||--remaining[gun]<0)
                    throw new InvalidOperationException("Gun unavailable");
            weapons[peer]=loadout.ToArray();
        }
        var npcs=new Dictionary<int,string[]>();
        foreach(var (peer,request) in requests){
            var wing=NpcWings(request,available);
            if(wing.Length>0)npcs[peer]=wing;
        }
        int rate=Rate(requests.Count,humans);
        return new(requests.ToDictionary(x=>x.Key,x=>x.Value.model),rate,sequence,weapons,requests.Where(x=>x.Value.emergency).Select(x=>x.Key).ToArray(),rate,npcs.Count>0?npcs:null);
    }
}
