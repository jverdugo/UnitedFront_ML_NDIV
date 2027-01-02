using System.Threading.RateLimiting;
using System.Net;
using System.Text.RegularExpressions;
Formations.Validate();
var root=AppContext.BaseDirectory;
var stateRoot=StatePaths.Root(Environment.GetEnvironmentVariable("UF_STATE")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UnitedFront"));
Directory.CreateDirectory(stateRoot);
var setup=new Setup(root,stateRoot);
var settings=setup.Read();
var modeArg=Array.IndexOf(args,"--mode");
if(modeArg>=0){
    if(modeArg+1>=args.Length||args[modeArg+1] is not ("singleplayer" or "multiplayer"))
        throw new ArgumentException("Use --mode singleplayer or --mode multiplayer");
    settings=settings with{lan=settings.lan && args[modeArg+1]=="multiplayer",director=settings.director with{mode=args[modeArg+1]}};
}
if(args.Contains("--front93")){
    settings=settings with{hosted=false,lan=false,rules=setup.Template("Japan1998Front"),
        director=settings.director with{mode="singleplayer",scenario="Japan1998Front",campaign="Front93"}};
}
// Activate strategic simulation for existing profiles as well as new campaigns.
settings=settings with{director=settings.director with{strategic=true,defeat_on_base_loss=true}};
var cfg=settings.director;
foreach(var id in new[]{cfg.scenario,cfg.campaign,cfg.language})
    if(!Regex.IsMatch(id,"^[A-Za-z0-9_-]{1,64}$"))throw new InvalidDataException("Invalid identifier");
var maps=Directory.GetFiles(Path.Combine(root,"maps"),"*.json").Order().Select(Json.Load<Terrain>).ToDictionary(m=>m.id);
if(args.Contains("--strategic-test")){
    foreach(var file in Directory.GetFiles(Path.Combine(root,"scenarios"),"*.json")){
        var id=Path.GetFileNameWithoutExtension(file);
        StrategicChecks.Run(StatePaths.Under(stateRoot,"sim-"+Json.Random()),new Config(id,10,strategic:true,restart_minutes:0,player_supply:false),
            setup.Template(id),maps,setup.Language(cfg.language),DateTimeOffset.UtcNow);
    }
    return;
}
if(args.Contains("--self-test")){Checks.Run(root,maps,setup.Language(cfg.language));return;}
using var hostLock=File.Open(StatePaths.Under(stateRoot,"host.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
if(args.Contains("--apply-online91")){
    if(modeArg>=0||args.Contains("--setup"))throw new ArgumentException("Run the preset command separately.");
    var previous=Path.Combine(cfg.Folder(stateRoot),"world.json");
    if(File.Exists(previous)&&Json.Parse<Snapshot>(Json.Load<Envelope>(previous).body).leases.Count>0)
        throw new InvalidOperationException("Finish outstanding operations before switching campaigns.");
    var updated=Setup.Online(settings,setup.Template("Japan1998"));
    setup.Validate(updated,maps);
    Json.Store(StatePaths.Under(stateRoot,"settings.json"),Json.Encode(updated));
    Console.WriteLine("Online91 configured. Start the director to play.");
    return;
}
var folder=cfg.Folder(stateRoot);
Directory.CreateDirectory(stateRoot);
var tokensPath=StatePaths.Under(stateRoot,"players.json");
if(!File.Exists(tokensPath))Json.Store(tokensPath,Json.Encode(new Dictionary<string,string>{{"solo",Json.Random(32)}}));
var tokens=Json.Load<Dictionary<string,string>>(tokensPath);
if(tokens.Values.Any(x=>x.Length<32)||tokens.Values.Distinct().Count()!=tokens.Count)throw new InvalidDataException("Use unique long player tokens");
var playerOption=Array.IndexOf(args,"--add-player");
if(playerOption>=0){
    if(playerOption+1>=args.Length||!Regex.IsMatch(args[playerOption+1],"^[A-Za-z0-9_-]{1,48}$")||tokens.ContainsKey(args[playerOption+1]))throw new InvalidDataException("Choose a new player ID");
    var id=args[playerOption+1];
    tokens.Add(id,Json.Random(32));
    Json.Store(tokensPath,Json.Encode(tokens));
    Json.Store(StatePaths.Under(stateRoot,"invite-"+id+".token"),tokens[id]);
    Console.WriteLine("Private invite saved in the service state directory.");
    return;
}
if(args.Contains("--setup")){await setup.Run(settings,tokens,maps);return;}
var lang=setup.Language(cfg.language);
var scenario=settings.rules??setup.Template(cfg.scenario);

// Campaign verifies the signed primary or recovery copy before accepting the rules.
setup.Validate(settings,maps,checkSave:false);
if(args.Contains("--upgrade-save")){
    if(args.Length!=1||!File.Exists(StatePaths.Under(folder,"world.json")))
        throw new InvalidOperationException("Run --upgrade-save alone with an existing campaign.");
    using var upgrade=new Campaign(folder,cfg,scenario,maps,lang,DateTimeOffset.UtcNow,null,settings.squadrons,setup.Alternate(settings),settings.specialHp,settings.maxSquadrons,settings.maxSquadronPngKb);
    upgrade.Checkpoint();
    Console.WriteLine("Verified and checkpointed campaign day "+upgrade.World.day);
    return;
}
var url=new Uri(cfg.listen);
if(tokens.TryGetValue("solo",out var solo)){
    Json.Store(StatePaths.Under(stateRoot,"solo.token"),solo);
    Json.Store(StatePaths.Under(stateRoot,$"solo-{url.Port}.token"),solo);
}
var metrics=settings.telemetryEnabled?new ServerTelemetry(stateRoot,cfg.mode,settings.telemetryMinutes):null;
using var service=new Campaign(folder,cfg,scenario,maps,lang,DateTimeOffset.UtcNow,metrics,settings.squadrons,setup.Alternate(settings),settings.specialHp,settings.maxSquadrons,settings.maxSquadronPngKb);
using var tlsMetrics=settings.hosted && metrics!=null?HostedTls.Listen(metrics):null;
var builder=WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(k=>{
    k.Limits.MaxRequestBodySize=16384;
    k.Listen(IPAddress.Loopback,url.Port);
    if(settings.lan)k.Listen(IPAddress.Parse(settings.lanAddress),settings.lanPort);
    if(settings.hosted){
        void Tls(Microsoft.AspNetCore.Server.Kestrel.Core.ListenOptions l)=>l.UseHttps(o=>HostedTls.Configure(o,setup.Certificate));
        if(settings.address=="127.0.0.1")k.Listen(IPAddress.Loopback,settings.port,Tls);
        else k.ListenAnyIP(settings.port,Tls);
    }
});
builder.Logging.SetMinimumLevel(LogLevel.Warning);
var byToken=tokens.ToDictionary(p=>"Bearer "+p.Value,p=>p.Key);
builder.Services.AddRateLimiter(options=>{
    options.RejectionStatusCode=429;
    options.GlobalLimiter=PartitionedRateLimiter.Create<HttpContext,string>(ctx=>
        RateLimitPartition.GetFixedWindowLimiter(Pilot(ctx).StartsWith("guest:")?"ip:"+ctx.Connection.RemoteIpAddress:Pilot(ctx),_=>new FixedWindowRateLimiterOptions{
            PermitLimit=settings.requestsPerMinute,Window=TimeSpan.FromMinutes(1),QueueLimit=0
        }));
});
builder.Services.AddResponseCompression(options=>{
    options.EnableForHttps=true;
    options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
});
var app=builder.Build();
object gate=new();
if(metrics!=null)app.Use(metrics.Measure);
app.Use(async (ctx,next)=>{
    var token=ctx.Request.Headers.Authorization.ToString();
    var name=byToken.GetValueOrDefault(token);
    if(settings.hosted && settings.allowGuests && ctx.Request.IsHttps && ctx.Connection.LocalPort==settings.port){
        if(token.StartsWith("Bearer pilot2.",StringComparison.Ordinal)){
            name=service.PilotOwner(token[7..]);
        }else if(HttpMethods.IsGet(ctx.Request.Method) && IsBoard(ctx) &&
                 ctx.Request.Headers["X-UF-Register"]=="2" &&
                 Regex.IsMatch(token,@"\ABearer (guest\.register|guest\.[a-f0-9]{64}|pilot\.[a-f0-9]{32}\.[a-f0-9]{64})\z")){
            string issued;
            lock(gate)issued=service.IssuePilot(token=="Bearer guest.register"?null:token[7..]);
            if(issued!=""){
                ctx.Response.Headers["X-UF-Pilot"]=issued;
                ctx.Response.Headers.CacheControl="no-store";
                name=service.PilotOwner(issued);
            }
        }
    }
    if(settings.lan && ctx.Connection.LocalPort==settings.lanPort){
        if(!PrivateLan.Allows(settings,ctx.Connection.RemoteIpAddress)||
           !Regex.IsMatch(token,@"\ABearer lan\.[a-f0-9]{64}\z")){
            ctx.Response.StatusCode=403;return;
        }
        name="guest:"+Json.Digest(token);
    }else if(name==null || (ctx.Connection.LocalPort!=url.Port && (!settings.hosted || !ctx.Request.IsHttps || name=="solo"))){ctx.Response.StatusCode=401;return;}
    ctx.Items["pilot"]=name;
    bool practice=ctx.Request.Headers["X-UF-Mode"]=="practice";
    if(practice!=(ctx.Request.Path=="/v1/practice/board")||practice&&!HttpMethods.IsGet(ctx.Request.Method)){
        ctx.Response.StatusCode=403;
        return;
    }
    // Allow one Base64 RGBA thumbnail plus the creation fields on this route only.
    if(HttpMethods.IsPost(ctx.Request.Method)&&ctx.Request.Path=="/v1/squadron"&&
        ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is {IsReadOnly:false} bodyLimit)
        bodyLimit.MaxRequestBodySize=52*1024;
    try{await next();}catch(InvalidOperationException e) when(!ctx.Response.HasStarted){
        ctx.Response.StatusCode=409;await ctx.Response.WriteAsJsonAsync(new{error=e.Message});
    }
});
app.UseRateLimiter();
app.Use(async (ctx,next)=>{
    ctx.Response.Headers["X-UF-Director"]=Setup.Release;
    ctx.Response.Headers["X-UF-Min-Client"]=Setup.Release;
    var client=ctx.Request.Headers["X-UF-Client"].ToString();
    if(client!=Setup.Release){
        ctx.Response.StatusCode=409;
        return;
    }
    await next();
});
app.UseWhen(ctx=>(ctx.Request.IsHttps||settings.lan&&ctx.Connection.LocalPort==settings.lanPort) && IsBoard(ctx),
    branch=>branch.UseResponseCompression());
static bool IsBoard(HttpContext ctx)=>ctx.Request.Path=="/v1/board"||ctx.Request.Path=="/v1/practice/board";
// A dedicated GET-only connection also fails closed against older Directors.
app.MapGet("/v1/practice/board",(HttpContext ctx,string? known,string? mission,string? request)=>{
    ctx.Response.Headers.CacheControl="no-store";
    if(ctx.Request.Query.Keys.Any(k=>k is not ("known" or "mission" or "request")))
        return Results.BadRequest();
    lock(gate)return Results.Json(service.Board(Pilot(ctx),DateTimeOffset.UtcNow,known,
        practice:true,mission:mission,request:request),Json.Opt);
});
string Pilot(HttpContext ctx)=>(string)ctx.Items["pilot"]!;
app.MapPost("/v1/accept",(HttpContext ctx,AcceptRequest request)=>{
    lock(gate)return Results.Json(service.Accept(Pilot(ctx),request.mission_id??"",DateTimeOffset.UtcNow,request.request_id,request.metal_cloud),Json.Opt);
});
app.MapPost("/v1/team",(HttpContext ctx,TeamRequest request)=>{
    lock(gate){
        var owner=Pilot(ctx);
        if(request.action=="share")service.RequireDispatch(owner,request.mission_id);
        return Results.Json(service.Team(owner,request,DateTimeOffset.UtcNow),Json.Opt);
    }
});
// Local preferences never enter the shared roster. No target ID is collected.
app.MapPost("/v1/squadron/visibility",(HttpContext ctx,bool hidden)=>{
    metrics?.SquadronVisibility(Pilot(ctx),hidden);
    return Results.NoContent();
});
app.MapGet("/v1/squadron/patches",(string war,int[] ids)=>{
    lock(gate)return Results.Json(service.SquadronPatches(war,ids),Json.Opt);
});
// Order complete creation requests at admission, before contending for the campaign lock.
// Reviewing a name never reserves a slot. A failed request always releases its successor.
Task lastCreation=Task.CompletedTask;
app.MapPost("/v1/squadron",async (HttpContext ctx,SquadronRequest request)=>{
    TaskCompletionSource? turn=null;
    if(request.create!=null){
        turn=new(TaskCreationOptions.RunContinuationsAsynchronously);
        await Interlocked.Exchange(ref lastCreation,turn.Task);
    }
    try{
        var owner=Pilot(ctx);
        lock(gate){
            try{
                return Results.Json(service.Squadron(owner,request,DateTimeOffset.UtcNow),Json.Opt);
            }catch(InvalidOperationException ex) when(ex.Message=="squadron_full"){
                return Results.Json(new{error=ex.Message,squadrons=service.CurrentRoster(owner)},Json.Opt,statusCode:409);
            }
        }
    }finally{turn?.SetResult();}
});
app.MapGet("/v1/board",(HttpContext ctx,string? known,long? roster)=>{
    lock(gate)return Results.Json(service.Board(Pilot(ctx),DateTimeOffset.UtcNow,known,roster),Json.Opt);
});
app.MapPost("/v1/presence",(HttpContext ctx)=>{
    lock(gate)service.Pulse(Pilot(ctx),DateTimeOffset.UtcNow);
    return Results.NoContent();
});
app.MapPost("/v1/claim",(HttpContext ctx,Claim claim)=>{
    lock(gate){
        try{
            var owner=Pilot(ctx);
            service.RequireDispatch(owner,claim.mission_id);
            var l=service.Reserve(owner,claim,DateTimeOffset.UtcNow);
            return Results.Ok(new{l.sortie,l.expires});
        }
        catch(InvalidOperationException ex){
            metrics?.Event(service.World,"claim_rejected",detail:ex.Message switch{
                "Board closed"=>"board_closed","Pilot already deployed"=>"already_deployed",
                "Offer unavailable"=>"offer_unavailable",_=>"claim_denied"});
            throw;
        }
    }
});
app.MapPost("/v1/result",(HttpContext ctx,Result result)=>{
    lock(gate)return Results.Json(service.Submit(Pilot(ctx),result,DateTimeOffset.UtcNow),Json.Opt);
});
app.MapDelete("/v1/claim/{id}",(HttpContext ctx,string id)=>{
    lock(gate)service.Cancel(Pilot(ctx),id,DateTimeOffset.UtcNow);
    return Results.Ok(new{released=true});
});
var cancel=app.Lifetime.ApplicationStopping;
var logging=metrics?.Run(cancel);
var worker=Task.Run(async ()=>{
    using var timer=new PeriodicTimer(TimeSpan.FromSeconds(1));
    try{while(await timer.WaitForNextTickAsync(cancel)){
        lock(gate)service.Tick(DateTimeOffset.UtcNow);
    }}catch(OperationCanceledException){} catch(Exception e){Console.Error.WriteLine(e.Message);app.Lifetime.StopApplication();}
});
Console.WriteLine($"UnitedFront • {cfg.mode} • {service.Title} • {cfg.listen}");
Console.WriteLine("Run with --setup while stopped to configure hosting.");
if(settings.lan)Console.WriteLine($"Private guest endpoint http://{settings.lanAddress}:{settings.lanPort}");
if(settings.hosted)Console.WriteLine($"Player endpoint https://{settings.address}:{settings.port}");
Console.WriteLine("Commands: save (checkpoint), stop (save and exit). Ctrl+C also saves.");
_ = Task.Run(async ()=>{
    while(!cancel.IsCancellationRequested && await Console.In.ReadLineAsync(cancel) is string line){
        var command=line.Trim().ToLowerInvariant();
        if(command is not ("save" or "stop"))continue;
        try{
            lock(gate){
                if(cancel.IsCancellationRequested)return;
                service.Checkpoint();
                Console.WriteLine($"Saved war {service.World.campaign} day {service.World.day}.");
            }
            if(command=="stop"){app.Lifetime.StopApplication();return;}
        }catch(IOException e){Console.Error.WriteLine($"Save failed: {e.Message}");}
    }
});
app.Lifetime.ApplicationStopped.Register(()=>{lock(gate)service.Checkpoint();});
await app.RunAsync();
await worker;
if(logging!=null){await logging;metrics!.Write(true);}

record AcceptRequest(string mission_id,string? request_id=null,bool metal_cloud=false);
