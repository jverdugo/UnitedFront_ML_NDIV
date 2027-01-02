sealed partial class Generator {
    // Tunnel geometry and defenders belong to NDIV. No surface placements or wave sets.
    Plan Marrow(World w,string id,Node n,Terrain m,int priority,int cost,int seed,int cycle,string? stream,int level){
        string rank="CBAS"[level-1].ToString();
        bool es=locale=="es";
        string start=cycle%2==0?"rim":"tunnel";
        int depth=400+100*(cycle%4);
        var events=new List<object>{
            new{id="descent",when=new{t=0},@do=new object[][]{
                ["objective",es?"Desciende y elimina al Superior":"Descend and destroy the Superior"]}},
            new{id="breach",when=new{gates=1},@do=new object[][]{
                ["packsay","HQ",es?"Puerta abierta. Cubran la retaguardia.":"Gate breached. Cover your rear."]}},
            new{id="contact",when=new{depth},@do=new object[][]{
                ["surge"],["packsay","HQ",es?"BETA en los túneles. Mantengan la formación.":"Tunnel BETA closing in. Stay together."]}},
            new{id="core",when=new{depth=1500},@do=new object[][]{
                ["objective",es?"Localiza y destruye al Superior":"Find and destroy the Superior"]}},
            new{id="superior_down",when=new{superior="dead"},@do=new object[][]{["win"]}}
        };
        if(level>=3)events.Add(new{id="second_surge",when=new{depth=1200},@do=new object[][]{["surge"]}});
        var changes=new{tunnel_start=start,tunnel_beta=new[]{0.65m,1m,1.35m,1.7m}[level-1],
            tunnel_win="events",weather="clear",time_of_day="day",events};
        var uid=Sign(Json.Encode(new{w.campaign,w.deadline,w.day,id,priority,cost,seed,stream,m,changes}))[..32];
        string title=$"UnitedFront P{3-priority} Black Marrow {uid[..12]}";
        var body=Json.Encode(new{format="ndiv.variant.1",title,seed,m.@base,m.zone,grade="B",changes,
            _uf=new{rank,server_id=ServerId,war_id=w.campaign,expires_at=w.deadline.ToUnixTimeMilliseconds(),
                campaign=w.campaign,mission=uid,issuer="united-front-service",node=id,day=w.day}});
        return new(id,"Attack",level,priority,cost,0,0,0,n.beta,0,0,seed,w.turn,title,uid,Json.Digest(body),body,
            m.id,w.day,w.deadline.ToUnixTimeMilliseconds());
    }
}
