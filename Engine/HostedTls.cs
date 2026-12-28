using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Server.Kestrel.Https;

static class HostedTls {
    public static void Configure(HttpsConnectionAdapterOptions options,string file){
        var bundle=X509CertificateLoader.LoadPkcs12CollectionFromFile(file,Environment.GetEnvironmentVariable("UF_PFX_PASSWORD"));
        var leaf=bundle.Cast<X509Certificate2>().Single(c=>c.HasPrivateKey);
        bundle.Remove(leaf);
        options.ServerCertificate=leaf;
        options.ServerCertificateChain=bundle;
        // Prefer the public X1 path for presentation only when the issuer supplied the bridge.
        if(!OperatingSystem.IsLinux() || !bundle.Cast<X509Certificate2>().Any(c=>
            c.GetNameInfo(X509NameType.SimpleName,false)=="ISRG Root X2" &&
            c.GetNameInfo(X509NameType.SimpleName,true)=="ISRG Root X1"))return;
        using var store=new X509Store(StoreName.Root,StoreLocation.LocalMachine);
        store.Open(OpenFlags.ReadOnly);
        var roots=store.Certificates.Find(X509FindType.FindBySubjectName,"ISRG Root X1",false);
        if(roots.Count==0)return;
        using var chain=new X509Chain();
        chain.ChainPolicy.TrustMode=X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.AddRange(roots);
        chain.ChainPolicy.ExtraStore.AddRange(bundle);
        chain.ChainPolicy.DisableCertificateDownloads=true;
        // Offline check of our own presentation path. Peer validation is unchanged.
        chain.ChainPolicy.RevocationMode=X509RevocationMode.NoCheck;
        if(!chain.Build(leaf)){
            Console.Error.WriteLine("Unable to assemble X1 presentation chain. Using platform default.");
            return;
        }
        var context=SslStreamCertificateContext.Create(leaf,bundle,true,SslCertificateTrust.CreateForX509Collection(roots));
        options.OnAuthenticate=(_,ssl)=>ssl.ServerCertificateContext=context;
        Console.WriteLine("Selected X1 presentation path with {0} intermediates.",context.IntermediateCertificates.Count);
    }
    public static MeterListener Listen(ServerTelemetry metrics){
        var listener=new MeterListener();
        listener.InstrumentPublished=(instrument,l)=>{
            if(instrument.Meter.Name=="Microsoft.AspNetCore.Server.Kestrel" && instrument.Name=="kestrel.tls_handshake.duration")
                l.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<double>((_,_,tags,_)=>{
            foreach(var tag in tags)if(tag.Key=="error.type"){metrics.Handshake(true);return;}
            metrics.Handshake(false);
        });
        listener.Start();
        return listener;
    }
}
