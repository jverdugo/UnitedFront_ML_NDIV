using System.Diagnostics;

// Aggregate only. Client identifiers stay in memory for the current interval.
sealed class ServerTelemetry(string root,string mode,int minutes) {
    sealed class Sample {
        public int tls_handshakes,tls_failed,rejected_results,rejected_claims,aborted,expired,final_expired,requests,errors,limited,unauthorized,boards,practice_boards,pulses,peak_slots,claims,generated,results,wins,normalized;
        public int squadron_hides,squadron_restores,squadron_hiding_players;
        public long request_body_bytes,response_body_bytes,raw_kills,credited_kills,control_change;
        public double weight_sum,latency_ms;
    }
    readonly object sync=new();
    readonly HashSet<string> clients=[];
    readonly HashSet<string> hidingPlayers=[];
    public void SquadronVisibility(string pilot,bool hidden){
        lock(sync){
            if(hidden){
                sample.squadron_hides++;
                if(hidingPlayers.Add(pilot))sample.squadron_hiding_players++;
            }else sample.squadron_restores++;
        }
    }
    readonly Stopwatch elapsed=Stopwatch.StartNew();
    TimeSpan cpu=CpuTime();
    Sample sample=new();
    int slots,flights,day;
    static TimeSpan CpuTime(){
        using var proc=Process.GetCurrentProcess();
        return proc.TotalProcessorTime;
    }
    readonly object eventLock=new();
    string war="";
    void HttpRejection(HttpContext ctx){
        int code=ctx.Response.StatusCode;
        if(code<400||code==409||ctx.Request.Path!="/v1/result"&&ctx.Request.Path!="/v1/claim")return;
        lock(sync){
            var kind=ctx.Request.Path=="/v1/result"?"result_rejected":"claim_rejected";
            if(kind=="result_rejected")sample.rejected_results++;else sample.rejected_claims++;
            // Keep untrusted traffic bounded even if a client floods the endpoint.
            if(sample.rejected_results+sample.rejected_claims<=100)
                WriteEvent(new{utc=DateTimeOffset.UtcNow,mode,war,day,kind,detail="http_"+code});
        }
    }
    void WriteEvent(object row){
        try{
            var utc=DateTimeOffset.UtcNow;
            lock(eventLock){
                var dir=Directory.CreateDirectory(StatePaths.Under(root,"telemetry","events"));
                File.AppendAllText(StatePaths.Under(dir.FullName,$"{mode}-{utc:yyyy-MM-dd}.jsonl"),Json.Encode(row)+"\n");
            }
        }catch(Exception ex){Console.Error.WriteLine($"Event log skipped ({ex.GetType().Name}).");}
    }
    public void Event(World w,string kind,Lease? lease=null,string? detail=null,string? attempted=null){
        lock(sync){
            switch(kind){
                case "result_rejected": sample.rejected_results++;break;
                case "claim_rejected": sample.rejected_claims++;break;
                case "timeout": sample.expired++;break;
                case "final_timeout": sample.final_expired++;break;
                case "aborted": sample.aborted++;break;
            }
            if(kind.EndsWith("_rejected")&&sample.rejected_results+sample.rejected_claims>100)return;
        }
        WriteEvent(new{utc=DateTimeOffset.UtcNow,mode,war=w.campaign,w.day,w.phase,kind,detail,w.outcome,w.reason,w.held,
            w.final_until,w.restart_at,node=lease?.plan.node,operation=lease?.plan.kind,
            flight=lease!=null?Json.Digest(lease.sortie)[..12]:Guid.TryParseExact(attempted,"N",out _)?Json.Digest(attempted!)[..12]:null,expires=lease?.expires});
    }
    public void Handshake(bool failed){lock(sync){sample.tls_handshakes++;if(failed)sample.tls_failed++;}}
    public void Generated(int count){lock(sync)sample.generated+=count;}
    public void Observe(Snapshot current,Snapshot? previous=null){
        lock(sync){
            day=current.world.day;
            war=current.world.campaign;
            if(previous==null)Event(current.world,"service_open");
            else if(previous.world.campaign!=current.world.campaign)Event(current.world,"war_started",detail:previous.world.campaign);
            else if(previous.world.phase!=current.world.phase)Event(current.world,current.world.phase switch{
                "final"=>"final_operations","active"=>"war_resumed",_=>"war_ended"});
            if(previous!=null&&current.leases.Count>previous.leases.Count)Event(current.world,"claimed",current.leases[^1]);
            if(previous!=null)sample.claims+=Math.Max(0,current.leases.Count-previous.leases.Count);
            flights=current.leases.Count;
            slots=current.leases.Sum(l=>l.pilots?.Length??1);
            sample.peak_slots=Math.Max(sample.peak_slots,slots);
            if(previous==null||previous.world.campaign!=current.world.campaign)return;
            var reports=current.world.reports;
            for(int i=previous.world.reports.Count;i<reports.Count;i++){
                var r=reports[i];
                var flight=previous.leases.Find(l=>l.sortie==r.sortie_id);
                Event(current.world,r.reason==null?"completed":"penalty",flight,r.reason??(r.win?"win":"loss"));
                sample.results++;
                if(r.win)sample.wins++;
                sample.raw_kills+=r.beta;
                if(r.delta is not {} d)continue;
                sample.credited_kills+=d.kills;
                sample.control_change+=d.control;
                if(mode=="multiplayer"){
                    sample.normalized++;
                    sample.weight_sum+=d.weight;
                }
            }
        }
    }
    public async Task Measure(HttpContext ctx,RequestDelegate next){
        long start=Stopwatch.GetTimestamp();
        var original=ctx.Response.Body;
        var counter=new CountingStream(original);
        ctx.Response.Body=counter;
        try{await next(ctx);}
        finally{
            ctx.Response.Body=original;
            HttpRejection(ctx);
            lock(sync){
                if(ctx.Items["pilot"] is string id)clients.Add(id);
                sample.requests++;
                sample.latency_ms+=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                sample.request_body_bytes+=ctx.Request.ContentLength??0;
                sample.response_body_bytes+=counter.bytes;
                if(ctx.Request.Path=="/v1/board")sample.boards++;
                if(ctx.Request.Path=="/v1/practice/board")sample.practice_boards++;
                if(ctx.Request.Path=="/v1/presence")sample.pulses++;
                int code=ctx.Response.StatusCode;
                if(code>=400)sample.errors++;
                if(code==429)sample.limited++;
                if(code==401)sample.unauthorized++;
            }
        }
    }
    public async Task Run(CancellationToken token){
        using var timer=new PeriodicTimer(TimeSpan.FromMinutes(minutes));
        try{while(await timer.WaitForNextTickAsync(token))Write(false);}
        catch(OperationCanceledException) when(token.IsCancellationRequested){}
    }
    public void Write(bool shutdown){
        try{
            var now=DateTimeOffset.UtcNow;
            using var proc=Process.GetCurrentProcess();
            var total=proc.TotalProcessorTime;
            string line;
            lock(sync){
                double seconds=Math.Max(.001,elapsed.Elapsed.TotalSeconds);
                line=Json.Encode(new{
                    utc=now,mode,day,shutdown,seconds,working_set_bytes=proc.WorkingSet64,
                    managed_bytes=GC.GetTotalMemory(false),cpu_cores=(total-cpu).TotalSeconds/seconds,
                    clients=clients.Count,slots,flights,counts=sample,
                    avg_ms=sample.latency_ms/Math.Max(1,sample.requests),
                    generated_per_min=sample.generated*60/seconds,
                    results_per_min=sample.results*60/seconds,
                    normalized_per_min=sample.normalized*60/seconds,
                    mean_weight=sample.normalized==0?(double?)null:sample.weight_sum/sample.normalized
                });
                elapsed.Restart();
                cpu=total;
                clients.Clear();
                hidingPlayers.Clear();
                sample=new(){peak_slots=slots};
            }
            var folder=StatePaths.Under(root,"telemetry");
            Directory.CreateDirectory(folder);
            File.AppendAllText(StatePaths.Under(folder,$"{mode}-{now:yyyy-MM-dd}.jsonl"),line+"\n");
        }catch(Exception ex){
            Console.Error.WriteLine($"Telemetry sample skipped ({ex.GetType().Name}).");
        }
    }

    // Outside compression so response bytes reflect the encoded payload.
    sealed class CountingStream(Stream output):Stream {
        public long bytes;
        public override bool CanRead=>false;
        public override bool CanSeek=>false;
        public override bool CanWrite=>true;
        public override long Length=>throw new NotSupportedException();
        public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override int Read(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
        public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
        public override void SetLength(long length)=>throw new NotSupportedException();
        public override void Flush()=>output.Flush();
        public override Task FlushAsync(CancellationToken ct)=>output.FlushAsync(ct);
        public override void Write(byte[] buffer,int offset,int count){
            output.Write(buffer,offset,count);
            bytes+=count;
        }
        public override Task WriteAsync(byte[] buffer,int offset,int count,CancellationToken ct)=>
            WriteAsync(buffer.AsMemory(offset,count),ct).AsTask();
        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer,CancellationToken ct=default){
            await output.WriteAsync(buffer,ct);
            bytes+=buffer.Length;
        }
    }
}
