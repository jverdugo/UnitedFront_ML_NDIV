using System.Net;
using System.Text.RegularExpressions;
var root=AppContext.BaseDirectory;
var cfg=Json.Load<Config>(Path.Combine(root,"director.json"));
foreach(var id in new[]{cfg.scenario,cfg.campaign,cfg.language})
    if(!Regex.IsMatch(id,"^[A-Za-z0-9_-]{1,64}$"))throw new InvalidDataException("Invalid identifier");
var maps=Directory.GetFiles(Path.Combine(root,"maps"),"*.json").Order().Select(Json.Load<Terrain>).ToDictionary(m=>m.id);
var lang=Json.Load<Dictionary<string,string>>(Path.Combine(root,"lang","en.json"));
foreach(var pair in Json.Load<Dictionary<string,string>>(Path.Combine(root,"lang",cfg.language+".json")))lang[pair.Key]=pair.Value;
var scenario=Json.Load<Scenario>(Path.Combine(root,"scenarios",cfg.scenario+".json"));
if(args.Contains("--self-test")){Checks.Run(root,maps,lang);return;}
var stateRoot=Environment.GetEnvironmentVariable("UF_STATE")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UnifiedFront");
var folder=Path.Combine(stateRoot,cfg.scenario,cfg.campaign);
Directory.CreateDirectory(stateRoot);
var tokensPath=Path.Combine(stateRoot,"players.json");
if(!File.Exists(tokensPath))Json.Store(tokensPath,Json.Encode(new Dictionary<string,string>{{"solo",Json.Random(32)}}));
var tokens=Json.Load<Dictionary<string,string>>(tokensPath);
if(tokens.Values.Any(x=>x.Length<32)||tokens.Values.Distinct().Count()!=tokens.Count)throw new InvalidDataException("Use unique long player tokens");
var playerOption=Array.IndexOf(args,"--add-player");
if(playerOption>=0){
    if(playerOption+1>=args.Length||!Regex.IsMatch(args[playerOption+1],"^[A-Za-z0-9_-]{1,48}$")||tokens.ContainsKey(args[playerOption+1]))throw new InvalidDataException("Choose a new player ID");
    var id=args[playerOption+1];
    tokens.Add(id,Json.Random(32));
    Json.Store(tokensPath,Json.Encode(tokens));
    Json.Store(Path.Combine(stateRoot,"invite-"+id+".token"),tokens[id]);
    Console.WriteLine("Private invite saved in the service state directory.");
    return;
}
if(tokens.TryGetValue("solo",out var solo))Json.Store(Path.Combine(stateRoot,"solo.token"),solo);
var url=new Uri(cfg.listen);
if(!url.IsLoopback||url.Host!="127.0.0.1"||url.Scheme!="http")throw new InvalidDataException("Bind to http://127.0.0.1:port. Use a TLS reverse proxy for remote clients.");
using var service=new Campaign(folder,cfg,scenario,maps,lang,DateTimeOffset.UtcNow);
var builder=WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(cfg.listen).ConfigureKestrel(k=>k.Limits.MaxRequestBodySize=16384);
builder.Logging.SetMinimumLevel(LogLevel.Warning);
var app=builder.Build();
object gate=new();
app.Use(async (ctx,next)=>{
    var token=ctx.Request.Headers.Authorization.ToString();
    var name=tokens.FirstOrDefault(x=>token=="Bearer "+x.Value).Key;
    if(name==null){ctx.Response.StatusCode=401;return;}
    ctx.Items["pilot"]=name;
    try{await next();}catch(InvalidOperationException e) when(!ctx.Response.HasStarted){
        ctx.Response.StatusCode=409;await ctx.Response.WriteAsJsonAsync(new{error=e.Message});
    }
});
string Pilot(HttpContext ctx)=>(string)ctx.Items["pilot"]!;
app.MapGet("/v1/board",(HttpContext ctx,string? known)=>{
    lock(gate)return Results.Json(service.Board(Pilot(ctx),DateTimeOffset.UtcNow,known),Json.Opt);
});
app.MapPost("/v1/claim",(HttpContext ctx,Claim claim)=>{
    lock(gate){var l=service.Reserve(Pilot(ctx),claim,DateTimeOffset.UtcNow);return Results.Ok(new{l.sortie,l.expires});}
});
app.MapPost("/v1/result",(HttpContext ctx,Result result)=>{
    lock(gate)return Results.Json(service.Submit(Pilot(ctx),result,DateTimeOffset.UtcNow),Json.Opt);
});
app.MapDelete("/v1/claim/{id}",(HttpContext ctx,string id)=>{
    lock(gate)service.Cancel(Pilot(ctx),id);
    return Results.Ok(new{released=true});
});
var cancel=app.Lifetime.ApplicationStopping;
var worker=Task.Run(async ()=>{
    using var timer=new PeriodicTimer(TimeSpan.FromSeconds(1));
    try{while(await timer.WaitForNextTickAsync(cancel)){
        lock(gate)service.Tick(DateTimeOffset.UtcNow);
    }}catch(OperationCanceledException){} catch(Exception e){Console.Error.WriteLine(e.Message);app.Lifetime.StopApplication();}
});
Console.WriteLine($"United Front • {scenario.title} • {cfg.listen}");
Console.WriteLine("Access configuration loaded.");
await app.RunAsync();
await worker;
