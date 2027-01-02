// A sortie draws from one formation. Keep the source on the lease so that
// debriefs, retries and delayed reports never charge the target for relief.
record SupportIssue(string source,int ammo,int fuel,int reserveFuel,string reason);
sealed partial class Generator {
    (int tanks,int guns,int npc,SupportIssue issue,int reserveAmmo) Support(World w,string id,Theater picture,int cost){
        var c=w.command!;
        var target=w.nodes[id];
        (int tanks,int guns,int npc,SupportIssue issue,int reserveAmmo) Issue(string key){
            var n=w.nodes[key];
            var d=c.sectors[key];
            bool relief=key!=id;
            bool connected=!relief&&picture.Supplied(key);
            int ammo=n.ammo+(connected?Math.Max(0,w.stock.ammo-cost):0);
            int fuel=d.fuel+(connected?c.fuel:0);
            int rounds=0,gas=0,tanks=0,guns=0,npc=0;
            // Dispatch the smallest viable group of each arm before expanding.
            if(n.control>0){
                if(s.npc_flights&&n.tsf>=2&&s.flight>=2&&fuel>=1&&ammo>=1){
                    npc=2;rounds++;gas++;
                }
                if(n.mbt>0&&fuel>gas&&ammo>rounds){
                    tanks=Math.Min(2,n.mbt);rounds++;gas++;
                }
                if(missions.artillery_support&&n.mlrs>0&&ammo-rounds>=2&&fuel>gas){
                    guns=1;rounds+=2;gas++;
                }
                if(!relief){
                    if(npc>0&&fuel>gas&&ammo>rounds&&Math.Min(n.tsf,s.flight)>2){
                        npc=Math.Min(4,Math.Min(n.tsf,s.flight));rounds++;gas++;
                    }
                    if(tanks>0&&n.mbt>2&&fuel>gas&&ammo>rounds){
                        tanks=Math.Min(4,n.mbt);rounds++;gas++;
                    }
                    if(guns>0&&n.mlrs>1&&ammo-rounds>=2&&fuel>gas){
                        guns++;rounds+=2;gas++;
                    }
                }
            }
            bool limited=npc<(s.npc_flights&&n.tsf>=2?Math.Min(s.flight,n.tsf):0)||
                tanks<Math.Min(4,n.mbt)||guns<(missions.artillery_support?Math.Min(n.mlrs,2):0);
            string reason=relief?"relief":n.control<=0?"lost":!limited&&rounds==0?"absent":
                limited?(ammo-rounds<=fuel-gas?"ammo":"fuel"):!connected?"isolated":
                rounds>n.ammo||gas>d.fuel?"reserve":"local";
            return (tanks,guns,npc,new(key,Math.Min(n.ammo,rounds),Math.Min(d.fuel,gas),
                Math.Max(0,gas-d.fuel),reason),Math.Max(0,rounds-n.ammo));
        }
        var local=Issue(id);
        if(local.tanks+local.guns+local.npc>0)return local;
        return target.links.Where(k=>Command.CanDispatch(w.nodes[k])&&w.nodes[k].logistics>0)
            .Order(StringComparer.Ordinal).Select(Issue).Where(a=>a.tanks+a.guns+a.npc>0)
            .OrderByDescending(a=>a.tanks+a.guns+a.npc).FirstOrDefault(local);
    }
}
