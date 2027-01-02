using System.Text.Json;

// Campaign supply is separate from pilots' equipment. One unit is a local
// issue, not a vehicle or weapon. Local industry and HQ shipments both replenish depots.
sealed class Depot {
    public List<string[]> routes=[];
    public int fuel,parts,fatigue,received,demand,damage,observed,estimate,trend;
    public Dictionary<string,int> enemy=[],seen=[];
    public int Ammo(Node n)=>2+n.mlrs/6+(n.tsf>=2?2:0);
    public int Fuel(Node n)=>1+n.mbt/40+n.tsf/8;
    public int Parts(Node n)=>1+n.mbt/100;
    public int Ready(Node n)=>Math.Clamp(100-fatigue-damage/2-
        Math.Max(0,100-n.ammo*50/Ammo(n))/3-Math.Max(0,100-fuel*50/Fuel(n))/3-
        Math.Max(0,100-parts*50/Parts(n))/5-(n.facility!=null?(100-n.integrity)/5:0),0,100);
    public bool Low(Node n)=>fuel<Fuel(n)||n.ammo<Ammo(n)||parts<Parts(n);
}
record Directive(string role,int start,int due,Move column);
record Dispatch(int day,string role,string origin,string target,int troops,int tanks);
record ActionLog(string map,string rank,string weather,string light,string finish,bool artillery,bool strike,
    bool sky,bool fort,int fuel,int ammunition,int repairs,string? order,int progress,Dictionary<string,int> losses,Dictionary<string,int> observed,string[] events);
