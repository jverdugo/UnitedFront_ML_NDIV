sealed class Director(Scenario s,bool multiplayer=false,Config? cfg=null){
    bool Limit(World w)=>s.days>0&&w.day>=s.days;
    public void Decide(World w){
        bool baseHeld=w.nodes[s.@base].control>=50;
        bool secured=w.held>=s.hold&&baseHeld;
        bool cleared=w.nodes.Values.All(n=>n.beta<10)&&
            (! (cfg?.repeat_waves==true&&s.enemy_waves.Any(v=>v>0)))&&!s.enemy_waves.Skip(w.day).Any(v=>v>0);
        bool exhausted=w.stock.mbt+w.stock.mlrs+w.stock.tsf==0&&
            w.nodes.Values.All(n=>n.mbt+n.mlrs+n.tsf==0);
        (w.outcome,w.reason)=w.held==0?("loss","objectives_lost"):
            cfg?.defeat_on_base_loss==true&&!baseHeld?("loss","base_lost"):
            cfg?.defeat_on_exhaustion==true&&exhausted?("loss","forces_exhausted"):
            (cfg?.victory_on_clear==true||s.days==0)&&cleared&&secured?("win","front_cleared"):
            Limit(w)?secured?("win","objectives_held"):("loss",baseHeld?"insufficient_objectives":"base_lost"):
            ("","");
    }
    public List<Move> Intentions(World w){
        List<Move> moves=[];
        if(w.phase!="active")return moves;
        foreach(var (id,n) in w.nodes){
            if(n.level==4&&n.beta>=4000){
                var destinations=n.links.OrderByDescending(k=>w.nodes[k].control).Take(id==s.beach&&n.beta>=10000?2:1).ToArray();
                int push=Math.Min(s.transfer,n.beta/(destinations.Length+1));
                foreach(var b in destinations)if(push>=10)moves.Add(new(id,b,0,push));
            }else if(n.control>=60&&n.mbt>=50){
                var dest=n.links.Where(k=>w.nodes[k].beta>=10&&w.nodes[k].control>0).MinBy(k=>w.nodes[k].control);
                if(dest==null&&cfg?.reclaim==true)dest=n.links.Where(k=>w.nodes[k].beta<10&&w.nodes[k].control<50&&w.nodes[k].mbt==0).MinBy(k=>w.nodes[k].control);
                if(dest!=null)moves.Add(new(id,dest,10,0));
            }
        }
        return moves;
    }
    // Change the graph only at the unreserved day boundary, after combat.
    internal void Reconcile(World w,Front f,ISet<string>? deployed=null){
        foreach(var (id,d) in s.detachments){
            var home=w.nodes[d.source];
            var other=w.nodes[d.link];
            if(w.nodes.TryGetValue(id,out var field)){
                if(deployed?.Contains(id)==true)continue;
                if(field.beta>d.close_beta&&w.day+1-field.opened_day<d.days)continue;
                home.mbt+=field.mbt;home.mlrs+=field.mlrs;home.tsf+=field.tsf;
                home.beta+=field.beta;home.ammo+=field.ammo;
                home.control=(home.control*(100-d.share_percent)+field.control*d.share_percent+50)/100;
                home.links=home.links.Where(k=>k!=id).ToArray();
                other.links=other.links.Where(k=>k!=id).ToArray();
                if(w.player_node==id)w.player_node=d.source;
                w.nodes.Remove(id);
                w.control_fraction.Remove(id);
                f.closed.Add(id);
            }else if(home.beta>=d.open_beta){
                int Split(ref int value){
                    int part=(int)((long)value*d.share_percent/100);
                    value-=part;
                    return part;
                }
                w.nodes[id]=new Node{name=d.name,icon=d.icon,objective=false,opened_day=w.day+1,
                    map_id=d.map_id==""?home.map_id:d.map_id,pos=d.pos,weight=1,control=home.control,
                    links=[d.source,d.link],beta=Split(ref home.beta),mbt=Split(ref home.mbt),
                    mlrs=Split(ref home.mlrs),tsf=Split(ref home.tsf),ammo=Split(ref home.ammo)};
                home.links=[..home.links,id];
                other.links=[..other.links,id];
                f.opened.Add(id);
            }
        }
    }
    public void Advance(World w,ISet<string>? deployed=null){
        if(w.outcome!="")return;
        var f=new Front{day=w.day,moves=Intentions(w)};
        var stock=w.stock;
        var coast=w.nodes[s.beach];
        if(s.enemy_waves.Length>0&&(w.day<=s.enemy_waves.Length||cfg?.repeat_waves==true)){
            f.wave=s.enemy_waves[(w.day-1)%s.enemy_waves.Length]/(coast.control>=65?4:1);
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
        var ordered=w.nodes.Keys.OrderByDescending(k=>w.nodes[k].weight*30+w.nodes[k].beta/100-4*w.nodes[k].mbt/10).ToArray();
        var focus=ordered.FirstOrDefault(k=>w.nodes[k].control>0&&w.nodes[k].beta>=10);
        if(focus!=null){
            var n=w.nodes[focus];
            int tanks=Math.Min(stock.mbt,s.reinforce),guns=Math.Min(stock.mlrs,6);
            int tsf=s.npc_flights?Math.Min(stock.tsf,Math.Max(0,6*s.flight-n.tsf)):0;
            n.mbt+=tanks;n.mlrs+=guns;n.tsf+=tsf;
            stock.mbt-=tanks;stock.mlrs-=guns;stock.tsf-=tsf;
            f.reserve=new(focus,tanks,guns,tsf);
        }
        foreach(var k in ordered){
            var n=w.nodes[k];
            if(n.beta<10){
                if(n.mbt>0){
                    int support=cfg?.reclaim==true&&stock.ammo>0?n.links.Count(k=>w.nodes[k].mbt>=10&&w.nodes[k].control>=50):0;
                    n.control=Math.Min(100,n.control+4+2*support);
                }
                continue;
            }
            int cost=2+n.mlrs/6;
            bool supplied=stock.ammo>=cost&&n.mbt>0;
            if(supplied)stock.ammo-=cost;
            bool air=s.npc_flights&&n.tsf>=2&&stock.ammo>=4;
            if(air)stock.ammo-=4;
            int power=(int)((n.mbt*.2+n.mlrs*5.0/6)*(supplied?1:.35))+(air?Math.Min(n.tsf,s.flight)*3:0);
            int pressure=(n.beta+999)/1000;
            int dead=Math.Min(n.beta,power*100);
            int lost=Math.Clamp((int)Math.Ceiling((pressure-power/4.0)*2.5),0,n.mbt);
            int guns=lost>=15?Math.Min(6,n.mlrs):0;
            int tsf=air&&pressure>=9?Math.Min(n.tsf,s.flight):0;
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
        if(!Limit(w)&&w.held>0)Reconcile(w,f,deployed);
        w.front=f;w.history.Add(f);if(w.history.Count>7)w.history.RemoveAt(0);
        w.contributions.Clear();w.discarded.Clear();w.played.Clear();w.turn++;
        Decide(w);
        if(w.outcome=="")w.day++;
    }
    public Report Settle(World w,Plan p,Result r,Impact? impact=null){
        var n=w.nodes[p.node];
        if(w.outcome!=""||(!multiplayer&&w.played.Contains(p.node))||r.mission_id!=p.mission_id||r.file_hash!=p.file_hash||
           r.mbt<0||r.mbt>p.mbt||r.mlrs<0||r.mlrs>p.guns||r.beta<0||r.beta>p.beta||
           r.flight_kills<0||r.flight_kills>p.beta||r.beta<r.flight_kills||multiplayer&&r.beta!=r.flight_kills||
           (!multiplayer&&(w.stock.ammo<p.cost||p.npc>n.tsf))||r.pyrrhic&&!r.win)throw new InvalidOperationException("Invalid or stale result");
        var before=Json.Clone(n);
        int effect=s.priorities[p.priority];
        if(r.pyrrhic)effect=Math.Max(1,effect/4);
        int delta=(r.win?effect:-effect)+(int)Math.Round(8.0*Math.Min(r.beta,1000)/Math.Min(p.beta,1000))-3*r.mbt;
        int ammo=((p.kind=="Escort"||p.wall_delivery)&&r.win&&!r.pyrrhic?s.delivery:0)-p.cost;
        // The kit reports no reliable per-NPC pilot losses. Model attrition of this AI flight only.
        int aiLoss=r.pyrrhic?Math.Min(p.npc,1):r.win?0:Math.Min(p.npc,1+p.priority);
        int kills=r.beta,tanks=r.mbt,guns=r.mlrs;
        int operation=1;
        double weight=1;
        if(multiplayer){
            // Apply the sortie to the current front, never restore its launch snapshot.
            kills=Math.Min(kills,n.beta);
            tanks=Math.Min(tanks,n.mbt);
            guns=Math.Min(guns,n.mlrs);
            aiLoss=Math.Min(aiLoss,n.tsf);
            delta=(r.win?effect:-effect)+(int)Math.Round(8.0*Math.Min(kills,1000)/Math.Min(p.beta,1000))-3*tanks;
            operation=w.contributions.GetValueOrDefault(p.node)+1;
            w.contributions[p.node]=operation;
            weight=(impact??throw new InvalidOperationException("Missing participation")).weight;
            int Scale(Dictionary<string,double> fractions,string key,int units,int available=int.MaxValue){
                double value=Math.Round(units*weight+fractions.GetValueOrDefault(key),12);
                int applied=Math.Min(available,(int)Math.Truncate(value));
                fractions[key]=applied==available&&value>0?0:value-applied;
                return applied;
            }
            delta=Scale(w.control_fraction,p.node,delta);
            var carry=w.resource_fraction;
            kills=Scale(carry,p.node+"/beta",kills,n.beta);
            tanks=Scale(carry,p.node+"/mbt",tanks,n.mbt);
            guns=Scale(carry,p.node+"/mlrs",guns,n.mlrs);
            aiLoss=Scale(carry,p.node+"/tsf",aiLoss,n.tsf);
            int cost=Scale(carry,"cost",p.cost,w.stock.ammo);
            int delivery=(p.kind=="Escort"||p.wall_delivery)&&r.win&&!r.pyrrhic?Scale(carry,"delivery",s.delivery):0;
            ammo=delivery-cost;
        }
        n.mbt-=tanks;n.mlrs-=guns;n.beta-=kills;n.tsf-=aiLoss;
        n.control=Math.Clamp(before.control+delta,0,100);
        if(multiplayer&&n.control is 0 or 100){
            double carry=w.control_fraction[p.node];
            if(n.control==0&&carry<0||n.control==100&&carry>0)w.control_fraction[p.node]=0;
        }
        w.stock.ammo+=ammo;
        w.totals.mbt+=tanks;w.totals.mlrs+=guns;w.totals.beta+=kills;w.totals.tsf+=aiLoss;
        var applied=new WarDelta(p.day==0?w.day:p.day,operation,weight,n.control-before.control,kills,tanks,guns,aiLoss,ammo,impact?.active??0,impact?.sector??0,impact?.flight??0);
        var report=new Report(w.day,p.node,p.kind,p.priority,r.win,r.beta,r.mbt,r.mlrs,aiLoss,ammo,before,Json.Clone(n),p.mission_id,r.sortie_id,null,r.pyrrhic,r.bonus,r.setback,applied);
        w.reports.Add(report);
        if(!multiplayer)w.played.Add(p.node);
        w.player_node=p.node;w.turn++;
        return report;
    }
}
