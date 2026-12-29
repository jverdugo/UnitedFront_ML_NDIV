using System.Net;
using System.Net.NetworkInformation;

// A separate guest transport. Never accept a solo or hosted credential on this socket.
static class PrivateLan {
    static bool Private(IPAddress ip){
        var b=ip.GetAddressBytes();
        return b.Length==4&&(b[0]==10||b[0]==192&&b[1]==168||
            b[0]==172&&b[1] is >=16 and <=31||b[0]==100&&b[1] is >=64 and <=127);
    }
    static bool Radmin(IPAddress ip)=>ip.GetAddressBytes() is [26,_,_,_];
    public static string[] Addresses()=>NetworkInterface.GetAllNetworkInterfaces()
        .Where(n=>n.OperationalStatus==OperationalStatus.Up)
        .SelectMany(n=>n.GetIPProperties().UnicastAddresses.Select(a=>a.Address)
            .Where(ip=>Private(ip)||Radmin(ip)&&(n.Name+" "+n.Description).Contains("Radmin",StringComparison.OrdinalIgnoreCase)))
        .Select(ip=>ip.ToString()).Distinct().ToArray();

    public static bool Allows(Settings s,IPAddress? source)=>source!=null&&
        s.lanPeers.Split(',',StringSplitOptions.TrimEntries).Contains(source.ToString());

    public static void Validate(Settings s,int local){
        if(s.hosted||s.director.mode!="multiplayer")
            throw new InvalidDataException("Select multiplayer and disable public HTTPS hosting for private LAN mode.");
        if(s.lanPort is <1024 or >65535 or 5090||s.lanPort==local)
            throw new InvalidDataException("Choose a separate LAN port between 1024 and 65535.");
        if(!Addresses().Contains(s.lanAddress))
            throw new InvalidDataException("Connect the VPN or LAN and select its local IPv4 address.");
        var peers=(s.lanPeers??"").Split(',',StringSplitOptions.TrimEntries);
        if(peers.Length>64||peers.Any(p=>!IPAddress.TryParse(p,out var ip)||ip.ToString()!=p||
            !(Private(ip)||Radmin(ip)&&Radmin(IPAddress.Parse(s.lanAddress)))))
            throw new InvalidDataException("Enter 1 to 64 trusted friend IPv4 addresses, separated by commas.");
    }
}
