using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyInformationalVersion("0.200.0")]
[assembly: System.Reflection.AssemblyVersion("0.200.0.0")]
namespace UnitedFrontSetup {
[DataContract] class Release {
    [DataMember] public string tag_name;
    [DataMember] public bool draft;
    [DataMember] public Asset[] assets;
}
[DataContract] class Asset {
    [DataMember] public string name;
    [DataMember] public string digest;
    [DataMember] public string browser_download_url;
}
[DataContract] class Manifest {
    [DataMember] public string game_version;
    [DataMember] public string version;
    [DataMember] public string id;
}
static class Install {
    public const string Target="0.200.0";
    const string Repo="jverdugo/UnitedFront_ML_NDIV";
    public const string Config="override.cfg";
    public const string Mod="mods/united_front/mod.json";
    const string Active="mods/united_front/data/united_front/active.json";
    public const string Ui="UnitedFrontUI=\"res://UnitedFront/UI.gd\"";
    public const string MainEntry="UnitedFront=\"res://UnitedFront/UnitedFront.gd\"";
    static readonly string[] OfficerImages={
        "intelligence","procurement",
        "nina","nina_blink","nina_rest","nina_tired","nina_worried","nina_worried_blink","nina_worried_rest",
        "rei","rei_blink","rei_rest","rei_calm","rei_calm_blink","rei_calm_rest"
    };
    public static readonly string[] Required=("UI.gd UnitedFront.gd SupplyAccount.gd SupplyBridge.gd StockBounties.gd BountySettlement.gd Rewards/alpha_tank.gd Rewards/reaver.gd Rewards/big_artillery.gd Rewards/big_tunneler.gd Rewards/big_spitter.gd Rewards/big_fort_laser.gd Rewards/spire_boss.gd Atlas.gd Catalog.gd Connections.gd LobbySync.gd Telemetry.gd FieldClear.gd ViewModel.gd atlas-icons.json Japan1998.json Kyoto98.json connection.json lang/en.json lang/es.json flags/EU.svg flags/IJA.svg flags/UN.svg flags/US.svg").Split(' ').Select(x=>"UnitedFront/"+x).Concat(new[]{Mod,Active})
        .Concat(OfficerImages.Select(name=>"UnitedFront/icons/"+name+".png")).ToArray();
    static readonly string[] Options={
        "mods/united_front/options/board_filter/assets/united_front/board_filter.json",
        "mods/united_front/options/tsf_supply/assets/united_front/tsf_supply.json",
        "mods/united_front/options/host_share/assets/united_front/host_share.json"
    };
    static readonly string[] PackageFiles=Required.Concat(Options).Concat(new[]{
        "UnitedFront/ATLAS.md","UnitedFront/CONTRIBUTORS.md","UnitedFront/VERSION","UnitedFront/LICENSE"
    }).ToArray();
    public static readonly Encoding Utf=new UTF8Encoding(false,true);
    public static void Need(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
    static T Json<T>(byte[] bytes){
        using(var s=new MemoryStream(bytes))return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(s);
    }
    public static byte[] Merge(byte[] data,bool migrate=false){
        var text=Utf.GetString(data);
        Need(!text.Contains("\0"),"Save override.cfg as UTF-8 before repairing it.");
        string bom=text.StartsWith("\uFEFF",StringComparison.Ordinal)?"\uFEFF":"";
        text=text.Substring(bom.Length);
        Need(!Regex.IsMatch(text,@"(?im)^[ \t]*;ndivmm-"),"NDIV Mod Manager controls override.cfg. Use the manager ZIP and launch through the manager.");
        string nl=text.Contains("\r\n")?"\r\n":text.Contains("\r")?"\r":"\n";
        var lines=new List<string>();
        bool inside=false;
        int pos=-1,loaderEnd=-1;
        foreach(Match m in Regex.Matches(text,@"[^\r\n]*(?:\r\n|\r|\n|$)")){
            if(m.Length==0)continue;
            var line=m.Value;
            var header=Regex.Match(line,@"^\s*\[([^\]]+)\]\s*(?:[;#].*)?$");
            if(header.Success){
                inside=header.Groups[1].Value=="autoload";
                if(inside && pos<0)pos=lines.Count+1;
            }else if(inside && migrate && Regex.IsMatch(line,@"^\s*(?:XinbaResearch\s*=\s*""res://NDIV_Research/Pilot\.gd""|FrameStats\s*=\s*""res://NDIV_Performance/Flight\.gd"")\s*$")){
                continue;
            }else if(inside && Regex.IsMatch(line,@"^\s*UnitedFront(?:UI)?\s*=",RegexOptions.IgnoreCase)){
                if(!lines.Skip(pos).Any(x=>Regex.IsMatch(x,@"^\s*\[")))pos=lines.Count;
                var note=Regex.Match(line,@"(?<="")\s*[;#].*");
                if(note.Success)lines.Add(note.Value.TrimStart()+nl);
                continue;
            }
            lines.Add(line);
            if(inside && Regex.IsMatch(line,@"^\s*(?:XinbaResearch\s*=\s*""\*?res://NDIV_Research/Pilot\.gd""|XinbaModules\s*=\s*""\*?res://XinbaModules\.gd""|Mods\s*=\s*""\*?res://Xinba420/Start\.gd"")\s*(?:[;#].*)?$"))
                loaderEnd=lines.Count;
        }
        if(pos<0){
            if(lines.Count>0&&!Regex.IsMatch(lines.Last(),@"[\r\n]\z"))lines.Add(nl);
            lines.Add("[autoload]"+nl);
            pos=lines.Count;
        }
        pos=Math.Max(pos,loaderEnd);
        if(pos>0&&!Regex.IsMatch(lines[pos-1],@"[\r\n]\z"))lines.Insert(pos++,nl);
        lines.Insert(pos,Ui+nl+MainEntry+nl);
        return Utf.GetBytes(bom+string.Concat(lines));
    }
    // A root is selected locally. Only drive-qualified Windows folders can be targets.
    public static string LocalFolder(string input){
        if(string.IsNullOrWhiteSpace(input)||!Regex.IsMatch(input,@"\A[A-Za-z]:[\\/][^:*?""<>|\x00-\x1F]+\z"))
            throw new InvalidDataException("Select a local folder on a drive.");
        var full=Path.GetFullPath(input).TrimEnd(Path.DirectorySeparatorChar);
        if(full.Length<4||!Path.IsPathRooted(full))throw new InvalidDataException("Choose a folder below the drive root.");
        for(var dir=new DirectoryInfo(full);dir!=null;dir=dir.Parent){
            if(dir.Exists&&(dir.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("Select a physical directory without linked parents.");
        }
        return full;
    }
    public static string PathOf(string root,string relative){
        root=LocalFolder(root);
        string path=root;
        foreach(var part in relative.Split('/')){
            Need(Regex.IsMatch(part,@"^[A-Za-z0-9_.-]+$")&&!part.EndsWith(".")&&!Regex.IsMatch(part,@"^(CON|NUL|PRN|AUX|LPT\d|COM\d)(\.|$)",RegexOptions.IgnoreCase),"Unexpected file name.");
            path=Path.GetFullPath(Path.Combine(path,part));
            if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("File outside the selected directory.");
            try{Need((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"Linked file or folder found. Check "+relative);}
            catch(FileNotFoundException){} catch(DirectoryNotFoundException){}
        }
        return path;
    }
    public static void RequireGame(int major,int minor){
        Need(major==0&&minor==8,"UnitedFront requires NDIV 0.8.x. "+
            (major==0&&minor==0?"Cannot verify the game version.":"Found NDIV "+major+"."+minor+".")+
            " Select an official 0.8 installation. No files changed.");
    }
    public static string GameVersion(string root){
        var version=FileVersionInfo.GetVersionInfo(PathOf(root,"NDIV.exe"));
        RequireGame(version.FileMajorPart,version.FileMinorPart);
        return version.FileMajorPart+"."+version.FileMinorPart+"."+version.FileBuildPart;
    }
    public static string Root(string input){
        var root=LocalFolder(input.Trim().Trim('"'));
        if(File.Exists(root)&&Path.GetFileName(root).Equals("NDIV.exe",StringComparison.OrdinalIgnoreCase))root=Path.GetDirectoryName(root);
        Need(File.Exists(PathOf(root,"NDIV.exe")),"Select the game folder containing NDIV.exe. Do not select mods, Client or UnitedFront.");
        GameVersion(root);
        return root;
    }
    public static byte[] Read(string root,string name){
        string path=PathOf(root,name);
        Need(!Directory.Exists(path),"Expected a file at "+name);
        if(!File.Exists(path))return null;
        Need(new FileInfo(path).Length<16777216,"Unexpected file size at "+name);
        return File.ReadAllBytes(path);
    }
    public static Version VersionOf(Func<string,byte[]> get){
        var mod=Json<Manifest>(get(Mod));
        var active=Json<Manifest>(get(Active));
        Need(mod.id=="united_front"&&mod.version==active.version,"The two UnitedFront manifests do not match.");
        Need(mod.game_version=="0.8","This player package does not target NDIV 0.8. Use an NDIV 0.8 release or the offline preview.");
        foreach(var path in Options){
            if(path.EndsWith("/tsf_supply.json")&&!Utf.GetString(get(Mod)).Contains("\"tsf_supply\""))continue;
            var data=get(path);
            Need(data!=null&&data.Length>0,"Missing NDIV 0.8 settings file: "+path);
        }
        return Version.Parse(mod.version);
    }
    public static string Inspect(string root,out bool complete){
        var b=new StringBuilder("FOUND   NDIV "+GameVersion(root)+"  /  requires 0.8.x\r\n");
        if(File.Exists(PathOf(root,"Xinba420/Start.gd"))){
            b.AppendLine("FOUND   Xinba Tech Tree 4.2.0 loader (NDIV 0.8.x). Keep its startup files.");
            if(!File.Exists(PathOf(root,"XinbaModules.gd"))||!File.Exists(PathOf(root,"Xinba420/TechTree.zip")))
                b.AppendLine("WARNING   Incomplete Tech Tree update. Restore its files separately.");
        }
        var missing=Required.Where(n=>{var bytes=Read(root,n);return bytes==null||bytes.Length==0;}).ToArray();
        complete=missing.Length==0;
        if(complete){
            try{
                var version=VersionOf(n=>Read(root,n));
                var script=Utf.GetString(Read(root,"UnitedFront/Connections.gd"));
                Need(script.Contains("RELEASE=\""+version+"\""),"Mixed versions");
                b.AppendLine("FOUND   UnitedFront "+version+"  /  scripts, flags and mod registration");
            }catch(InvalidDataException e){complete=false;b.AppendLine("UPDATE   "+e.Message);}
            catch{complete=false;b.AppendLine("REPAIR   Mixed or unreadable mod versions. Install the latest release.");}
        }else{
            b.AppendLine("MISSING   "+missing.Length+" required files");
            foreach(var name in missing.Take(4))b.AppendLine("    "+name);
        }
        foreach(var sub in Directory.GetDirectories(root)){
            string name=Path.GetFileName(sub);
            if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)!=0)continue;
            if(File.Exists(Path.Combine(sub,"UnitedFront","UI.gd"))||File.Exists(Path.Combine(sub,"mods","united_front","mod.json"))||
               (name!="UnitedFront"&&File.Exists(Path.Combine(sub,"UnitedFront.gd")))||
               (name!="mods"&&File.Exists(Path.Combine(sub,"united_front","mod.json"))))
                b.AppendLine("EXTRA FOLDER   "+name+" contains a nested copy. It will be left untouched.");
        }
        if(File.Exists(PathOf(root,"override.cfg.txt")))b.AppendLine("WARNING   NDIV ignores override.cfg.txt. Check it for other mod settings. Setup only edits override.cfg.");
        var cfg=Read(root,Config);
        b.AppendLine(cfg==null?"CREATE   override.cfg":Merge(cfg).SequenceEqual(cfg)?"OK   override.cfg":"REPAIR   override.cfg autoload entries");
        return b.ToString();
    }
    static byte[] ReadBounded(Stream s,int limit){
        using(var output=new MemoryStream()){
            var buf=new byte[65536];int n;
            while((n=s.Read(buf,0,buf.Length))>0){
                Need(output.Length+n<=limit,"Download or archive exceeds the size limit.");
                output.Write(buf,0,n);
            }
            return output.ToArray();
        }
    }
    static byte[] Fetch(string url,int max){
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="UnitedFront-Player-Setup/1.0";req.Timeout=30000;req.ReadWriteTimeout=30000;
        using(var r=(HttpWebResponse)req.GetResponse()){
            Need(r.ResponseUri.Scheme=="https","An HTTPS connection is required.");
            return ReadBounded(r.GetResponseStream(),max);
        }
    }
    public static readonly bool Offline=typeof(Install).Assembly.GetManifestResourceNames().Contains("UnitedFront.Player.zip");
    public static Dictionary<string,byte[]> Download(out string tag){
        if(Offline){
            using(var stream=typeof(Install).Assembly.GetManifestResourceStream("UnitedFront.Player.zip")){
                tag=null;
                var files=Unpack(ReadBounded(stream,16777216),null);
                tag="v"+VersionOf(n=>files[n]);
                return files;
            }
        }
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var all=Json<Release[]>(Fetch("https://api.github.com/repos/"+Repo+"/releases?per_page=20",4194304));
        var release=all.FirstOrDefault(r=>!r.draft&&r.tag_name=="v"+Target);
        Need(release!=null,"UnitedFront "+Target+" is unavailable. Check the GitHub release before retrying.");
        tag=release.tag_name;
        string name="UnitedFront-"+tag+"-Mod.zip";
        var asset=release.assets.SingleOrDefault(a=>a.name==name);
        Need(asset!=null&&asset.browser_download_url=="https://github.com/"+Repo+"/releases/download/"+tag+"/"+name,"Player ZIP unavailable. Try again later.");
        var bytes=Fetch(asset.browser_download_url,16777216);
        using(var sha=SHA256.Create())
            Need(asset.digest=="sha256:"+BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant(),"GitHub checksum mismatch. Installation stopped.");
        return Unpack(bytes,tag);
    }
    public static Dictionary<string,byte[]> Unpack(byte[] bytes,string tag){
        var files=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
        using(var zip=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read)){
            int left=33554432;
            foreach(var e in zip.Entries){
                if(e.FullName=="INSTALL.txt"||e.FullName.EndsWith("/",StringComparison.Ordinal))continue;
                // Resolve to a trusted manifest entry. Archive names never become output paths.
                var n=PackageFiles.SingleOrDefault(allowed=>allowed==e.FullName);
                if(n==null||files.ContainsKey(n))throw new InvalidDataException("Unexpected or duplicate package file. Check for a newer installer.");
                using(var stream=e.Open()){var data=ReadBounded(stream,left);left-=data.Length;files.Add(n,data);}
            }
        }
        foreach(var n in Required)Need(files.ContainsKey(n)&&files[n].Length>0,"Incomplete download. Missing "+n);
        var version=VersionOf(n=>files.ContainsKey(n)?files[n]:null);
        Need(version.ToString()==Target,"This installer requires the UnitedFront "+Target+" player package.");
        Need((tag==null||"v"+version==tag)&&Utf.GetString(files["UnitedFront/Connections.gd"]).Contains("RELEASE=\""+version+"\""),"Package version mismatch.");
        return files;
    }
    public static void KeepConnection(string root,Dictionary<string,byte[]> files){
        if(Read(root,"UnitedFront/connection.json")!=null)files.Remove("UnitedFront/connection.json");
    }
    public static void Closed(){
        Need(Process.GetProcessesByName("NDIV").Length==0,"Close NDIV before applying changes.");
    }
    static void WriteFile(string path,byte[] bytes){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        // Keep atomic replacement on the same volume without extending long asset names.
        string temp=Path.Combine(Path.GetDirectoryName(path),Path.GetRandomFileName());
        bool created=false;
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                created=true;
                stream.Write(bytes,0,bytes.Length);
            }
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
            created=false;
        }finally{if(created&&File.Exists(temp))File.Delete(temp);}
    }
    public static string Apply(string root,Dictionary<string,byte[]> changes,byte[] original,string testBackups=null){
        root=Root(root);Closed();
        var old=new Dictionary<string,byte[]>();
        foreach(var pair in changes){
            if(pair.Key!=Config&&!PackageFiles.Contains(pair.Key))throw new InvalidDataException("Unrecognized installation file.");
            var data=Read(root,pair.Key);
            if(data==null||!data.SequenceEqual(pair.Value))old.Add(pair.Key,data);
        }
        Need(Enumerable.SequenceEqual(original??new byte[0],Read(root,Config)??new byte[0]),"override.cfg changed. Check the folder again.");
        if(old.Count==0)return "";
        var backup=Path.Combine(testBackups??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UnitedFrontInstaller","Backups"),DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
        backup=LocalFolder(backup);
        Directory.CreateDirectory(backup);
        foreach(var pair in old)if(pair.Value!=null)WriteFile(PathOf(backup,pair.Key),pair.Value);
        if(original!=null&&!old.ContainsKey(Config))WriteFile(PathOf(backup,Config),original);
        File.WriteAllLines(Path.Combine(backup,"new-files.txt"),old.Where(x=>x.Value==null).Select(x=>x.Key));
        var done=new Stack<string>();
        try{
            foreach(var name in old.Keys.OrderBy(x=>x==Config?1:0)){
                WriteFile(PathOf(root,name),changes[name]);
                done.Push(name);
                Need(Read(root,name).SequenceEqual(changes[name]),"Failed to verify "+name);
            }
            bool ok;Inspect(root,out ok);
            Need(ok&&Merge(Read(root,Config)).SequenceEqual(Read(root,Config)),"Final folder verification failed.");
        }catch(Exception ex){
            bool clean=true;
            foreach(var name in done){
                try{
                    var path=PathOf(root,name);
                    if(old[name]==null)File.Delete(path);else WriteFile(path,old[name]);
                }catch{clean=false;}
            }
            throw new IOException(ex.Message+"\r\n"+(clean?"Changes rolled back.":"Rollback incomplete. Restore the backup.")+"\r\n"+backup);
        }
        return backup;
    }
}

class Window:Form {
    TextBox folder=new TextBox(), info=new TextBox();
    Button browse=new Button(),check=new Button(),repair=new Button(),install=new Button(),backups=new Button();
    bool busy;
    const string Next="Start NDIV, enable UnitedFront in MODS and restart the game. Press F7 to connect. For solo play, start the separate Windows director first.";
    void Add(Control c,string text,int x,int y,int w,int h){
        c.Text=text;c.SetBounds(x,y,w,h);Controls.Add(c);
    }
    public Window(){
        Text="UnitedFront  |  Player setup";
        Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(730,536);StartPosition=FormStartPosition.CenterScreen;
        MaximizeBox=false;FormBorderStyle=FormBorderStyle.FixedSingle;
        BackColor=Color.FromArgb(15,28,39);ForeColor=Color.WhiteSmoke;
        var title=new Label();title.Font=new Font("Segoe UI",20,FontStyle.Bold);
        Add(title,"UnitedFront "+Install.Target+"   /   Player setup",24,17,680,46);
        Add(new Label(),"1   Select the Never Die in Vain folder containing NDIV.exe.",26,75,680,25);
        Add(folder,"",28,107,550,32);Add(browse,"Browse...",587,103,114,34);
        Add(new Label(),"2   Review the folder check. Close NDIV before installing or repairing.",26,156,690,25);
        info.Multiline=true;info.ReadOnly=true;info.ScrollBars=ScrollBars.Vertical;
        info.BackColor=Color.FromArgb(24,44,59);info.ForeColor=Color.WhiteSmoke;
        Add(info,"",28,189,673,195);
        Add(check,"Check folder",28,400,133,42);Add(repair,"Repair override.cfg",170,400,181,42);
        Add(install,Install.Offline?"Install bundled NDIV 0.8 preview":"Install / update from GitHub",361,400,340,42);
        Add(backups,"View backups",28,471,147,34);
        Add(new Label(),Install.Offline?"NDIV 0.8.x. Requires Director "+Install.Target+".\r\nSetup verifies the game version before installation.":"NDIV 0.8.x (including 0.8.1). Requires Director "+Install.Target+".\r\nYou will review changes before files are written.",188,466,516,60);
        foreach(Button b in new[]{browse,check,repair,install,backups}){
            b.FlatStyle=FlatStyle.Flat;b.BackColor=Color.FromArgb(32,58,76);b.Cursor=Cursors.Hand;
        }
        install.BackColor=Color.FromArgb(91,223,196);install.ForeColor=BackColor;
        browse.Click+=delegate{
            using(var dialog=new OpenFileDialog{Title="Select NDIV.exe",Filter="Never Die in Vain|NDIV.exe",FileName="NDIV.exe"}){
                if(dialog.ShowDialog()==DialogResult.OK){folder.Text=Path.GetDirectoryName(dialog.FileName);Check();}
            }
        };
        check.Click+=delegate{Check();};
        repair.Click+=delegate{Run(false);};install.Click+=delegate{Run(true);};
        backups.Click+=delegate{
            var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UnitedFrontInstaller","Backups");
            try{
                path=Install.LocalFolder(path);
                if(!Directory.Exists(path)){MessageBox.Show("No backups have been made yet.");return;}
                using(var picker=new FolderBrowserDialog{Description="Browse saved copies. Cancel to return to Setup.",SelectedPath=path,ShowNewFolderButton=false})
                    picker.ShowDialog(this);
            }catch(Exception ex){MessageBox.Show(ex.Message);}
        };
        FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
        folder.TextChanged+=delegate{info.Text="Press Check folder to verify this location.";repair.Enabled=false;};
        folder.Text=AppDomain.CurrentDomain.BaseDirectory;
        if(File.Exists(Path.Combine(folder.Text,"NDIV.exe")))Check();
        else{folder.Clear();info.Text="Choose Browse, then select NDIV.exe. You can also paste the game folder above.";}
    }
    void Check(){
        try{
            var root=Install.Root(folder.Text);bool ok;
            folder.Text=root;
            info.Text=Install.Inspect(root,out ok)+"\r\n"+(ok?"Use Repair to fix only override.cfg, or update the player mod.":"Install / update restores the required folder structure.");
            repair.Enabled=ok;
        }catch(Exception e){info.Text=e.Message;repair.Enabled=false;}
    }
    async void Run(bool download){
        if(busy)return;
        busy=true;
        foreach(Control c in new Control[]{check,browse,repair,install,folder})c.Enabled=false;
        try{
            var root=Install.Root(folder.Text);
            bool ok;string status=Install.Inspect(root,out ok);
            Install.Need(download||ok,"Install the complete mod before repairing override.cfg.");
            Install.Closed();
            var original=Install.Read(root,Install.Config);
            var cfg=Install.Merge(original??new byte[0]);
            string tag="";
            var changes=new Dictionary<string,byte[]>();
            if(download){
                info.Text=Install.Offline?"Checking bundled NDIV 0.8 files...":"Checking published releases and verifying the player ZIP from GitHub...";
                changes=await Task.Run(()=>Install.Download(out tag));
                Install.KeepConnection(root,changes);
                if(ok)Install.Need(Install.VersionOf(n=>Install.Read(root,n))<=Version.Parse(tag.Substring(1)),"A newer player version is already installed.");
            }
            var migrated=Install.Merge(original??new byte[0],true);
            bool migrate=!cfg.SequenceEqual(migrated)&&MessageBox.Show(this,"Switch to built-in Xinba on NDIV 0.8? This removes only matching legacy XinbaResearch and FrameStats autoload lines. Choose No to keep standalone scripts. Back up and move any old standalone mod folder separately.","Optional NDIV 0.8 migration",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
            if(migrate)cfg=migrated;
            changes[Install.Config]=cfg;
            var preview=status+(migrate?"\r\nRemove recognized standalone Xinba autoloads.":"")+"\r\n"+(download?"Install "+tag+(Install.Offline?" (bundled NDIV 0.8 preview)":" from jverdugo/UnitedFront_ML_NDIV"):"Repair only override.cfg")+"\r\n"+root+
                "\r\n\r\n"+(original!=null&&original.SequenceEqual(cfg)?"Keep existing autoload entries.":"Set these entries once under [autoload]\r\n"+Install.Ui+"\r\n"+Install.MainEntry)+
                "\r\n\r\nExisting files are backed up before replacement. Other mods and existing connection.json stay in place. Continue?";
            if(MessageBox.Show(this,preview,"Review changes",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){Check();return;}
            var saved=Install.Apply(root,changes,original);
            info.Text=(saved==""?"Already up to date.":"Verified successfully. Backup folder\r\n"+saved)+"\r\n\r\n"+Next;
        }catch(PathTooLongException){info.Text="Setup stopped. A file path is too long. Move the game closer to the drive root and try again.";}
        catch(Exception e){info.Text="Setup stopped.\r\n"+e.Message;}
        finally{
            busy=false;
            foreach(Control c in new Control[]{check,browse,repair,install,folder})c.Enabled=true;
        }
    }
    [STAThread] public static void Main(){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Window());
    }
}
}