sealed partial class Command {
    // The opening reserve buys time but does not count as an escorted convoy.
    // The deadline is inclusive so a last-day delivery counts through settlement.
    public int convoyUntil,convoys;
    public const int ConvoyDays=7,MaxCoverage=14;
    public void OpenRoutes(World w){
        if(convoyUntil!=0)return;
        convoyUntil=w.day+3;
        convoys=w.reports.Count(r=>r.win&&!r.pyrrhic&&(r.kind=="Escort"||r.action?.finish=="Convoy"));
    }
    public void Escort(int day){
        convoys++;
        convoyUntil=Math.Min(day+MaxCoverage-1,Math.Max(day-1,convoyUntil)+ConvoyDays);
    }
    public int Remaining(int day)=>Math.Max(0,convoyUntil-day+1);
    public static bool ActiveFront(World w)=>w.nodes.Values.Any(n=>n.beta>=1000&&n.defending==null);
    public bool SuppliedForVictory(World w)=>convoys>0&&(Remaining(w.day)>0||!ActiveFront(w));
    public string[]? hubs;
    public void SelectHubs(World w,Scenario s){
        hubs??=s.nodes.Keys.Where(k=>k!=hq&&w.nodes.TryGetValue(k,out var n)&&CanDispatch(n))
            .Shuffle().Take(3).ToArray();
    }
    public static bool CanDispatch(Node n)=>n.control>=50&&n.defending==null&&
        (n.facility==null||Theater.Operational(n));
    static bool Producer(Node n)=>n.opened_day==0&&n.defending==null&&(n.icon=="city"||n.facility is "base" or "airfield");
    public int fuel,parts,horizon;
    public string objective="";
    public string hq="",priority="research";
    public Dictionary<string,Depot> sectors=[];
    public List<Directive> orders=[];
    public List<Dispatch> news=[];
    static readonly string[] Species=["laser","aberrant_alpha","aberrant_brute","spitter","tunneler","artillery","fort_laser","reaver"];
    public static Command Start(World w,Scenario s){
        var c=new Command{hq=s.@base,fuel=6*w.nodes.Count,parts=3*w.nodes.Count};
        foreach(var (k,n) in w.nodes){
            var d=c.sectors[k]=new();
            if(n.control>0){
                d.fuel=4*d.Fuel(n);d.parts=4*d.Parts(n);
                // Opening local stocks are independent of HQ's dispatch reserve.
                n.ammo+=4*d.Ammo(n);
            }
            AddWave(d,n.beta);
        }
        w.command=c;
        c.OpenRoutes(w);
        c.SelectHubs(w,s);
        c.Plan(w,s);
        return c;
    }
    static void AddWave(Depot d,int size){
        int[] ratios=[550,1250,1500,1750,4500,2300,6000,5000];
        for(int i=0;i<Species.Length;i++){
            string type=Species[i];
            d.enemy[type]=d.enemy.GetValueOrDefault(type)+size/ratios[i];
        }
    }
    static void Transfer(Depot a,Depot b,int count,int total){
        foreach(var key in Species){
            int moved=(int)((long)a.enemy.GetValueOrDefault(key)*count/Math.Max(1,total));
            a.enemy[key]=a.enemy.GetValueOrDefault(key)-moved;
            b.enemy[key]=b.enemy.GetValueOrDefault(key)+moved;
        }
    }
    public void MoveEnemy(Move m,World w){
        if(m.beta>0)Transfer(sectors[m.from],sectors[m.to],m.beta,w.nodes[m.from].beta);
    }
    public void Wave(string node,int amount)=>AddWave(sectors[node],amount);
    public void Split(string key,string home,string donor,Node field,int total,int share){
        var d=sectors[key]=new Depot();
        var a=sectors[home];
        d.fuel=a.fuel*share/100; a.fuel-=d.fuel;
        d.parts=a.parts*share/100; a.parts-=d.parts;
        Transfer(sectors[donor],d,field.beta,total);
    }
    public void Merge(string key,string home){
        var d=sectors[key];var a=sectors[home];
        a.fuel+=d.fuel;a.parts+=d.parts;Transfer(d,a,1,1);
        sectors.Remove(key);
    }
    public void Attrition(string key,int killed,int total){
        var d=sectors[key];
        foreach(string type in Species){
            int amount=d.enemy.GetValueOrDefault(type);
            d.enemy[type]=total-killed<10?0:amount-(int)((long)amount*killed/Math.Max(total,1));
        }
    }
    const int DailyAmmo=3,DailyFuel=2,DailyParts=1,PassiveDays=2;
    public static int AmmoLimit(Scenario s)=>2*Math.Max(s.income.ammo,s.delivery);
    static int FuelLimit(Scenario s)=>2*(s.nodes.Count+Math.Max(4,s.income.ammo/2));
    static int PartsLimit(Scenario s)=>2*Math.Max(4,s.nodes.Count/2);
    static int Space(int level,int limit,int amount)=>Math.Clamp(limit-level,0,amount);
    public int productionDay;
    // Finish the shift after combat so an isolated producer can still launch
    // a small flight tomorrow. Never discard reserves earned by players.
    public void Produce(World w,Scenario s){
        if(productionDay>=w.day)return;
        productionDay=w.day;
        var network=new Theater(s,w);
        foreach(var (k,n) in w.nodes){
            if(!Producer(n)||!CanDispatch(n))continue;
            var d=sectors[k];
            void Make(ref int local,int daily,int output,ref int pool,int limit){
                int add=Space(local,PassiveDays*daily,output);
                local+=add;
                if(network.Supplied(k))pool+=Space(pool,limit,output-add);
            }
            Make(ref n.ammo,d.Ammo(n),DailyAmmo,ref w.stock.ammo,AmmoLimit(s));
            Make(ref d.fuel,d.Fuel(n),DailyFuel,ref fuel,FuelLimit(s));
            Make(ref d.parts,d.Parts(n),DailyParts,ref parts,PartsLimit(s));
        }
    }
    public void Deliver(World w,Scenario s,Theater t){
        if(w.day>s.storm_days&&w.nodes[hq].control>=50){
            fuel+=Space(fuel,FuelLimit(s),FuelLimit(s)/2);
            parts+=Space(parts,PartsLimit(s),PartsLimit(s)/2);
        }
        int days=Remaining(w.day)==0&&ActiveFront(w)?1:PassiveDays;
        var room=w.nodes.ToDictionary(x=>x.Key,x=>Math.Min(80,4+x.Value.logistics/3)*
            (100-Math.Min(90,sectors[x.Key].damage))/100);
        foreach(var (k,n) in w.nodes.OrderByDescending(x=>x.Key==hq)
            .ThenByDescending(x=>x.Value.beta>=10).ThenBy(x=>sectors[x.Key].Ready(x.Value))){
            var d=sectors[k];
            d.received=0;
            d.routes.Clear();
            int needA=Math.Max(0,d.Ammo(n)*days-n.ammo);
            int needF=Math.Max(0,d.Fuel(n)*days-d.fuel);
            int needP=Math.Max(0,d.Parts(n)*days-d.parts);
            d.demand=needA+needF+needP;
            if(!t.Supplied(k)||n.control==0)continue;
            while(d.received<d.demand&&room[k]>0){
                var tree=Theater.Routes(s,w,room);
                if(!tree.ContainsKey(k))break;
                var path=new List<string>();
                for(string at=k;at!="";at=tree[at])path.Add(at);
                int capacity=path.Min(id=>room[id]),sent=0;
                void Give(ref int pool,ref int stock,ref int need,int reserve=0){
                    int amount=Math.Min(Math.Min(need,Math.Max(0,pool-reserve)),capacity-sent);
                    pool-=amount;stock+=amount;need-=amount;sent+=amount;
                }
                Give(ref w.stock.ammo,ref n.ammo,ref needA,8);
                Give(ref fuel,ref d.fuel,ref needF);
                Give(ref parts,ref d.parts,ref needP);
                if(sent==0)break;
                d.routes.Add(path.ToArray());
                d.received+=sent;
                foreach(var id in path)room[id]-=sent;
            }
            if(d.damage>0&&d.parts>0){d.parts--;d.damage=Math.Max(0,d.damage-10);}
        }
    }
    public void Fight(Node n,Depot d,ref int power,ref int pressure){
        power=power*(35+65*d.Ready(n)/100)/100;
        if(d.enemy.GetValueOrDefault("artillery")>=3)pressure++;
        if(d.enemy.GetValueOrDefault("tunneler")>0&&n.logistics<10)pressure++;
        n.ammo=Math.Max(0,n.ammo-d.Ammo(n));
        d.fuel=Math.Max(0,d.fuel-d.Fuel(n));
        d.parts=Math.Max(0,d.parts-d.Parts(n));
        d.fatigue=Math.Min(30,d.fatigue+3);
    }
    public string? Mission(string id,Node n){
        if(n.control>0&&sectors[id].Low(n))return "Escort";
        var order=orders.FirstOrDefault(x=>x.column.to==id);
        return order?.role switch{"Offensive" or "Counterattack"=>"Attack","Relief"=>"Escort",
            "Defense" or "Rotation" or "Withdrawal"=>"Defense",_=>null};
    }
    public IEnumerable<Move> Due(World w){
        foreach(var o in orders.Where(o=>o.due<=w.day)){
            var m=o.column;var a=w.nodes[m.from];var d=sectors[m.from];
            if(a.mbt<m.mbt||a.mlrs<m.mlrs||a.tsf<m.tsf||a.infantry<m.infantry||a.logistics<m.logistics||
               d.fuel<2||a.control<=0||!a.links.Contains(m.to))continue;
            if(o.role!="Withdrawal"&&(a.control<50||d.Low(a)||d.damage>=90))continue;
            if(o.role=="Withdrawal"&&w.nodes[m.to].control<50)continue;
            yield return m;
        }
    }
    public void March(Move m,World w){
        var d=sectors[m.from];var b=sectors[m.to];
        var a=w.nodes[m.from];var target=w.nodes[m.to];
        d.fuel-=2;
        int gas=d.fuel/4,rounds=a.ammo/4,spares=d.parts/4;
        d.fuel-=gas;b.fuel+=gas;a.ammo-=rounds;target.ammo+=rounds;
        d.parts-=spares;b.parts+=spares;
        if(orders.Any(x=>x.column==m&&x.role=="Rotation")){
            // Exchange a tired detachment for fresh troops along the same link.
            new Move(m.to,m.from,Math.Min(target.mbt/2,m.mbt/2),0,Math.Min(target.infantry/2,m.infantry/2)).Transfer(target,a);
            b.fatigue=Math.Max(0,b.fatigue-15);
        }
    }
    public void Plan(World w,Scenario s){
        var picture=new Theater(s,w);
        var old=orders;orders=[];
        var recent=w.reports.TakeLast(24).ToLookup(x=>x.node);
        int Score(string k){
            var n=w.nodes[k];
            return (k==hq?80:0)+n.weight*7+(n.defending!=null?35:0)+Math.Min(45,n.beta/1000)
                +recent[k].Count(x=>!x.win)*7+sectors[k].fatigue-n.mbt/5-n.control/3;
        }
        foreach(var (k,n) in w.nodes){
            var d=sectors[k];
            if(s.intelligence==null||picture[k].confidence==2){
                d.trend=d.observed==0?0:n.beta-d.estimate;
                d.estimate=n.beta;d.observed=w.day;d.seen=new(d.enemy);
            }
        }
        priority=Remaining(w.day)<=3||sectors.Any(x=>w.nodes[x.Key].control>0&&x.Value.Low(w.nodes[x.Key]))?"supply":
            recent.SelectMany(x=>x).Count(x=>!x.win)>=3?"resupply":
            sectors.Values.Any(d=>d.seen.GetValueOrDefault("laser")>=8)?"research":"aircraft";
        // Retain a theater objective for five days, unless secured or HQ is threatened.
        if(horizon<=w.day||!w.nodes.TryGetValue(objective,out var current)||current.beta<10||w.nodes[hq].control<65){
            objective=w.nodes.Keys.Where(k=>w.nodes[k].beta>=10&&s.nodes.ContainsKey(k))
                .MaxBy(Score)??hq;
            if(w.nodes[hq].control<65)objective=hq;
            horizon=w.day+5;
        }
        var depth=new Dictionary<string,int>{{objective,0}};
        var queue=new Queue<string>();queue.Enqueue(objective);
        while(queue.TryDequeue(out var step)){
            foreach(var link in w.nodes[step].links)
                if(w.nodes[link].control>=50&&picture.Supplied(link)&&depth.TryAdd(link,depth[step]+1))queue.Enqueue(link);
        }
        var targets=new HashSet<string>();
        foreach(var (k,n) in w.nodes.OrderByDescending(x=>x.Value.control<30).ThenByDescending(x=>x.Value.mbt)){
            var d=sectors[k];
            if(n.control==0||d.fuel<2||n.mbt+n.tsf<8&&n.infantry<300)continue;
            bool retreat=k!=hq&&n.control<30&&n.beta>0&&d.Ready(n)<60;
            if(!retreat&&(n.control<60||d.Low(n)||d.damage>=90||!picture.Supplied(k)||n.beta>n.mbt*120+1000))continue;
            string? to=n.links.Where(id=>!targets.Contains(id)&&(retreat?w.nodes[id].control>=55:
                w.nodes[id].beta>=10||w.nodes[id].control<50))
                .OrderByDescending(id=>retreat?w.nodes[id].control:Score(id)+(id==objective?35:0)).FirstOrDefault();
            bool stage=false;
            if(to==null&&k!=hq&&n.mbt>=24&&depth.GetValueOrDefault(k)>1&&w.nodes[objective].beta>=10){
                to=n.links.FirstOrDefault(id=>!targets.Contains(id)&&depth.TryGetValue(id,out var dist)&&dist==depth[k]-1&&w.nodes[id].mbt<90);
                stage=to!=null;
            }
            if(to==null)continue;
            var dest=w.nodes[to];
            string role=stage?"Staging":retreat?"Withdrawal":dest.control>0&&!picture.Supplied(to)?"Relief":
                sectors[to].fatigue>=24&&dest.control>=50?"Rotation":
                dest.control>=50?"Defense":recent[to].Any(r=>r.win&&w.day-r.day<=3)?"Counterattack":"Offensive";
            int divisor=retreat?2:k==hq?5:3;
            var m=new Move(k,to,n.mbt/divisor,0,n.infantry/divisor,n.logistics/divisor,n.mlrs/divisor,s.npc_flights?n.tsf/divisor:0);
            if(m.personnel==0)continue;
            int start=old.FirstOrDefault(o=>o.column.from==k&&o.column.to==to&&o.role==role&&o.due>=w.day)?.start??w.day;
            int due=start+(role=="Offensive"?2:1);
            orders.Add(new(role,start,due,m));targets.Add(to);
            if(start==w.day)news.Add(new(w.day,role,n.name,dest.name,m.personnel,m.mbt));
        }
        foreach(var (k,d) in sectors.Where(x=>w.nodes[x.Key].control>=40&&x.Value.Low(w.nodes[x.Key])).Take(3))
            news.Add(new(w.day,"Shortage",w.nodes[k].name,"",0,0));
        if(news.Count>80)news.RemoveRange(0,news.Count-80);
    }
    public object View(World w)=>new{hq,fuel,parts,convoys,convoy_days=Remaining(w.day),
        convoy_ready=SuppliedForVictory(w),convoy_active=ActiveFront(w),productionDay,output=new[]{DailyAmmo,DailyFuel,DailyParts},priority,objective,horizon,orders,news=news.TakeLast(24),
        sectors=sectors.ToDictionary(x=>x.Key,x=>{
            var d=x.Value;var n=w.nodes[x.Key];
            return new{hub=hubs?.Contains(x.Key)==true,production=Producer(n),online=CanDispatch(n),d.routes,
                d.fuel,d.parts,n.ammo,d.received,d.demand,d.damage,d.fatigue,d.trend,d.observed,d.seen,
                ready=d.Ready(n),low=d.Low(n),ammo_day=d.Ammo(n),fuel_day=d.Fuel(n),parts_day=d.Parts(n)};
        })};
}
