sealed class Director(Scenario s){
    public List<Move> Intentions(World w){
        List<Move> moves=[];
        if(w.outcome!="")return moves;
        foreach(var (id,n) in w.nodes){
            if(n.level==4&&n.beta>=40){
                var destinations=n.links.OrderByDescending(k=>w.nodes[k].control).Take(id==s.beach&&n.beta>=100?2:1).ToArray();
                int push=Math.Min(s.transfer,n.beta/(destinations.Length+1));
                foreach(var b in destinations)if(push>=10)moves.Add(new(id,b,0,push));
            }else if(n.control>=60&&n.mbt>=5){
                var dest=n.links.Where(k=>w.nodes[k].beta>=10&&w.nodes[k].control>0).MinBy(k=>w.nodes[k].control);
                if(dest!=null)moves.Add(new(id,dest,1,0));
            }
        }
        return moves;
    }
    public void Advance(World w){
        if(w.outcome!="")return;
        var f=new Front{day=w.day,moves=Intentions(w)};
        var stock=w.stock;
        var coast=w.nodes[s.beach];
        if(w.day<=s.enemy_waves.Length){
            f.wave=s.enemy_waves[w.day-1]/(coast.control>=65?4:1);
            coast.beta+=f.wave;
        }
        foreach(var m in f.moves){
            var a=w.nodes[m.from]; var b=w.nodes[m.to];
            a.beta-=m.beta; b.beta+=m.beta;a.mbt-=m.mbt;b.mbt+=m.mbt;
        }
        if(w.day>s.storm_days&&w.nodes[s.@base].control>=40){
            f.supply=Json.Clone(s.income);
            stock.mbt+=s.income.mbt;stock.mlrs+=s.income.mlrs;stock.ammo+=s.income.ammo;stock.tsf+=s.income.tsf;
        }
        var ordered=w.nodes.Keys.OrderByDescending(k=>w.nodes[k].weight*30+w.nodes[k].beta-4*w.nodes[k].mbt).ToArray();
        var focus=ordered.FirstOrDefault(k=>w.nodes[k].control>0&&w.nodes[k].beta>=10);
        if(focus!=null){
            var n=w.nodes[focus];
            int tanks=Math.Min(stock.mbt,s.reinforce),guns=Math.Min(stock.mlrs,1);
            int tsf=s.npc_flights?Math.Min(stock.tsf,Math.Max(0,s.flight-n.tsf)):0;
            n.mbt+=tanks;n.mlrs+=guns;n.tsf+=tsf;
            stock.mbt-=tanks;stock.mlrs-=guns;stock.tsf-=tsf;
            f.reserve=new(focus,tanks,guns,tsf);
        }
        foreach(var k in ordered){
            var n=w.nodes[k];
            if(n.beta<10){if(n.mbt>0)n.control=Math.Min(100,n.control+4);continue;}
            int cost=2+n.mlrs;
            bool supplied=stock.ammo>=cost&&n.mbt>0;
            if(supplied)stock.ammo-=cost;
            bool air=s.npc_flights&&n.tsf>=2&&stock.ammo>=4;
            if(air)stock.ammo-=4;
            int power=(int)((n.mbt*2+n.mlrs*5)*(supplied?1:.35))+(air?Math.Min(n.tsf,4)*3:0);
            int pressure=(n.beta+9)/10;
            int dead=Math.Min(n.beta,power);
            int lost=Math.Clamp((int)Math.Ceiling((pressure-power/4.0)/4),0,n.mbt);
            int guns=lost>=2&&n.mlrs>0?1:0;
            int tsf=air&&pressure>=9?1:0;
            int delta=Math.Clamp((int)Math.Round(power*.45-pressure*1.8),-32,6);
            if(w.played.Contains(k))delta/=2;
            int before=n.control;
            n.control=Math.Clamp(before+delta,0,100);
            n.beta-=dead;n.mbt-=lost;n.mlrs-=guns;n.tsf-=tsf;
            f.battles.Add(new(k,lost,guns,tsf,dead,n.control-before,air,supplied));
            foreach(var u in new[]{f.losses,w.totals}){
                u.mbt+=lost;u.mlrs+=guns;u.tsf+=tsf;u.beta+=dead;
            }
        }
        w.front=f;w.history.Add(f);if(w.history.Count>7)w.history.RemoveAt(0);
        w.discarded.Clear();w.played.Clear();w.turn++;
        if(w.held==0)w.outcome="loss";
        else if(w.day>=s.days)w.outcome=w.held>=s.hold&&w.nodes[s.@base].control>=50?"win":"loss";
        else w.day++;
    }
    public Report Settle(World w,Plan p,Result r){
        var n=w.nodes[p.node];
        if(w.outcome!=""||w.played.Contains(p.node)||r.mission_id!=p.mission_id||r.file_hash!=p.file_hash||
           r.mbt<0||r.mbt>p.mbt||r.mlrs<0||r.mlrs>p.guns||r.beta<0||r.beta>p.beta||
           r.flight_kills<0||r.flight_kills>p.beta||r.beta<r.flight_kills||w.stock.ammo<p.cost||
           p.npc>n.tsf||r.win&&p.kind=="Attack"&&r.beta!=p.beta)throw new InvalidOperationException("Invalid or stale result");
        var before=Json.Clone(n);
        int effect=s.priorities[p.priority];
        int delta=(r.win?effect:-effect)+(int)Math.Round(8.0*r.beta/p.beta)-3*r.mbt;
        int ammo=(p.kind=="Escort"&&r.win?s.delivery:0)-p.cost;
        // The kit reports no reliable per-NPC pilot losses. Model attrition of this AI flight only.
        int aiLoss=r.win?0:Math.Min(p.npc,1+p.priority);
        n.mbt-=r.mbt;n.mlrs-=r.mlrs;n.beta-=r.beta;n.tsf-=aiLoss;
        n.control=Math.Clamp(before.control+delta,0,100);
        w.stock.ammo+=ammo;
        w.totals.mbt+=r.mbt;w.totals.mlrs+=r.mlrs;w.totals.beta+=r.beta;w.totals.tsf+=aiLoss;
        var report=new Report(w.day,p.node,p.kind,p.priority,r.win,r.beta,r.mbt,r.mlrs,aiLoss,ammo,before,Json.Clone(n),p.mission_id,r.sortie_id);
        w.reports.Add(report);w.played.Add(p.node);w.player_node=p.node;w.turn++;
        return report;
    }
}
