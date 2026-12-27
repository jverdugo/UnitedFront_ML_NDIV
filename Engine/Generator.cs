using System.Security.Cryptography;
using System.Text;

sealed class Generator(Scenario s, Dictionary<string,Terrain> maps, Dictionary<string,string> text, byte[] key) {
    string Sign(string data)=>Json.Hex(HMACSHA256.HashData(key,Encoding.UTF8.GetBytes(data)));
    string T(string id,params int[] values){
        var str=text[id];
        foreach(int v in values){int i=str.IndexOf("%d",StringComparison.Ordinal); if(i<0) throw new InvalidDataException(id);str=str.Remove(i,2).Insert(i,v.ToString());}
        return str;
    }
    public Dictionary<string,Plan> Orders(World w){
        Dictionary<string,Plan> offers=[];
        if(w.outcome!="")return offers;
        foreach(var (id,n) in w.nodes){
            if(n.beta<10||w.discarded.Contains(id)||w.played.Contains(id))continue;
            int p=n.level==4||n.weight==3&&n.control<55?2:n.level>=3||n.weight>=2?1:0;
            string kind=n.control<=0?"Attack":n.level==2||w.stock.ammo<2*s.costs[p]||n.level==1&&w.day%3==0?"Escort":n.level>=3?"Defense":"Attack";
            int cost=kind=="Escort"?Math.Min(4,s.costs[p]):s.costs[p];
            if(w.stock.ammo<cost)continue;
            offers[id]=Build(w,id,n,maps[n.map_id],kind,p,cost);
        }
        return offers;
    }
    Plan Build(World w,string id,Node n,Terrain m,string kind,int priority,int cost){
        int seed=82000000+w.day*10+w.nodes.Keys.ToList().IndexOf(id);
        bool defend=kind=="Defense",escort=kind=="Escort";
        int tanks=Math.Min(n.mbt,new[]{0,4,4,3,2}[n.level]);
        int guns=n.mlrs>0&&w.stock.ammo>=cost+3?1:0;
        cost+=3*guns;
        int npc=s.npc_flights&&n.tsf>=2&&w.stock.ammo>=cost+4?Math.Min(s.flight,n.tsf):0;
        cost+=npc;
        int size=n.level>=3&&n.beta>=40?20:10;
        int groups=Math.Min(n.beta/size,new[]{0,1,2,3,4}[n.level]), enemy=size*groups;
        int seconds=defend?50+groups*18:escort?135+groups*10:150+groups*20;
        var a=m.allies;
        int dir=m.enemy[1]<a[1]?-1:1,side=seed%2==0?1:-1,face=dir<0?0:180;
        int[] Offset(int x,int z)=>[a[0]+side*x,a[1]+dir*z];
        int[] dst=Offset(740,0);
        var place=new Dictionary<string,object>();
        var events=new List<object>();
        void Event(string label,object when,object[][] actions,List<string>? after=null){
            var e=new Dictionary<string,object>{{"id",label},{"when",when},{"do",actions}};
            if(after?.Count>0)e["after"]=after.ToArray();
            events.Add(e);
        }
        object Loss(string of,int pct)=>new{loss=new{of,pct}};
        object Time(int t)=>new{reached="deploy",t};
        var objective=defend?T("hold",seconds):escort?T("trucks"):groups==1?T("single",enemy):T("destroy",enemy,groups);
        if(defend)place["base"]=new{kind="fcp",at=a};
        if(escort)place["convoy"]=new{kind="ally",type="truck",count=3,at=dst,from=a,orders="hold"};
        if(tanks>0)place["armor"]=new{kind="ally",type="mbt",count=tanks,at=Offset(-80,45),orders="hold",face};
        if(guns>0)place["rockets"]=new{kind="ally",type="mlrs",count=guns,at=Offset(120,-100),orders="hold",face};
        Event("contact",Time(1),[["objective",objective],["mark",defend?a:escort?dst:m.enemy,T(defend?"post":escort?"rally":"contact")]]);
        if(guns>0)Event("ufgun",Loss("ally:op_rockets",100),[["objective",objective]]);
        if(defend)Event("breach",Loss("post:op_base",100),[["lose"]]);
        if(escort)Event("convoylost",Loss("ally:op_convoy",100),[["lose"]]);
        for(int i=1;i<=tanks;i++)Event("kya"+i,Loss("ally:op_armor",100*i/tanks),[["objective",$"{T("armor")} {i}/{tanks}  {objective}"]]);
        List<string> complete=[];
        for(int j=0;j<groups;j++){
            int[] pos=escort?Offset(230+j*140,j%2==0?245:-245):j==0?m.enemy:
                defend?Offset(new[]{0,-115,270,-200}[j],new[]{0,60,-120,400}[j]):
                [m.enemy[0]+side*(j%2==0?-430:410),m.enemy[1]-dir*80*j];
            var pack=new Dictionary<string,object>{{"kind","herd"},{"at",pos},{"count",size},{"spread",0.6},{"orders",defend||escort?"advance":"hold"}};
            foreach(var (unit,share) in s.mix)pack[unit]=share;
            if(escort||defend)pack["route"]=new[]{escort?Offset(390,0):a};
            place["pack"+j]=pack;
            if(!escort&&!defend&&j>0)Event("mark"+j,new{t=0},[["mark",pos,T("contact")+" "+(j+1)]],complete);
            for(int k=1;k<=size;k++){
                string label=$"kyb{j}x{k}";
                Event(label,Loss("group:op_pack"+j,100*k/size),[["objective",objective]]);
                if(k==size)complete.Add(label);
            }
        }
        if(npc>0){
            var flight=new Dictionary<string,object>{{"kind","flight"},{"at",Offset(-185,-105)},{"count",npc},{"face",face},{"orders",defend?"hold":escort?"escort":"attack"}};
            if(!defend&&!escort)flight["target"]="pack0";
            place["support"]=flight;
        }
        if(escort)Event("arrived",new{enter=new{who="ally:op_convoy",at=dst,r=100}},[["win"]]);
        else Event(defend?"repelled":"cleared",new{t=0},[["win"]],complete);
        Event(defend?"held":"deadline",Time(seconds),[[defend?"win":"lose"]]);
        var changes=new{place=new{add=place},events};
        var uid=Sign(Json.Encode(new{w.campaign,w.day,id,priority,cost,seed,kind,m,changes}))[..32];
        var title=$"UnitedFront P{3-priority} {n.name} {kind} {uid[..12]}";
        var body=Json.Encode(new{format="ndiv.variant.1",title,seed,m.@base,m.zone,m.grade,changes,
            _uf=new{campaign=w.campaign,mission=uid,issuer="united-front-service",node=id,day=w.day}});
        return new(id,kind,n.level,priority,cost,guns,npc,tanks,enemy,groups,seconds,seed,w.turn,title,uid,Json.Digest(body),body,n.map_id);
    }
}
