using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

record SquadronRequest(string war, string? nickname=null, int? squadron=null);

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
    public bool? director_stock;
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
    public long revision;
    public bool Edit(string key,SquadronRequest request){
        var pilot=pilots.GetValueOrDefault(key);
        if(request.nickname!=null&&request.squadron==null){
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
        }else if(request.nickname==null&&request.squadron is >=-1 and <8&&pilot!=null){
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
    public object View(string key,string[] names){
        var mine=pilots.GetValueOrDefault(key);
        object Members(int id)=>pilots.Values.Where(x=>x.squadron==id).OrderBy(x=>x.nickname,StringComparer.OrdinalIgnoreCase)
            .Select(x=>new{self=ReferenceEquals(x,mine),x.nickname,x.last_kills,x.kills,x.measured,x.engagements,x.wins,x.pyrrhic,x.node,x.day}).ToArray();
        return new{revision,nickname=mine?.nickname??"",squadron=mine?.squadron??-1,squadronless=Members(-1),
            units=units.Select((stats,id)=>new{id,name=names[id],stats,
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
    public object Squadron(string owner,SquadronRequest request,DateTimeOffset now){
        Tick(now);
        if(request.war!=World.campaign||World.phase!="active")throw new InvalidOperationException("war_closed");
        if(state.leases.Any(l=>l.Roster().Contains(owner)))throw new InvalidOperationException("flight_active");
        var key=PilotKey(owner);
        var board=Json.Clone(state.squadrons);
        if(board.Edit(key,request))Save(state with{squadrons=board});
        return board.View(key,squadronNames);
    }
}
