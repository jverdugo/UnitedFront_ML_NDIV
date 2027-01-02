using System.Net;
using System.Text.RegularExpressions;
using System.Security.Cryptography.X509Certificates;

record Settings(Config director, Scenario? rules=null, bool hosted=false, string address="", int port=5443, int requestsPerMinute=120, bool allowGuests=false, bool telemetryEnabled=false, int telemetryMinutes=30, string minimumClientVersion=Setup.Release, bool lan=false, string lanAddress="", int lanPort=5089, string lanPeers="",string[]? squadrons=null,bool rotateScenarios=false,Dictionary<string,int>? specialHp=null,int maxSquadrons=SquadronBoard.DefaultLimit,int maxSquadronPngKb=SquadronBoard.DefaultPngKb);
sealed class Setup(string root,string state){
    internal static Dictionary<string,int> Health(Dictionary<string,int>? overrides){
        var hp=new Dictionary<string,int>{
            ["aberrant_alpha"]=130,["reaver"]=400,["fort_laser"]=1600,["aberrant_brute"]=280,
            ["artillery"]=300,["spitter"]=250,["tunneler"]=3600
        };
        if(overrides!=null)foreach(var (id,value) in overrides){
            if(!hp.ContainsKey(id)||value<(id=="tunneler"?100:50)||value>20000)
                throw new InvalidDataException("Invalid special BETA or HP outside the allowed range.");
            hp[id]=value;
        }
        return hp;
    }
    public const string Release="0.202.0";
    public static Version? ParseRelease(string? text)=>text is {Length:<=17} && Regex.IsMatch(text,@"\A[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z") ? Version.Parse(text) : null;
    string FileName=>StatePaths.Under(state,"settings.json");
    public string Certificate=>StatePaths.Under(state,"hosted.pfx");
    string Data(string dir,string id)=>StatePaths.Under(root,dir,id+".json");
    string[] Ids(string dir)=>Directory.GetFiles(Path.Combine(root,dir),"*.json").Select(p=>Path.GetFileNameWithoutExtension(p)).ToArray();
    internal static Settings Online(Settings current,Scenario japan){
        var rules=Json.Clone(japan);
        rules.days=90;
        rules.enemy_waves=rules.enemy_waves.Select(v=>(int)(v*1.25)).ToArray();
        return current with{rotateScenarios=false,rules=rules,telemetryEnabled=true,telemetryMinutes=10,
            director=current.director with{scenario="Japan1998",campaign="Online91",mode="multiplayer",
                minutes_per_day=120,grace_minutes=90,final_minutes=90,restart_minutes=30,
                timeout_outcome="discard",reclaim=true,repeat_waves=true,victory_on_clear=false,
                defeat_on_base_loss=false,defeat_on_exhaustion=false}};
    }
    Settings Expanded(Settings current){
        var preset=Online(current,Template("Japan1998Front"));
        return preset with{director=preset.director with{scenario="Japan1998Front",campaign="Front93"},
            minimumClientVersion=Release,rotateScenarios=true};
    }
    public Settings Read(){
        Settings settings=File.Exists(FileName)?Json.Load<Settings>(FileName):new(Json.Load<Config>(Path.Combine(root,"director.json")));
        // Keep existing campaign rules and upgrade the wire version on load.
        return settings with{minimumClientVersion=Release};
    }
    public Scenario Template(string id)=>Json.Load<Scenario>(Data("scenarios",id));
    public Dictionary<string,string> Language(string id){
        var lang=Json.Load<Dictionary<string,string>>(Data("lang","en"));
        foreach(var pair in Json.Load<Dictionary<string,string>>(Data("lang",id)))lang[pair.Key]=pair.Value;
        return lang;
    }
    public Scenario? Alternate(Settings value){
        if(!value.rotateScenarios||value.director.mode!="multiplayer")return null;
        return value.director.scenario switch{
            "Japan1998Front"=>Template("kyoto98"),
            "kyoto98"=>Template("Japan1998Front"),
            _=>throw new InvalidDataException("Rotation requires Japan1998Front or kyoto98.")
        };
    }
    public void Validate(Settings value,Dictionary<string,Terrain> maps,bool checkSave=true){
        SquadronBoard.Names(value.squadrons);
        if(value.maxSquadrons is <8 or >512)throw new InvalidDataException("Choose 8–512 total squadrons.");
        if(value.maxSquadronPngKb is <1 or >1024)throw new InvalidDataException("Choose a squadron PNG limit of 1–1024 KB.");
        Health(value.specialHp);
        if(value.minimumClientVersion!=Release)
            throw new InvalidDataException($"This director requires mod {Release}.");
        if(value.telemetryMinutes is <1 or >1440)throw new InvalidDataException("Telemetry interval must be 1–1440 minutes.");
        var c=value.director;
        c.ValidateMissions();
        if(c.final_minutes is <0 or >1440||c.mode is not ("singleplayer" or "multiplayer")||!Ids("scenarios").Contains(c.scenario)||!Ids("lang").Contains(c.language)||
           !Regex.IsMatch(c.campaign,@"\A[A-Za-z0-9_-]{1,64}\z")||
           c.restart_minutes is <0 or >10080||c.minutes_per_day is <0.05 or >1440||c.grace_minutes is <1 or >1440||c.timeout_outcome is not ("discard" or "failed")||
           !Uri.TryCreate(c.listen,UriKind.Absolute,out var uri)||uri.Port<1||c.listen!=$"http://127.0.0.1:{uri.Port}")
            throw new InvalidDataException("Check campaign ID, clock and local port.");
        var spec=value.rules??Template(c.scenario);
        spec.Validate(maps);
        var alternate=Alternate(value);
        alternate?.Validate(maps);
        if(spec.nodes.Values.Any(n=>n.pos.Any(x=>!double.IsFinite(x)))||spec.mix.Values.Any(v=>v<0)||spec.mix.Values.Sum()<=0)
            throw new InvalidDataException("Check positions and enemy mix.");
        var world=Path.Combine(c.Folder(state),"world.json");
        if(checkSave&&File.Exists(world)){
            var language=Language(c.language);
            var hash=Json.Digest(Json.Encode(new{spec,maps,language}));
            var saved=Json.Parse<Snapshot>(Json.Load<Envelope>(world).body).rules;
            if(saved!=hash&&(alternate==null||saved!=Json.Digest(Json.Encode(new{spec=alternate,maps,language}))&&
                !Campaign.PriorRadioCatalog(saved,alternate,maps,language,c.language))&&!Campaign.PriorRadioCatalog(saved,spec,maps,language,c.language))
                throw new InvalidDataException("Rules differ from this save. Choose a new campaign ID.");
        }
        if(value.requestsPerMinute is <30 or >3600)throw new InvalidDataException("Use 30–3600 requests per minute.");
        if(value.lan)PrivateLan.Validate(value,uri.Port);
        if(!value.hosted)return;
        if(value.port is <1 or >65535||value.port==uri.Port||Uri.CheckHostName(value.address) is not (UriHostNameType.IPv4 or UriHostNameType.Dns))
            throw new InvalidDataException("Use a domain or IPv4 address and a separate HTTPS port.");
        if(!File.Exists(Certificate))throw new InvalidDataException("Install hosted.pfx in the state directory first.");
        using var cert=X509CertificateLoader.LoadPkcs12FromFile(Certificate,Environment.GetEnvironmentVariable("UF_PFX_PASSWORD"));
        if(!cert.HasPrivateKey||!cert.MatchesHostname(value.address)||DateTime.Now<cert.NotBefore||DateTime.Now>cert.NotAfter)
            throw new InvalidDataException("Check certificate name, dates and private key.");
    }
    public async Task Run(Settings current,Dictionary<string,string> players,Dictionary<string,Terrain> maps){
        const string origin="http://127.0.0.1:5090";
        var secret=Json.Random(24);
        var builder=WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(k=>{k.Listen(IPAddress.Loopback,5090);k.Limits.MaxRequestBodySize=256000;});
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        var app=builder.Build();
        object gate=new();
        app.Use(async (ctx,next)=>{
            var req=ctx.Request;
            ctx.Response.Headers.CacheControl="no-store";
            ctx.Response.Headers.ContentSecurityPolicy="default-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            if(req.Host.Value!="127.0.0.1:5090"||req.Scheme!="http"||
                (req.Path.StartsWithSegments("/manage")&&(req.Headers.Authorization.ToString()!="Bearer "+secret||
                    (req.Method!="GET"&&req.Headers.Origin.ToString()!=origin)))){
                ctx.Response.StatusCode=403;return;
            }
            await next();
        });
        foreach(var (path,file,type) in new[]{("/","index.html","text/html"),("/app.js","app.js","text/javascript"),("/app.css","app.css","text/css")})
            app.MapGet(path,()=>Results.File(Path.Combine(root,"Setup",file),type+"; charset=utf-8"));
        app.MapGet("/manage",()=>{
            lock(gate)return Results.Json(new{current,specialHp=Health(current.specialHp),squadronNames=SquadronBoard.Names(current.squadrons),online=Online(current,Template("Japan1998")),expanded=Expanded(current),templates=Ids("scenarios").ToDictionary(id=>id,Template),
                lanAddresses=PrivateLan.Addresses(),languages=Ids("lang"),players=players.Keys.ToArray(),certificate=File.Exists(Certificate)},Json.Opt);
        });
        app.MapPost("/manage/save",async (HttpRequest request)=>{
            try{
                var value=await System.Text.Json.JsonSerializer.DeserializeAsync<Settings>(request.Body,Json.Opt);
                lock(gate){
                    Validate(value!,maps);
                    Json.Store(FileName,Json.Encode(value));
                    current=value!;
                }
                return Results.Ok();
            }catch(InvalidDataException e){return Results.BadRequest(e.Message);}
            catch(Exception e) when(e is ArgumentException or NullReferenceException or System.Text.Json.JsonException or System.Security.Cryptography.CryptographicException){
                return Results.BadRequest("Check scenario fields and PFX password.");
            }
        });
        app.MapPost("/manage/player/{id}/{operation}",(string id,string operation)=>{
            lock(gate){
                if(!Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{1,48}\z")||operation is not ("create" or "rotate" or "revoke")||
                   (operation=="create")==players.ContainsKey(id)||id=="solo"&&operation=="revoke")
                    return Results.BadRequest("Check ID and operation.");
                var updated=new Dictionary<string,string>(players);
                if(operation=="revoke")updated.Remove(id);
                else updated[id]=Json.Random(32);
                Json.Store(StatePaths.Under(state,"players.json"),Json.Encode(updated));
                players=updated;
                return Results.Ok(new{invite=id=="solo"?null:players.GetValueOrDefault(id)});
            }
        });
        Console.WriteLine($"Open {origin} and enter this temporary setup key: {secret}");
        Console.WriteLine("Campaign stopped. Press Ctrl+C after saving, then start normally.");
        await app.RunAsync();
    }
}
