using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
[assembly: System.Reflection.AssemblyFileVersion("0.8.12.0")]
namespace UnitedFrontSetup {
class Checks {
    static void Assert(bool b,string test){if(!b)throw new Exception(test);}
    static void Reject(Action a){try{a();}catch(InvalidDataException){return;}throw new Exception("Expected rejection");}
    [STAThread] static void Main(string[] args){
        var enc=Install.Utf;
        Reject(()=>Install.Merge(enc.GetBytes(";ndivmm-begin\n[autoload]\n"+Install.Ui+"\n;ndivmm-end\n")));
        Reject(()=>Install.Merge(enc.GetBytes(";ndivmm-begin-joined\r\n"),true));
        var root=Install.LocalFolder(Path.Combine(Path.GetTempPath(),"uf-installer-"+Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(root);
        Reject(()=>Install.Root(root));
        Reject(()=>Install.LocalFolder(@"\\server\share\NDIV"));
        Reject(()=>Install.PathOf(root,"../escape"));
        Reject(()=>Install.PathOf(root,"UnitedFront/file:stream"));
        foreach(var name in new[]{"UnitedFront/../escape.gd","UnitedFront/extra.gd","mods/united_front/../../escape","UnitedFront/UI.gd"}){
            using(var bytes=new MemoryStream()){
                using(var zip=new System.IO.Compression.ZipArchive(bytes,System.IO.Compression.ZipArchiveMode.Create,true)){
                    zip.CreateEntry("UnitedFront/UI.gd");
                    zip.CreateEntry(name);
                }
                try{Install.Unpack(bytes.ToArray(),"v0.200.0");throw new Exception("Invalid ZIP accepted");}
                catch(InvalidDataException e){Assert(e.Message.StartsWith("Unexpected or duplicate"),"ZIP rejected at manifest");}
            }
        }
        Reject(()=>Install.RequireGame(0,7));
        Reject(()=>Install.RequireGame(0,9));
        Reject(()=>Install.RequireGame(1,8));
        Install.RequireGame(0,8);
        Assert(Install.Target=="0.200.0","installer target");
        var exe=Path.Combine(root,"NDIV.exe");
        File.WriteAllBytes(exe,new byte[0]);
        Reject(()=>Install.Root(root));
        File.Copy(typeof(Checks).Assembly.Location,exe,true);
        Assert(Install.GameVersion(root)=="0.8.12","accept 0.8 patch");
        Console.WriteLine("PASS 0.8.x only, reject missing version and unsupported branches");
        Assert(Install.Root(Path.Combine(root,"NDIV.exe"))==root,"NDIV path");
        var legacy=enc.GetBytes("[autoload]\nXinbaResearch=\"res://NDIV_Research/Pilot.gd\"\nFrameStats=\"res://NDIV_Performance/Flight.gd\"\nOther=\"res://other.gd\"\n[other]\nFrameStats=\"res://NDIV_Performance/Flight.gd\"\n");
        var reversed=enc.GetBytes("[autoload]\n"+Install.MainEntry+"\n"+Install.Ui+"\nXinbaResearch=\"res://NDIV_Research/Pilot.gd\"\n");
        var repaired=enc.GetString(Install.Merge(reversed));
        Assert(repaired.IndexOf("XinbaResearch")<repaired.IndexOf(Install.Ui)&&repaired==enc.GetString(Install.Merge(enc.GetBytes(repaired))),"standalone installed last");
        var clean=enc.GetString(Install.Merge(legacy,true));
        var loader="[autoload]\r\nXinbaModules=\"res://XinbaModules.gd\"\r\nMods=\"*res://Xinba420/Start.gd\"\r\n";
        var expected=loader+Install.Ui+"\r\n"+Install.MainEntry+"\r\n";
        foreach(var input in new[]{loader,expected,"[autoload]\r\n"+Install.Ui+"\r\n"+Install.MainEntry+"\r\n"+loader.Substring(12)}){
            Assert(enc.GetString(Install.Merge(enc.GetBytes(input)))==expected,"preserve and prioritize Tech Tree loader");
            Assert(enc.GetString(Install.Merge(enc.GetBytes(input),true))==expected,"keep 4.2.0 during legacy migration");
        }
        Console.WriteLine("PASS Tech Tree 4.2.0 load order, repair and migration");
        Assert(enc.GetString(Install.Merge(legacy)).Contains("XinbaResearch")&&!clean.Contains("XinbaResearch")&&clean.Contains("Other=")&&clean.IndexOf("FrameStats")>clean.IndexOf("[other]"),"Opt-in 0.8 migration");
        var old="\uFEFF; existing\r\n[autoload]\r\nOther=\"res://other.gd\"\r\nUnitedFront=\"wrong\"\r\nUnitedFrontUI=\"wrong\"\r\nUnitedFront=\"wrong\"\r\n[graphics]\r\nsize=1";
        var original=enc.GetBytes(old);
        string good=enc.GetString(Install.Merge(original));
        Assert(good=="\uFEFF; existing\r\n[autoload]\r\nOther=\"res://other.gd\"\r\n"+Install.Ui+"\r\n"+Install.MainEntry+"\r\n[graphics]\r\nsize=1","cfg repair");
        foreach(string input in new[]{"","[autoload]","[graphics]\na=1","[autoload]\n;comment\n[autoload]\nUnitedFront=\"bad\"\n",old}){
            var b=Install.Merge(enc.GetBytes(input));
            Assert(b.SequenceEqual(Install.Merge(b)),"repeat repair");
        }
        Console.WriteLine("PASS config merge, missing sections, BOM, idempotence, game selection");
        string tag;
        var files=args.Length>0?Install.Unpack(File.ReadAllBytes(args[0]),null):Install.Download(out tag);
        Assert(Install.VersionOf(n=>files[n]).ToString()==Install.Target,"matching installer and client");
        using(var bytes=new MemoryStream()){
            using(var zip=new System.IO.Compression.ZipArchive(bytes,System.IO.Compression.ZipArchiveMode.Create,true)){
                foreach(var pair in files){
                    var data=pair.Value;
                    if(pair.Key==Install.Mod||pair.Key.EndsWith("/active.json")||pair.Key.EndsWith("/Connections.gd"))
                        data=enc.GetBytes(enc.GetString(data).Replace(Install.Target,"0.101.1"));
                    using(var output=zip.CreateEntry(pair.Key).Open())output.Write(data,0,data.Length);
                }
            }
            Reject(()=>Install.Unpack(bytes.ToArray(),"v0.101.1"));
        }
        Console.WriteLine("PASS reject previous client package");
        Assert(files.Keys.Count(k=>k.StartsWith("UnitedFront/icons/"))==15,"officer images");
        Assert(Install.Required.Contains("UnitedFront/icons/rei.png"),"required officer image");
        Console.WriteLine("PASS required officer artwork");
        var oldManifest=enc.GetBytes(enc.GetString(files[Install.Mod]).Replace("\"0.8\"","\"0.7\""));
        Reject(()=>Install.VersionOf(n=>n==Install.Mod?oldManifest:files[n]));
        Reject(()=>Install.VersionOf(n=>n.Contains("/options/")?null:files[n]));
        Console.WriteLine("PASS reject old game target and missing NDIV settings");
        Console.WriteLine("PASS package "+files.Count);
        var nested=Directory.CreateDirectory(Path.Combine(root,"Client","UnitedFront")).FullName;
        File.WriteAllText(Path.Combine(nested,"UI.gd"),"keep");
        bool ok;
        Assert(Install.Inspect(root,out ok).Contains("EXTRA FOLDER")&&!ok,"nested report");
        File.WriteAllBytes(Path.Combine(root,Install.Config),original);
        files[Install.Config]=Install.Merge(original);
        var testBackups=Path.Combine(root,"backups");
        // The longest option file fits, but appending a GUID to it exceeds MAX_PATH.
        var deep=root.Length<165?Path.Combine(root,new string('d',165-root.Length)):root;
        if(deep!=root){
            Directory.CreateDirectory(deep);
            File.Copy(Path.Combine(root,"NDIV.exe"),Path.Combine(deep,"NDIV.exe"));
            Install.Apply(deep,files,null,testBackups);
            Install.Inspect(deep,out ok);
            Assert(ok,"deep game directory");
            Console.WriteLine("PASS deep game directory");
        }
        var backup=Install.Apply(root,files,original,testBackups);
        Assert(File.ReadAllBytes(Path.Combine(backup,Install.Config)).SequenceEqual(original),"backup");
        Assert(Install.Apply(root,files,files[Install.Config],testBackups)=="","no-op");
        var portrait=Path.Combine(root,"UnitedFront","icons","rei.png");
        File.Move(portrait,portrait+".missing");
        Install.Inspect(root,out ok);
        Assert(!ok,"missing portrait flagged");
        File.Move(portrait+".missing",portrait);
        var broken=new Dictionary<string,byte[]>{{"UnitedFront/Connections.gd",enc.GetBytes("broken")}};
        try{Install.Apply(root,broken,files[Install.Config],testBackups);throw new Exception("expected rollback");}catch(IOException){}
        Install.Inspect(root,out ok);
        Assert(ok&&File.ReadAllText(Path.Combine(nested,"UI.gd"))=="keep","rollback and isolation");
        var profile=Path.Combine(root,"UnitedFront","connection.json");
        File.WriteAllText(profile,"{\"poll_seconds\":17}");
        File.WriteAllBytes(Path.Combine(root,Install.Mod),oldManifest);
        File.WriteAllBytes(Path.Combine(root,Install.Config),legacy);
        Install.Inspect(root,out ok);
        Assert(!ok,"reject older installation");
        files[Install.Config]=Install.Merge(legacy,true);
        Install.KeepConnection(root,files);
        var prior=Install.Apply(root,files,legacy,testBackups);
        Install.Inspect(root,out ok);
        Assert(ok&&File.ReadAllText(profile)=="{\"poll_seconds\":17}"&&
            File.ReadAllBytes(Path.Combine(prior,Install.Config)).SequenceEqual(legacy)&&
            File.ReadAllText(Path.Combine(root,Install.Config))==clean,"upgrade to 0.8 and preserve profile");
        Console.WriteLine("PASS upgrade, opt-in Xinba migration and connection preservation");
        Console.WriteLine("PASS folder scan, backup, install, repeat, rollback");
        System.Windows.Forms.Application.EnableVisualStyles();
        using(var app=new Window()){
            app.ShowInTaskbar=false;
            app.Opacity=0;
            app.Show();
            System.Windows.Forms.Application.DoEvents();
            using(var frame=new System.Drawing.Bitmap(app.Width,app.Height)){
                app.DrawToBitmap(frame,new System.Drawing.Rectangle(0,0,frame.Width,frame.Height));
                frame.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"installer-preview.png"));
            }
        }
    }
}
}
