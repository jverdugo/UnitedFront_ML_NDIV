using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace UnitedFrontSetup {
class Checks {
    static void Assert(bool b,string test){if(!b)throw new Exception(test);}
    static void Reject(Action a){try{a();}catch(InvalidDataException){return;}throw new Exception("Expected rejection");}
    [STAThread] static void Main(string[] args){
        var enc=Install.Utf;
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
                try{Install.Unpack(bytes.ToArray(),"v0.100.0");throw new Exception("Invalid ZIP accepted");}
                catch(InvalidDataException e){Assert(e.Message.StartsWith("Unexpected or duplicate"),"ZIP rejected at manifest");}
            }
        }
        File.WriteAllBytes(Path.Combine(root,"NDIV.exe"),new byte[0]);
        Assert(Install.Root(Path.Combine(root,"NDIV.exe"))==root,"NDIV path");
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
        var files=args.Length>0?Install.Unpack(File.ReadAllBytes(args[0]),"v0.100.0"):Install.Download(out tag);
        Console.WriteLine("PASS package "+files.Count);
        var nested=Directory.CreateDirectory(Path.Combine(root,"Client","UnitedFront")).FullName;
        File.WriteAllText(Path.Combine(nested,"UI.gd"),"keep");
        bool ok;
        Assert(Install.Inspect(root,out ok).Contains("EXTRA FOLDER")&&!ok,"nested report");
        File.WriteAllBytes(Path.Combine(root,Install.Config),original);
        files[Install.Config]=Install.Merge(original);
        var testBackups=Path.Combine(root,"backups");
        var backup=Install.Apply(root,files,original,testBackups);
        Assert(File.ReadAllBytes(Path.Combine(backup,Install.Config)).SequenceEqual(original),"backup");
        Assert(Install.Apply(root,files,files[Install.Config],testBackups)=="","no-op");
        var broken=new Dictionary<string,byte[]>{{"UnitedFront/Connections.gd",enc.GetBytes("broken")}};
        try{Install.Apply(root,broken,files[Install.Config],testBackups);throw new Exception("expected rollback");}catch(IOException){}
        Install.Inspect(root,out ok);
        Assert(ok&&File.ReadAllText(Path.Combine(nested,"UI.gd"))=="keep","rollback and isolation");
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