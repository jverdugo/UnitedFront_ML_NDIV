using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

record SquadronRequest(string war, string? nickname=null, int? squadron=null, string? create=null, bool confirmed=false, byte[]? patch=null, int? png_bytes=null, int? patch_for=null);

class FlightRecord {
    public int engagements,wins,pyrrhic,day;
    public long kills;
    public string node="";
    public void Add(Report r){
        engagements++;
        if(r.win)wins++;
        if(r.pyrrhic)pyrrhic++;
        day=r.day;
        node=r.node;
    }
}

sealed class PilotRecord : FlightRecord {
    public string nickname="";
    public int squadron=-1;
    public int? last_kills;
    public int measured;
}

sealed class SquadronBoard {
    public static readonly string[] Defaults=[
        "Yokohama Valkyries","Kyoto Royal Guard","Argos Flight","Scarlet Twins",
        "Far East Storm","Shiranui Guard","Yukon Test Wing","Imperial Wolves"];
    public static string[] Names(string[]? names){
        names??=Defaults;
        if(names.Length!=8||names.Any(x=>!Valid(x,28))||names.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=8)
            throw new InvalidDataException("Choose eight different squadron names, 2–28 characters each.");
        return names;
    }
    static bool Valid(string? value,int max)=>value is {Length:>=2}&&value.Length<=max&&value==value.Trim()&&
        Regex.IsMatch(value,@"\A[\p{L}\p{Nd}][\p{L}\p{M}\p{Nd} ._'’-]*\z");

