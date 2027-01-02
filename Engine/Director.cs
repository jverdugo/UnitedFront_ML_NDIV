sealed class Director(Scenario s,bool multiplayer=false,Config? cfg=null){
    // Share the node's existing fractional carry across sorties and daily advances.
    internal static int ControlStep(Dictionary<string,double> fractions,string node,int delta,double weight,bool daily){
        double rate=delta>0 ? 0.35 : daily ? 1.5 : 1.0;
        double value=Math.Round(delta*weight*rate+fractions.GetValueOrDefault(node),12);
        int whole=(int)Math.Truncate(value);
        fractions[node]=value-whole;
        return whole;
    }
    int DailyControl(World w,string key,int delta){
        int before=w.nodes[key].control;
        if(cfg?.player_supply!=true)return Math.Clamp(before+delta,0,100);
        int change=ControlStep(w.control_fraction,key,delta,1,true);
        int after=Math.Clamp(before+change,0,100);
        ClearOverflow(w,key,after);
        return after;
    }
    static void ClearOverflow(World w,string key,int control){
        double carry=w.control_fraction.GetValueOrDefault(key);
        if(control==0&&carry<0||control==100&&carry>0)w.control_fraction[key]=0;
    }
    int Contact(int count)=>s.intelligence is {contact_limit:>0} cfgIntel?Math.Min(count,cfgIntel.contact_limit):count;
    bool Limit(World w)=>s.days>0&&w.day>=s.days;
    public void Decide(World w){
        bool baseHeld=w.nodes[s.@base].control>0;
        bool positions=w.held>=s.hold&&baseHeld;
        bool secured=positions&&(w.command?.SuppliedForVictory(w)??true);
        bool cleared=w.nodes.Values.All(n=>n.beta<10)&&
            (! (cfg?.repeat_waves==true&&s.enemy_waves.Any(v=>v>0)))&&!s.enemy_waves.Skip(w.day).Any(v=>v>0);
        bool exhausted=w.stock.mbt+w.stock.mlrs+w.stock.tsf==0&&
            w.nodes.Values.All(n=>n.mbt+n.mlrs+n.tsf==0);
        (w.outcome,w.reason)=w.command!=null&&!baseHeld?("loss","base_lost"):w.held==0?("loss","objectives_lost"):
            cfg?.defeat_on_base_loss==true&&!baseHeld?("loss","base_lost"):
            cfg?.defeat_on_exhaustion==true&&exhausted?("loss","forces_exhausted"):
            (cfg?.victory_on_clear==true||s.days==0)&&cleared&&positions?
                secured?("win","front_cleared"):("loss","convoy_shortage"):
            Limit(w)?secured?("win","objectives_held"):("loss",positions?"convoy_shortage":baseHeld?"insufficient_objectives":"base_lost"):
            ("","");
    }
    // Legacy boards have no personnel pools. Require maneuver and artillery there too.
    readonly bool staffed=s.nodes.Values.Any(n=>n.infantry>0||n.logistics>0);
    internal string Readiness(World w,Theater picture,string id){
        var n=w.nodes[id];
        if(w.phase!="active")return "closedFront";
        if(n.control<60)return "lowControl";
        if(!picture.Supplied(id)||(w.command is {} c?c.sectors[id].Low(n):w.stock.ammo<=0))return "needSupply";
        if(staffed&&n.infantry<400)return "needInfantry";
        if(staffed&&n.logistics<20)return "needTransport";
        if(n.mlrs<2)return "needGuns";
        if(n.mbt<12&&(!s.npc_flights||n.tsf<8))return "needMobile";
        return "groupReady";
    }
    internal Move Column(string id,string dest,Node n)=>new(id,dest,
        n.mbt>=12?Math.Min(10,n.mbt/4):0,0,
        staffed?Math.Min(300,n.infantry/4):0,staffed?Math.Min(12,n.logistics/4):0,
        Math.Clamp(n.mlrs/4,1,3),s.npc_flights&&n.tsf>=8?4:0);
    public List<Move> Intentions(World w){
        List<Move> moves=[];
        if(w.phase!="active")return moves;
        var picture=new Theater(s,w);
        foreach(var (id,n) in w.nodes){
            if(n.beta>=4000&&picture.Threat(id)==4){
                var destinations=n.links.OrderByDescending(k=>w.nodes[k].control).Take((id==s.beach||s.intelligence!=null)&&n.beta>=10000?2:1).ToArray();
                int push=Math.Min(s.transfer,n.beta/(destinations.Length+1));
                foreach(var b in destinations)if(push>=10)moves.Add(new(id,b,0,push));
            }else if(w.command==null&&Readiness(w,picture,id)=="groupReady"){
                var dest=n.links.Where(k=>w.nodes[k].beta>=10&&w.nodes[k].control>0).MinBy(k=>w.nodes[k].control);
                if(dest==null&&cfg?.reclaim==true)dest=n.links.Where(k=>w.nodes[k].beta<10&&w.nodes[k].control<50&&w.nodes[k].mbt==0).MinBy(k=>w.nodes[k].control);
                if(dest!=null)moves.Add(Column(id,dest,n));
            }
        }
        if(w.command!=null)moves.AddRange(w.command.Due(w));
        return moves;
    }
    // Change the graph only at the unreserved day boundary, after combat.
    internal void Reconcile(World w,Front f,ISet<string>? deployed=null){
        bool launched=false;
        foreach(var (id,d) in s.detachments.OrderByDescending(x=>x.Value.raid?w.nodes[x.Value.link].beta:0)){

            var home=w.nodes[d.source];
            var other=w.nodes[d.link];
            if(w.nodes.TryGetValue(id,out var field)){
                if(deployed?.Contains(id)==true)continue;
                if(field.beta>d.close_beta&&w.day+1-field.opened_day<d.days)continue;
                home.mbt+=field.mbt;home.mlrs+=field.mlrs;home.tsf+=field.tsf;
                home.support+=field.support;home.infantry+=field.infantry;home.logistics+=field.logistics;home.aircraft+=field.aircraft;
                if(d.raid&&field.beta>d.close_beta)
                    home.integrity=Math.Max(0,home.integrity-(field.control<50?50:25));
                home.beta+=field.beta;home.ammo+=field.ammo;
                home.control=(home.control*(100-d.share_percent)+field.control*d.share_percent+50)/100;
                home.links=home.links.Where(k=>k!=id).ToArray();
                other.links=other.links.Where(k=>k!=id).ToArray();
                if(w.player_node==id)w.player_node=d.source;
                w.command?.Merge(id,d.source);
                w.nodes.Remove(id);
                w.recon_until.Remove(id);
                w.control_fraction.Remove(id);
                f.closed.Add(id);
            }else if(d.raid?!launched&&home.control>0&&home.integrity>0&&
                Math.Max(other.beta,home.beta)>=d.open_beta:home.beta>=d.open_beta){
                var donor=d.raid&&other.beta>home.beta?other:home;
                if(d.raid)launched=true;
                int Split(ref int value,bool enemy=false){
                    int part=(int)((long)(enemy?Contact(value):value)*d.share_percent/100);
                    value-=part;
                    return part;
                }
                w.nodes[id]=new Node{name=d.name,icon=d.icon,objective=false,opened_day=w.day+1,
                    map_id=d.map_id==""?home.map_id:d.map_id,pos=d.pos,weight=1,control=home.control,
                    links=[d.source,d.link],defending=d.raid?d.source:null,
                    support=Split(ref home.support),infantry=Split(ref home.infantry),logistics=Split(ref home.logistics),
                    beta=Split(ref donor.beta,true),mbt=Split(ref home.mbt),
                    mlrs=Split(ref home.mlrs),tsf=Split(ref home.tsf),ammo=Split(ref home.ammo)};
                w.command?.Split(id,d.source,donor==home?d.source:d.link,w.nodes[id],donor.beta+w.nodes[id].beta,d.share_percent);
                home.links=[..home.links,id];
                other.links=[..other.links,id];
                f.opened.Add(id);
            }
        }
    }
    public void Advance(World w,ISet<string>? deployed=null){
        if(w.outcome!="")return;
        if(w.command!=null&&w.nodes[s.@base].control<=0){Decide(w);return;}
        var f=new Front{day=w.day,moves=Intentions(w)};
        var stock=w.stock;
        var coast=w.nodes[s.beach];
        if(s.enemy_waves.Length>0&&(w.day<=s.enemy_waves.Length||cfg?.repeat_waves==true)){
            f.wave=s.enemy_waves[(w.day-1)%s.enemy_waves.Length]/(coast.control>=65?4:1);
            coast.beta+=f.wave;w.command?.Wave(s.beach,f.wave);
        }
        foreach(var m in f.moves){
            var a=w.nodes[m.from]; var b=w.nodes[m.to];
            if(m.beta>0)w.command?.MoveEnemy(m,w);else w.command?.March(m,w);
            m.Transfer(a,b);
        }
        if(w.day>s.storm_days&&w.nodes[s.@base].control>=40){
            f.supply=Json.Clone(s.income);
            if(w.command!=null)f.supply.ammo=Math.Clamp(Command.AmmoLimit(s)-stock.ammo,0,s.income.ammo);
            stock.support+=s.income.support;stock.infantry+=s.income.infantry;stock.logistics+=s.income.logistics;stock.aircraft+=s.income.aircraft;
            stock.mbt+=s.income.mbt;stock.mlrs+=s.income.mlrs;stock.ammo+=f.supply.ammo;stock.tsf+=s.income.tsf;
        }
        // Headquarters engineers can restore dispatch even while the relay is down.
        var hq=w.nodes[s.@base];
        if(hq.facility!=null&&hq.integrity<50&&hq.control>=50&&hq.beta<1000&&
            !w.nodes.Values.Any(x=>x.defending==s.@base)&&stock.logistics>0){
            stock.logistics--;hq.logistics++;hq.integrity+=10;
        }
        var theater=new Theater(s,w);
        w.command?.Deliver(w,s,theater);
        // Pause the convoy clock if the front has no eligible surface operations.
        int overdue=0;
        if(w.command is {} logistics){
            if(!Command.ActiveFront(w))logistics.convoyUntil++;
            else overdue=Math.Max(0,w.day-logistics.convoyUntil);
        }
        int Control(string k,Node n,int delta){
            if(overdue==0||n.opened_day>0)return DailyControl(w,k,delta);
            // Supply failure halts automatic gains. Exposed sectors retreat faster.
            int erosion=1+(overdue>4&&(n.beta>=10||!theater.Supplied(k))?1:0)+(overdue>10?1:0);
            int after=Math.Min(DailyControl(w,k,Math.Min(0,delta)),Math.Max(0,n.control-erosion));
            ClearOverflow(w,k,after);
            return after;
        }
        var ordered=w.nodes.Keys.OrderByDescending(k=>w.nodes[k].weight*30+Contact(w.nodes[k].beta)/100-4*w.nodes[k].mbt/10).ToArray();
        var focus=ordered.OrderByDescending(k=>w.command?.orders.Any(o=>o.column.to==k&&o.role=="Defense")==true).FirstOrDefault(k=>theater.Supplied(k)&&w.nodes[k].control>0&&w.nodes[k].beta>=10);
        if(s.intelligence!=null&&s.nodes.Values.Any(n=>n.facility!=null)){
            // Deliver reserve replacements along the connected tree. Record the last leg.
            foreach(var k in ordered.OrderByDescending(k=>w.nodes[k].defending!=null)){
                var n=w.nodes[k];
                if(!theater.Supplied(k))continue;
                var upstream=theater[k].upstream;
                if(upstream!=""&&n.logistics<4&&(n.beta>=1000||n.facility!=null)){
                    var relay=w.nodes[upstream];
                    int dispatch=Math.Clamp(relay.logistics-4,0,Math.Min(2,4-n.logistics));
                    if(dispatch>0){
                        relay.logistics-=dispatch;n.logistics+=dispatch;
                        f.deliveries.Add(new(upstream,k,0,dispatch,0));
                    }
                }
                int trucks=Math.Min(stock.logistics,Math.Clamp((n.facility!=null?12:4)-n.logistics,0,3));
                stock.logistics-=trucks;n.logistics+=trucks;
                if(n.facility!=null&&n.beta<1000&&n.logistics>0&&n.control>=50&&
                    !w.nodes.Values.Any(x=>x.defending==k))n.integrity=Math.Min(100,n.integrity+10);
                int troops=Math.Min(stock.infantry,Math.Clamp((n.facility!=null?400:100)-n.infantry,0,n.logistics>0?80:0));
                int planes=n.facility=="airfield"&&Theater.Operational(n)?Math.Min(stock.aircraft,Math.Clamp(12-n.aircraft,0,2)):0;
                stock.infantry-=troops;n.infantry+=troops;stock.aircraft-=planes;n.aircraft+=planes;
                if(trucks+troops+planes>0)f.deliveries.Add(new(theater[k].upstream,k,troops,trucks,planes));
            }
        }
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
                if(w.command is {} rearArea){var rest=rearArea.sectors[k];rest.fatigue=Math.Max(0,rest.fatigue-8);}
                if(n.mbt>0||n.infantry>=100&&n.logistics>0){
                    int support=cfg?.reclaim==true&&stock.ammo>0?n.links.Count(k=>w.nodes[k].mbt>=10&&w.nodes[k].control>=50):0;
                    n.control=Control(k,n,4+2*support);
                }else if(overdue>0)n.control=Control(k,n,0);
                continue;
            }
            int cost=2+n.mlrs/6;
            var depot=w.command?.sectors[k];
            bool supplied=(depot!=null?n.ammo>=cost:theater.Supplied(k)&&stock.ammo>=cost)&&(n.mbt>0||n.infantry>=100&&n.logistics>0);
            if(supplied&&depot==null)stock.ammo-=cost;
            bool air=(depot!=null?n.control>0:theater.Supplied(k))&&s.npc_flights&&n.tsf>=2&&(depot!=null?depot.fuel>=depot.Fuel(n)&&n.ammo>=depot.Ammo(n):stock.ammo>=4);
            if(air&&depot==null)stock.ammo-=4;
            int power=(int)((n.mbt*.2+n.mlrs*5.0/6)*(supplied?1:.35))+(air?Math.Min(n.tsf,s.flight)*3:0);
            int pressure=(Contact(n.beta)+999)/1000;
            if(s.intelligence!=null){
                // Concentrated laser screens reduce air support. Confirmed reconnaissance offsets surprise.
                if(air&&(depot!=null?depot.enemy.GetValueOrDefault("laser")>=8:n.beta>=10000))power=Math.Max(0,power-Math.Min(n.tsf,s.flight));
                if(theater[k].confidence==0&&n.beta>=3000)pressure++;
                if(theater[k].confidence==2)power+=Math.Min(3,power/5);
            }
            if(depot!=null)w.command!.Fight(n,depot,ref power,ref pressure);
            if(n.infantry>0||n.logistics>0||n.facility!=null||n.defending!=null){
                power+=Math.Min(6,n.infantry/100)*(Theater.Operational(n)&&n.facility!=null?2:1);
                if(n.logistics==0)power=power*2/3;
                int strain=Math.Max(0,pressure-power/4);
                int troops=Math.Min(n.infantry,strain*(n.support>0?24:8)),trucks=Math.Min(n.logistics,n.support>0?strain:strain/3);
                int rear=Math.Min(n.support,strain*4);
                n.support-=rear;
                int planes=Math.Min(n.aircraft,strain/5);
                n.infantry-=troops;n.logistics-=trucks;n.aircraft-=planes;
                foreach(var u in new[]{f.losses,w.totals}){
                    u.support+=rear;u.infantry+=troops;u.logistics+=trucks;u.aircraft+=planes;
                }
            }
            int dead=Math.Min(Contact(n.beta),power*100);
            int lost=Math.Clamp((int)Math.Ceiling((pressure-power/4.0)*2.5),0,n.mbt);
            int guns=lost>=15?Math.Min(6,n.mlrs):0;
            int tsf=air&&pressure>=9?Math.Min(n.tsf,s.flight):0;
            int delta=Math.Clamp((int)Math.Round(power*.45-pressure*1.8),-32,6);
            if(w.played.Contains(k))delta/=2;
            int before=n.control;
            n.control=Control(k,n,delta);
            w.command?.Attrition(k,dead,n.beta);
            n.beta-=dead;n.mbt-=lost;n.mlrs-=guns;n.tsf-=tsf;
            f.battles.Add(new(k,lost,guns,tsf,dead,n.control-before,air,supplied));
            foreach(var u in new[]{f.losses,w.totals}){
                u.mbt+=lost;u.mlrs+=guns;u.tsf+=tsf;u.beta+=dead;
            }
        }
        if(!Limit(w)&&w.held>0&&(w.command==null||hq.control>0))Reconcile(w,f,deployed);
        // A returning detachment can change control. Use final ownership for the shift.
        w.command?.Produce(w,s);
        foreach(var key in w.recon_until.Where(x=>x.Value<=w.day).Select(x=>x.Key).ToArray())w.recon_until.Remove(key);
        w.front=f;w.history.Add(f);if(w.history.Count>(w.command==null?7:90))w.history.RemoveAt(0);
        w.contributions.Clear();w.discarded.Clear();w.played.Clear();w.turn++;
        Decide(w);
        if(w.outcome==""){w.day++;w.command?.Plan(w,s);}
    }
    public Report Settle(World w,Plan p,Result r,Impact? impact=null){
        var n=w.nodes[p.node];
        var origin=p.issue?.source??p.node;
        var formation=w.nodes[origin];
        if(w.outcome!=""||(!multiplayer&&w.played.Contains(p.node))||r.mission_id!=p.mission_id||r.file_hash!=p.file_hash||
           r.mbt<0||r.mbt>p.mbt||r.mlrs<0||r.mlrs>p.guns||r.beta<0||r.beta>p.beta||
           r.flight_kills<0||r.flight_kills>p.beta||r.beta<r.flight_kills||multiplayer&&r.beta!=r.flight_kills||
           (!multiplayer&&(w.stock.ammo<p.cost||p.npc>formation.tsf))||r.pyrrhic&&!r.win)throw new InvalidOperationException("Invalid or stale result");
        var before=Json.Clone(n);
        int effect=s.priorities[p.priority];
        if(r.pyrrhic)effect=Math.Max(1,effect/4);
        int delta=(r.win?effect:-effect)+(int)Math.Round(8.0*Math.Min(r.beta,1000)/Math.Min(p.beta,1000))-3*r.mbt;
        bool convoy=(p.kind=="Escort"||p.wall_delivery)&&r.win&&!r.pyrrhic;
        // Salvaged ammunition follows the same participation rate as a delivery.
        // Only a real convoy can extend the campaign deadline.
        int salvage=w.command!=null&&p.level==4&&r.win&&!r.pyrrhic?4:0;
        int ammo=(convoy?s.delivery:0)+salvage-p.cost;
        // The kit reports no reliable per-NPC pilot losses. Model attrition of this AI flight only.
        int aiLoss=r.pyrrhic?Math.Min(p.npc,1):r.win?0:Math.Min(p.npc,1+p.priority);
        int kills=r.beta,tanks=r.mbt,guns=r.mlrs;
        int operation=1;
        double weight=1;
        int localAmmo=p.issue?.ammo??0,localFuel=p.issue?.fuel??0,reserveFuel=p.issue?.reserveFuel??0;
        if(multiplayer||impact!=null){
            // Apply the sortie to the current front, never restore its launch snapshot.
            kills=Math.Min(kills,n.beta);
            tanks=Math.Min(tanks,formation.mbt);
            guns=Math.Min(guns,formation.mlrs);
            aiLoss=Math.Min(aiLoss,formation.tsf);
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
            if(cfg?.player_supply!=true)delta=Scale(w.control_fraction,p.node,delta);
            var carry=w.resource_fraction;
            kills=Scale(carry,p.node+"/beta",kills,n.beta);
            tanks=Scale(carry,origin+"/mbt",tanks,formation.mbt);
            guns=Scale(carry,origin+"/mlrs",guns,formation.mlrs);
            aiLoss=Scale(carry,origin+"/tsf",aiLoss,formation.tsf);
            if(p.issue!=null&&w.command is {} supply){
                localAmmo=Scale(carry,origin+"/ammo",localAmmo,formation.ammo);
                localFuel=Scale(carry,origin+"/fuel",localFuel,supply.sectors[origin].fuel);
                reserveFuel=Scale(carry,"hq/fuel",reserveFuel,supply.fuel);
            }
            int cost=Scale(carry,"cost",p.cost,w.stock.ammo);
            int delivery=convoy?Scale(carry,"delivery",s.delivery):0;
            ammo=delivery+(salvage>0?Scale(carry,"rankAmmo",salvage):0)-cost;
        }
        formation.mbt-=tanks;formation.mlrs-=guns;formation.tsf-=aiLoss;n.beta-=kills;
        if(p.issue!=null&&w.command is {} command){
            var depot=command.sectors[origin];
            formation.ammo=Math.Max(0,formation.ammo-localAmmo);
            depot.fuel=Math.Max(0,depot.fuel-localFuel);
            command.fuel=Math.Max(0,command.fuel-reserveFuel);
        }
        if(cfg?.player_supply==true)delta=ControlStep(w.control_fraction,p.node,delta,weight,false);
        n.control=Math.Clamp(before.control+delta,0,100);
        if(multiplayer||cfg?.player_supply==true)ClearOverflow(w,p.node,n.control);
        if(convoy)w.command?.Escort(w.day);
        w.stock.ammo+=ammo;
        w.totals.mbt+=tanks;w.totals.mlrs+=guns;w.totals.beta+=kills;w.totals.tsf+=aiLoss;
        var applied=new WarDelta(p.day==0?w.day:p.day,operation,weight,n.control-before.control,kills,tanks,guns,aiLoss,ammo,impact?.active??0,impact?.sector??0,impact?.flight??0,impact?.loadout);
        var report=new Report(w.day,p.node,p.kind,p.priority,r.win,r.beta,r.mbt,r.mlrs,aiLoss,ammo,before,Json.Clone(n),p.mission_id,r.sortie_id,null,r.pyrrhic,r.bonus,r.setback,applied,p.file_hash,depotAmmo:localAmmo,depotFuel:localFuel);
        if(s.intelligence is {} intel && r.win){
            int duration=r.pyrrhic?1:intel.sortie_days+(r.bonus?1:0);
            w.recon_until[p.node]=Math.Max(w.recon_until.GetValueOrDefault(p.node),w.day+duration-1);
        }
        if(p.cull && r.intercepted){
            if(r.win){
                // One interception per sortie, independent of pilot count and participation weight.
                decimal credit=r.pyrrhic ? cfg?.reaver_pyrrhic_percent??Config.CullPyrrhic : cfg?.reaver_win_percent??Config.CullVictory;
                w.reaver_pressure=Math.Max(0,w.reaver_pressure-credit);
            }
            report=report with{cull_complete=true};
        }
        w.reports.Add(report);
        if(!multiplayer)w.played.Add(p.node);
        w.player_node=p.node;w.turn++;
        return report;
    }
}