    public Dictionary<string,PilotRecord> pilots=new();
    public FlightRecord[] units=Defaults.Select(_=>new FlightRecord()).ToArray();
    public Dictionary<int,string[]> lastCrew=new();
    // Append-only per war. Existing saves have only the eight configured units.
    public List<string> createdNames=new();
    // One fixed RGBA thumbnail per created unit. Never accept encoded image files.
    public const int PatchBytes=96*96*4;
    public const int DefaultPngKb=64;
    public Dictionary<int,byte[]> patches=new();
    // War-scoped pilot keys stay private. Pre-ownership saves have no verified creator.
    public Dictionary<int,string> creators=new();
    public Dictionary<int,long> patchRevisions=new();
    public const int DefaultLimit=50;
    public long revision;
    public bool Edit(string key,SquadronRequest request,string[]? configured=null,int limit=DefaultLimit,int pngKb=DefaultPngKb){
        var pilot=pilots.GetValueOrDefault(key);
        if(request.patch==null ? request.png_bytes!=null :
            (request.create==null&&request.patch_for==null)||request.patch.Length!=PatchBytes||request.png_bytes is null or <33||request.png_bytes>pngKb*1024)
            throw new InvalidOperationException("patch_invalid");
        if(request.patch_for is int target){
            if(request.create!=null||request.nickname!=null||request.squadron!=null||request.patch==null)
                throw new InvalidOperationException("patch_invalid");
            if(target<Defaults.Length||target>=units.Length||pilot==null||creators.GetValueOrDefault(target)!=key)
                throw new InvalidOperationException("patch_owner");
            if(patches.TryGetValue(target,out var old)&&old.AsSpan().SequenceEqual(request.patch))return false;
            patches[target]=request.patch;
            patchRevisions[target]=revision+1;
        }else if(request.create!=null){
            if(request.nickname!=null||request.squadron!=null||pilot==null||!request.confirmed)
                throw new InvalidOperationException("invalid_membership");
            if(units.Length>=limit)throw new InvalidOperationException("squadron_full");
            var name=request.create.Trim().Normalize();
            if(!Valid(name,28))throw new InvalidOperationException("squadron_invalid");
            if((configured??Defaults).Concat(createdNames).Any(n=>n.Normalize().Equals(name,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("squadron_taken");
            pilot.squadron=units.Length;
            createdNames.Add(name);
            creators[pilot.squadron]=key;
            if(request.patch!=null)patches[pilot.squadron]=request.patch;
            Array.Resize(ref units,units.Length+1);
            units[^1]=new();
        }else if(request.nickname!=null&&request.squadron==null){
            var name=request.nickname.Normalize();
            if(string.IsNullOrWhiteSpace(name)){
                if(pilot?.nickname.StartsWith("Anon-",StringComparison.Ordinal)==true)return false;
                do name="Anon-"+Json.Random(4).ToUpperInvariant();
                while(pilots.Values.Any(p=>p.nickname.Equals(name,StringComparison.OrdinalIgnoreCase)));
            }else if(!Valid(name,20))throw new InvalidOperationException("nickname_invalid");
            if(pilot?.nickname==name)return false;
            if(!string.IsNullOrWhiteSpace(request.nickname)&&name.StartsWith("Anon-",StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("nickname_invalid");
            if(pilots.Any(x=>x.Key!=key&&StringComparer.OrdinalIgnoreCase.Equals(x.Value.nickname,name)))
                throw new InvalidOperationException("nickname_taken");
            if(pilot==null&&pilots.Count>=512)throw new InvalidOperationException("roster_full");
            pilot??=new();
            pilot.nickname=name;
            pilots[key]=pilot;
        }else if(request.nickname==null&&request.squadron is >=-1 &&request.squadron<units.Length&&pilot!=null){
            if(pilot.squadron==request.squadron)return false;
            pilot.squadron=request.squadron.Value;
        }else throw new InvalidOperationException("invalid_membership");
        revision++;
        return true;
    }
    public void Credit(IEnumerable<string> keys,Report result,Dictionary<string,int>? personal=null){
        var registered=keys.Distinct().Where(pilots.ContainsKey).ToArray();
        var participants=registered.Select(k=>pilots[k]).ToArray();
        foreach(var key in registered){
            var p=pilots[key];
            p.Add(result);
            p.last_kills=null;
            if(personal!=null&&personal.TryGetValue(key,out var individual)){
                p.last_kills=individual;
                p.kills+=individual;
                p.measured++;
            }
        }
        // Board totals count the matched pilots of each unit, never the whole formation.
        var represented=participants.Select(p=>p.squadron).Where(i=>i>=0).Distinct().Order().ToArray();

        for(int i=0;i<represented.Length;i++){
            var unit=units[represented[i]];
            unit.Add(result);
            lastCrew[represented[i]]=registered.Where(k=>pilots[k].squadron==represented[i]).ToArray();
            if(personal!=null)unit.kills+=lastCrew[represented[i]].Sum(k=>(long)personal.GetValueOrDefault(k));
        }
        if(participants.Length>0)revision++;
    }
    public object View(string key,string[] names,int limit,int pngKb,bool visibilityMetrics){
        var mine=pilots.GetValueOrDefault(key);
        object Members(int id)=>pilots.Values.Where(x=>x.squadron==id).OrderBy(x=>x.nickname,StringComparer.OrdinalIgnoreCase)
            .Select(x=>new{self=ReferenceEquals(x,mine),x.nickname,x.last_kills,x.kills,x.measured,x.engagements,x.wins,x.pyrrhic,x.node,x.day}).ToArray();
        return new{revision,visibility_metrics=visibilityMetrics,max_png_kb=pngKb,patch_bytes=PatchBytes,can_create=units.Length<limit,max_squadrons=limit,nickname=mine?.nickname??"",squadron=mine?.squadron??-1,squadronless=Members(-1),
            units=units.Select((stats,id)=>new{id,has_patch=patches.ContainsKey(id),
                can_edit_patch=creators.GetValueOrDefault(id)==key,patch_revision=patchRevisions.GetValueOrDefault(id),
                name=id<names.Length?names[id]:createdNames[id-names.Length],stats,
                last_crew=lastCrew.GetValueOrDefault(id,[]).Select(k=>pilots[k].nickname).ToArray(),
                members=Members(id)}).ToArray()};
    }
}

sealed partial class Campaign {
    // Only the host reports. Peer IDs are scoped to this reservation, never a public identity.
    Dictionary<string,int> PersonalScores(Lease lease,Result result){
        Dictionary<string,int> scores=new();
        if(result.pilot_rows is not {Length:>0 and <=8} rows)return scores;
        var peers=lease.peers??new Dictionary<string,int>{{lease.owner,1}};
        long sum=0;
        foreach(var row in rows){
            if(row==null||row.peer<1||row.slot<1||row.kills is <0 or >1000000||
               rows.Count(x=>x?.slot==row.slot)!=1||rows.Count(x=>x?.peer==row.peer)!=1)continue;
            var matches=lease.Roster().Where(id=>peers.GetValueOrDefault(id)==row.peer).ToArray();
            if(matches.Length!=1)continue;
            sum+=row.kills;
            scores[PilotKey(matches[0])]=row.kills;
        }
        // A flight total can be capped at the sector population.
        return sum<=result.flight_kills||result.flight_kills==lease.plan.beta?scores:new();
    }
    readonly string[] squadronNames;
    // The campaign ID is random at every reset. Never send these keys back in a board or log.
    string PilotSignature(string value)=>Json.Hex(HMACSHA256.HashData(secret,
        Encoding.UTF8.GetBytes("UnitedFront/pilot/v2/"+value)));

    public string IssuePilot(string? previous=null){
        var salt=Json.Random(16);
        var owner=previous==null?Json.Random(32):Json.Digest("Bearer "+previous);
        if(previous!=null){
            // Only an existing pilot can exchange a legacy credential, exactly once.
            if(!state.squadrons.pilots.ContainsKey(PilotKey("guest:"+owner)))return "";
            var marker=StatePaths.Under(Path.GetDirectoryName(file)!,"retired-"+PilotSignature(owner));
            if(File.Exists(marker))return "";
            using var retired=new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        }
        var payload=salt+"."+owner;
        return "pilot2."+payload+"."+PilotSignature(payload);
    }
    public string? PilotOwner(string credential){
        var parts=credential.Split('.');
        if(parts.Length!=4 || parts[0]!="pilot2" || parts[1].Length!=32 || parts[2].Length!=64 ||
           parts[3].Length!=64 || !parts[1].All(Uri.IsHexDigit) || !parts[2].All(Uri.IsHexDigit))return null;
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(parts[3]),
            Encoding.UTF8.GetBytes(PilotSignature(parts[1]+"."+parts[2])))?"guest:"+parts[2]:null;
    }
    string PilotKey(string owner)=>Json.Hex(HMACSHA256.HashData(secret,
        Encoding.UTF8.GetBytes("UnitedFront/roster/v1/"+World.campaign+"/"+owner)));
    public Dictionary<int,byte[]> SquadronPatches(string war,int[] ids){
        if(war!=World.campaign)throw new InvalidOperationException("war_closed");
        if(ids.Length is <1 or >6)throw new InvalidOperationException("invalid_membership");
        var patches=state.squadrons.patches;
        return ids.Distinct().Where(patches.ContainsKey).ToDictionary(id=>id,id=>patches[id]);
    }

    public object CurrentRoster(string owner)=>state.squadrons.View(PilotKey(owner),squadronNames,maxSquadrons,maxSquadronPngKb,metrics!=null);

    public object Squadron(string owner,SquadronRequest request,DateTimeOffset now){
        Tick(now);
        if(request.war!=World.campaign||World.phase!="active")throw new InvalidOperationException("war_closed");
        if(state.leases.Any(l=>l.Roster().Contains(owner)))throw new InvalidOperationException("flight_active");
        var key=PilotKey(owner);
        var board=Json.Clone(state.squadrons);
        if(board.Edit(key,request,squadronNames,maxSquadrons,maxSquadronPngKb))Save(state with{squadrons=board});
        return board.View(key,squadronNames,maxSquadrons,maxSquadronPngKb,metrics!=null);
    }
}
