using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fenix52;

internal static class D3Tests
{
    private sealed class Clock : IClock, IDeadlineClock
    {
        public int Quantum=1;public double Now;public Action Tick;public double Milliseconds{get{return Now;}}
        public void Sleep(int n){Now+=Math.Ceiling((double)n/Quantum)*Quantum;if(Tick!=null)Tick();}
        public void WaitUntil(double deadline){Now=Math.Max(Now,deadline);if(Tick!=null)Tick();}
    }
    private sealed class Due {public double Time;public byte[] Data;}
    private sealed class Wire : ID3Wire
    {
        public readonly Clock Clock;public byte Module;public uint Rate;public bool Low,Disposed;
        public bool NoEcho,NoKeys,BadKeys,BadAck,BadChecksum,WrongAddress,WrongService,NegativeId,NegativeExtra,Pending,EndFail,ForeverPending;
        public bool TruncatedReply,WrongSelector,CorruptEcho,ReadFailure,FramingFailure,WriteFailure;
        public bool ChangeId,DropReconnect,TripRecord;
        public bool NegativeBefore,NegativeErase,NegativeAfter,NoEraseReply,ExtraErasePayload,KeepCodes,BadAfterChecksum;
        private bool eraseSeen,erased;
        public double WriteDelay;public readonly List<double[]> FrameTimes=new List<double[]>();private readonly List<double> byteTimes=new List<double>();
        public int Chunk=4096,BytesWritten;public Action<byte[]> OnFrame;public uint LineStatus{get;private set;}public uint ReadStatus{get;private set;}
        public readonly List<string> Commands=new List<string>();public readonly List<KeyValuePair<double,bool>> Edges=new List<KeyValuePair<double,bool>>();
        private readonly List<Due> due=new List<Due>();private readonly Queue<byte> rx=new Queue<byte>();private readonly List<byte> tx=new List<byte>();
        private bool scheduled,linked;private double wake=-1;
        public Wire(Clock clock,byte module){Clock=clock;Module=module;}
        private void Schedule(byte[] b,int ms){due.Add(new Due{Time=Clock.Now+ms,Data=b});}
        public void SetRate(uint baud){Rate=baud;}
        public void SetBreak(bool low)
        {
            Low=low;Edges.Add(new KeyValuePair<double,bool>(Clock.Now,low));
            if(low&&wake<0)wake=Clock.Now;
            if(!low&&!scheduled&&wake>=0&&Clock.Now-wake>=1800){scheduled=true;if(!NoKeys&&!(eraseSeen&&DropReconnect)){Schedule(new byte[]{0,0},5);Schedule(new byte[]{0x55,0xd3,BadKeys?(byte)0x08:(byte)0xb0},70);}}
        }
        public byte WakeObserved()
        {
            int value=0;for(int bit=0;bit<8;bit++){double t=Edges.First(e=>e.Value).Key+300+bit*200;bool low=true;foreach(var edge in Edges)if(edge.Key<=t)low=edge.Value;if(!low)value|=1<<bit;}return (byte)value;
        }
        public int Read(byte[] b)
        {
            for(int i=0;i<due.Count;){if(due[i].Time<=Clock.Now){foreach(byte x in due[i].Data)rx.Enqueue(x);due.RemoveAt(i);}else i++;}
            LineStatus=0;ReadStatus=0;int n=Math.Min(Math.Min(b.Length,Chunk),rx.Count);for(int i=0;i<n;i++)b[i]=rx.Dequeue();
            if(Commands.Count>0&&n>0){if(ReadFailure)ReadStatus=4;if(FramingFailure)LineStatus=0x0800;}return n;
        }
        public void Write(byte[] bytes)
        {
            foreach(byte b in bytes){BytesWritten++;
                if(Rate==9600){if(b!=0x55)throw new Exception("unexpected cable probe");if(!NoEcho)Schedule(new byte[]{b},0);continue;}
                if(linked&&WriteFailure)throw new IOException("simulated partial USB write");
                Schedule(new byte[]{linked&&CorruptEcho?(byte)(b^1):b},0);
                if(!linked){if(b!=0x4f)throw new Exception("unexpected handshake TX");linked=true;Schedule(new byte[]{BadAck?(byte)0:(byte)(Module^255)},10);continue;}
                byteTimes.Add(Clock.Now);Clock.Now+=WriteDelay;tx.Add(b);if(tx.Count>0&&tx.Count==(tx[0]&63)+3){
                    var f=tx.ToArray();FrameTimes.Add(byteTimes.ToArray());byteTimes.Clear();tx.Clear();int sum=0;for(int i=0;i<f.Length-1;i++)sum+=f[i];if((sum&255)!=f[f.Length-1]||f[1]!=Module||f[2]!=0x13)throw new Exception("bad request frame");
                    var cmd=f.Skip(3).Take(f.Length-4).ToArray();Commands.Add(D3Protocol.Hex(cmd));if(OnFrame!=null)OnFrame(cmd);
                    byte[] payload;
                    if(cmd[0]==0xb9){
                        if(ForeverPending){for(int k=1;k<=14;k++)Schedule(Frame(Module,new byte[]{0x7e,0xb9,0x23}),k*500);continue;}
                        payload=NegativeId?new byte[]{0x7f,0xb9,0x12}:new byte[]{0xf9,0xf0,0,0x09,0x17,0x16,0x36,0x30,0x30,0x31,0x09,0x16,0x81,0x33,0x30,0x32,0x33};
                        if(eraseSeen&&ChangeId)payload[3]^=1;
                        if(Pending)Schedule(Frame(Module,new byte[]{0x7e,0xb9,0x23}),10);
                    }else if(cmd[0]==0xaf&&cmd[1]==1){
                        eraseSeen=true;if(NoEraseReply)continue;
                        erased=!NegativeErase;
                        payload=NegativeErase?new byte[]{0x7f,0xaf,0x22}:ExtraErasePayload?new byte[]{0xef,1,0x7a}:new byte[]{0xef,1};
                    }else if(cmd[0]==0xae&&cmd[1]==1)payload=(!eraseSeen&&NegativeBefore)||(eraseSeen&&NegativeAfter)?new byte[]{0x7f,0xae,0x12}:erased&&!KeepCodes?new byte[]{0xee,1}:new byte[]{0xee,1,0x10,0xfa};
                    else if(cmd[0]==0xae&&cmd[1]==3)payload=NegativeExtra?new byte[]{0x7f,0xae,0x12}:new byte[]{0xee,3,0x10,0x11,0x13};
                    else if(cmd[0]==0xa0){if(EndFail)continue;payload=new byte[]{0xe0};}
                    else throw new Exception("forbidden command");
                    if(TripRecord&&cmd[0]==0xae)payload=eraseSeen?new byte[]{0xee,1,0x0b}:new byte[]{0xee,1,0x0b,0x07};
                    if(TripRecord&&cmd[0]==0xaf){
                        foreach(int delay in new[]{55,87,135})Schedule(Frame(Module,new byte[]{0x7e,0xaf,0x23}),delay);
                        payload=new byte[]{0x7f,0xaf,0x82};
                    }
                    if(cmd[0]==0xa0){linked=false;scheduled=false;wake=-1;}
                    if(WrongService&&cmd[0]!=0xa0)payload[0]=0xe5;
                    if(WrongSelector&&payload.Length>1)payload[1]=0x44;
                    var reply=Frame(WrongAddress?(byte)0x51:Module,payload);if(BadChecksum||(BadAfterChecksum&&eraseSeen&&cmd[0]==0xae))reply[reply.Length-1]^=1;
                    if(TruncatedReply)reply=reply.Take(reply.Length-1).ToArray();
                    Schedule(reply,TripRecord&&cmd[0]==0xaf?159:Pending&&cmd[0]==0xb9?150:20);
                }
            }
        }
        public void Dispose(){Disposed=true;Low=false;}
    }
    private sealed class FailingLog:StringWriter
    {
        public bool Broken;
        public override void WriteLine(string text){if(Broken)throw new IOException("simulated failed log queue");base.WriteLine(text);}
    }
    private sealed class SlowLog:StringWriter
    {
        private readonly Clock clock;public SlowLog(Clock clock){this.clock=clock;}
        public override void Flush(){clock.Now+=12;}
    }
    private static byte[] Frame(byte ecu,byte[] payload)
    {
        var b=new List<byte>();b.Add((byte)(0x81+payload.Length));b.Add(0x13);b.Add(ecu);b.AddRange(payload);int sum=b.Sum(x=>(int)x);b.Add((byte)(sum&255));return b.ToArray();
    }
    private static Exception Run(Wire wire,D3Session session,StringWriter log,bool erase=false)
    {
        try{using(wire)session.Run(wire,log,wire.Module,erase);return null;}catch(Exception e){return e;}
    }
    public static void Run(Action<bool,string> check)
    {
        check(D3Protocol.Hex(D3Protocol.Request(1,0xae,1))=="83 01 13 AE 01 46"&&D3Protocol.Hex(D3Protocol.Request(0x58,0xae,1))=="83 58 13 AE 01 9D","D3: independent known wire request vectors, no Autocom adapter prefix");
        foreach(byte[] request in new[]{new byte[]{0xaf,2},new byte[]{0xaf,1,0},new byte[]{0xb0,1},new byte[]{0xa5,1,1},new byte[]{0xb2,0x18}}){bool rejected=false;try{D3Protocol.Request(1,request);}catch(InvalidOperationException){rejected=true;}if(!rejected)throw new Exception("write whitelist");}
        bool bad=false;try{D3Protocol.Request(0x58,0xae,3);}catch(InvalidOperationException){bad=true;}
        check(bad,"D3: only AF01 erase allowed; actuators, programming, other erases and SRS AE03 rejected");
        check(D3Protocol.Hex(D3Protocol.Request(1,0xaf,1))=="83 01 13 AF 01 47"&&D3Protocol.Hex(D3Protocol.Request(0x58,0xaf,1))=="83 58 13 AF 01 9E","D3: ABS/SRS AF01 independent frame vectors");
        foreach(byte module in new byte[]{1,0x58})foreach(int chunk in new int[]{1,4096}){
            var c=new Clock();var w=new Wire(c,module){Chunk=chunk};var s=new D3Session(c);var log=new StringWriter();var error=Run(w,s,log,true);
            check(error==null&&s.Result.Erase.StatusCode=="CLEAR-VERIFIED"&&s.Result.Erase.Before.Count==2&&s.Result.Erase.After.Count==0,"D3 clear: before and empty reread "+module+" / "+chunk);
            check(w.Commands.SequenceEqual(module==1?new[]{"B9 F0","AE 01","AE 03","AF 01","AE 01","AE 03","A0"}:new[]{"B9 F0","AE 01","AF 01","A0","B9 F0","AE 01","A0"}),"D3 clear: exact single-erase order "+module);
            double elapsed=w.FrameTimes[w.Commands.LastIndexOf("AE 01")][0]-w.FrameTimes[w.Commands.IndexOf("AF 01")].Last()-20;
            check(module==1?elapsed==550&&!s.Result.SrsRereadDelayMs.HasValue:
                elapsed>=10000&&elapsed<14500&&s.Result.SrsRereadDelayMs==elapsed&&log.ToString().Contains("SRS-RECHECK"),
                "D3 clear: measured interval after final reply "+module+" = "+elapsed+" ms");
            check(log.ToString().Contains("D3-CLEAR-BEFORE")&&log.ToString().Contains("D3-CLEAR-REPLY")&&log.ToString().Contains("CLEAR-VERIFIED"),"D3 clear: all phases in evidence");
        }
        {
            var c=new Clock{Quantum=16};var w=new Wire(c,0x58){TripRecord=true};var s=new D3Session(c);var log=new StringWriter();
            var error=Run(w,s,log,true);
            var elapsed=w.FrameTimes[w.Commands.LastIndexOf("AE 01")][0]-w.FrameTimes[w.Commands.IndexOf("AF 01")].Last()-159;
            check(error==null&&s.Result.Erase.StatusCode=="CLEAR-REJECTED"&&s.Result.Erase.AfterRead&&s.Result.Erase.Before.Count==2&&
                s.Result.Erase.After.Count==1&&s.Result.Erase.After[0].Contains("232")&&w.Commands.Count(x=>x=="AF 01")==1&&
                elapsed>=10000&&log.ToString().Contains("7F AF 82")&&s.Result.CloseConfirmed,
                "D3 SRS: simulated bd6d46f6 pending x3, refusal, single AF, delayed 232 at "+elapsed+" ms");
        }
        foreach(string mode in new[]{"cancel","close","timeout","identity"}){
            var c=new Clock();var w=new Wire(c,0x58){EndFail=mode=="close",DropReconnect=mode=="timeout",ChangeId=mode=="identity"};
            var s=new D3Session(c);var log=new StringWriter();
            if(mode=="cancel")c.Tick=delegate{if(c.Now>6000)s.Cancel=true;};
            var err=Run(w,s,log,true);
            check(err!=null&&s.Result.Erase.StatusCode=="CLEAR-UNKNOWN"&&!s.Result.Erase.AfterRead&&
                w.Commands.Count(x=>x=="AF 01")==1&&w.Commands.Count(x=>x=="AE 01")==1&&!w.Low&&
                (mode!="cancel"||(err is OperationCanceledException&&c.Now<6020&&s.Result.CloseConfirmed))&&
                (mode!="identity"||(err is InvalidDataException&&s.Result.CloseConfirmed))&&
                (mode!="timeout"||err is TimeoutException)&&w.Commands.Count(x=>x=="A0")== (mode=="identity"?2:1),
                "D3 SRS: no success or repeated erase after "+mode);
        }
        foreach(string defect in new[]{"NegativeBefore","NegativeErase","NegativeAfter","NoEraseReply","ExtraErasePayload","KeepCodes","BadAfterChecksum"}){
            var c=new Clock();var w=new Wire(c,0x58);typeof(Wire).GetField(defect).SetValue(w,true);var s=new D3Session(c);var log=new StringWriter();Run(w,s,log,true);
            string expected=defect=="NegativeBefore"?"CLEAR-NOT-SENT":defect=="NegativeErase"?"CLEAR-REJECTED":defect=="KeepCodes"?"CLEAR-REMAIN":"CLEAR-UNKNOWN";
            check(s.Result.Erase.StatusCode==expected&&w.Commands.Count(x=>x=="AF 01")== (defect=="NegativeBefore"?0:1)&&!w.Low,"D3 clear: no false success/retry on "+defect);
            if(defect=="NegativeErase")check(s.Result.Erase.AfterRead,"D3 clear: reread after explicit rejection");
        }
        foreach(bool afterSend in new[]{false,true}){
            var c=new Clock();var w=new Wire(c,0x58);var s=new D3Session(c);var log=new StringWriter();
            w.OnFrame=delegate(byte[] cmd){if(cmd[0]==(afterSend?0xaf:0xae))s.Cancel=true;};Run(w,s,log,true);
            check(!s.Result.Erase.AfterRead&&w.Commands.Count(x=>x=="AF 01")== (afterSend?1:0)&&!w.Low,"D3 clear: cancellation preserves uncertain result and releases line "+afterSend);
        }
        {
            var c=new Clock();var w=new Wire(c,0x58);var s=new D3Session(c);var log=new FailingLog();
            s.Changed=delegate(string code,string detail){if(code=="D3-CLEAR-BEFORE")log.Broken=true;};
            var error=Run(w,s,log,true);
            check(error!=null&&!w.Commands.Contains("AF 01")&&!w.Low&&s.Result.Erase.StatusCode=="CLEAR-NOT-SENT","D3 clear: failed evidence queue prevents erase and still releases line");
        }
        {
            var previous=EvidenceSession.Active;
            var evidence=new EvidenceSession(Path.Combine(Path.GetTempPath(),"Fenix52-clear-tests-"+Guid.NewGuid().ToString("N")));
            EvidenceSession.Active=evidence;
            try{
                foreach(byte module in new byte[]{1,0x58}){
                    var c=new Clock();var w=new Wire(c,module);var s=new D3Session(c);
                    s.Changed=delegate(string code,string detail){evidence.Event(code,detail);};
                    using(var log=EvidenceLog.Open(Path.Combine(evidence.DirectoryOf("logs"),module.ToString("X2")+".csv"),System.Text.Encoding.UTF8))
                        using(w)s.Run(w,log,module,true);
                    evidence.Write(module.ToString("X2")+"-result.txt",s.Result.Text());
                }
                string zip=evidence.Export();string events=File.ReadAllText(Path.Combine(evidence.Root,"events.tsv"));
                check(events.Contains("D3-CLEAR-BEFORE")&&events.Contains("CLEAR-VERIFIED")&&File.Exists(zip),"D3 clear: both modules share asynchronous session log and ZIP");
                Console.WriteLine("CLEAR_D3_EVIDENCE="+zip);
            }finally{EvidenceSession.Active=previous;}
        }
        bad=false;try{D3Protocol.Request(0x7a,0xae,1);}catch(ArgumentException){bad=true;}check(bad,"D3: engine/other ECU addresses rejected");
        check(D3Protocol.WakeByte(1)==1&&D3Protocol.WakeByte(0x58)==0x58,"D3: ABS and SRS slow-init bytes have odd parity");
        foreach(byte module in new byte[]{1,0x58})foreach(int chunk in new int[]{1,2,4096}) {
            var clock=new Clock();var wire=new Wire(clock,module){Chunk=chunk,Pending=true};var s=new D3Session(clock);var log=new StringWriter();Exception failure=Run(wire,s,log);
            check(failure==null&&s.Result.Handshake&&s.Result.Completed&&s.Result.CloseConfirmed&&wire.Disposed&&!wire.Low,"D3: full "+module.ToString("X2")+" session with RX chunk="+chunk);
            check(wire.WakeObserved()==module&&s.Result.CodeReplies==(module==1?2:1)&&wire.Commands.SequenceEqual(module==1?new[]{"B9 F0","AE 01","AE 03","A0"}:new[]{"B9 F0","AE 01","A0"}),"D3: exact init address and finite read-only sequence "+module+" / "+chunk);
            check(s.Result.Id.Contains("9171636")&&s.Result.Id.Contains("9168133")&&s.Result.Text().Contains("FA")&&log.ToString().Contains("PENDING")&&log.ToString().Contains("RX_INIT")&&log.ToString().Contains("TX_ATTEMPT"),"D3: ID, unknown code and complete handshake/request evidence preserved");
        }
        foreach(string defect in new[]{"NoEcho","NoKeys","BadKeys","BadAck","BadChecksum","WrongAddress","WrongService"}) {
            var c=new Clock();var w=new Wire(c,1);typeof(Wire).GetField(defect).SetValue(w,true);var s=new D3Session(c);var log=new StringWriter();var failure=Run(w,s,log);
            check(failure!=null&&!s.Result.Completed&&w.Disposed&&!w.Low&&s.Result.CodeReplies==0&&log.ToString().Contains("D3-ERROR"),"D3: fail closed and preserve evidence for "+defect);
            if(defect=="NoEcho"||defect=="NoKeys"||defect=="BadKeys"||defect=="BadAck")check(w.Commands.Count==0,"D3: no service commands after failed "+defect);
        }
        {
            var c=new Clock();var w=new Wire(c,1){NegativeId=true,NegativeExtra=true};var s=new D3Session(c);var log=new StringWriter();var e=Run(w,s,log);
            check(e==null&&s.Result.Stage=="D3-PARTIAL"&&s.Result.CodeReplies==1&&s.Result.NegativeResponses==2&&s.Result.CloseConfirmed,"D3: unsupported ID/extra-list retains AE01 and marks partial, not fault-free");
        }
        {
            var c=new Clock();var w=new Wire(c,1){ForeverPending=true};var s=new D3Session(c);var log=new StringWriter();var e=Run(w,s,log);
            check(e is TimeoutException&&c.Now<10000&&w.Commands.Count==1&&!w.Low,"D3: endless pending bounded, request never retransmitted");
        }
        {
            var c=new Clock();var w=new Wire(c,0x58){EndFail=true};var s=new D3Session(c);var e=Run(w,s,new StringWriter());
            check(e==null&&s.Result.Completed&&!s.Result.CloseConfirmed&&s.Result.Stage=="D3-PARTIAL"&&s.Result.CodeReplies==1,"D3: missing end acknowledgement keeps successful data and exposes cleanup issue");
        }
        {
            var c=new Clock();var w=new Wire(c,1);var s=new D3Session(c){Cancel=true};var e=Run(w,s,new StringWriter());
            check(e is OperationCanceledException&&w.BytesWritten==0&&w.Disposed,"D3: cancel before start sends nothing");
        }
        {
            var c=new Clock();var w=new Wire(c,1);var s=new D3Session(c);c.Tick=delegate{if(c.Now>=1100)s.Cancel=true;};var e=Run(w,s,new StringWriter());
            check(e is OperationCanceledException&&!w.Low&&w.Commands.Count==0,"D3: cancellation during slow init releases BREAK and sends no command");
        }
        {
            var c=new Clock();var w=new Wire(c,1);var s=new D3Session(c);bool delayed=false;c.Tick=delegate{if(!delayed&&c.Now>=890){delayed=true;c.Now+=80;}};var e=Run(w,s,new StringWriter());
            check(e is IOException&&!w.Low&&w.Commands.Count==0,"D3: Windows timing stall aborts slow-init instead of sending distorted address");
        }
        {
            var c=new Clock();var w=new Wire(c,1);var s=new D3Session(c);w.OnFrame=delegate(byte[] cmd){if(cmd[0]==0xae)s.Cancel=true;};var e=Run(w,s,new StringWriter());
            check(e is OperationCanceledException&&s.Result.Id.Contains("9171636")&&!w.Commands.Contains("A0")&&!w.Low,"D3: stop mid-transaction preserves ID, skips unsafe extra frame");
        }
        {
            var c=new Clock();var w=new Wire(c,1);var s=new D3Session(c);s.Changed=delegate(string code,string detail){if(code=="D3-DTC")s.Cancel=true;};var e=Run(w,s,new StringWriter());
            check(e is OperationCanceledException&&s.Result.CloseConfirmed&&w.Commands.SequenceEqual(new[]{"B9 F0","A0"}),"D3: stop at known boundary closes established ECU session");
        }
        {
            var c=new Clock {Quantum=16};var w=new Wire(c,1);var s=new D3Session(c);var log=new SlowLog(c);var e=Run(w,s,log);
            check(e==null&&s.Result.Completed,"D3: coarse Windows sleeps and slow disk flush still allow complete exchange");
            check(w.FrameTimes.All(f=>f.Zip(f.Skip(1),(a,b)=>b-a).All(g=>g>=5&&g<6)),"D3: 5 ms paced bytes exclude filesystem latency and 16 ms Sleep quantization");
            check(log.ToString().Contains("TX-TIMING")&&log.ToString().Contains("completed=6/6"),"D3: actual host TX timestamps and complete-frame timing retained");
        }
        {
            var c=new Clock();var w=new Wire(c,1){WriteDelay=30};var s=new D3Session(c);var log=new StringWriter();var e=Run(w,s,log);
            check(e is IOException&&w.Commands.Count==0&&log.ToString().Contains("TX-ABORT")&&!w.Low,"D3: guard includes previous Write duration; stalls abort before next byte with no replay");
        }
        {
            var c=new Clock();var w=new Wire(c,1);var s=new D3Session(c);var log=new FailingLog();int edges=0;
            s.Changed=delegate(string code,string detail){if(code=="D3-DTC"){edges=w.Edges.Count;log.Broken=true;}};
            Exception failure=null;try{s.Run(w,log,1);}catch(Exception e){failure=e;}
            check(failure is IOException&&edges>0&&w.Edges.Count>edges&&!w.Low&&!w.Commands.Contains("A0"),"D3: failed logging cannot skip line release or send an unlogged cleanup command");
        }
        var malformed=new byte[]{0xf9,0xf0,0};check(D3Protocol.Identification(malformed).Contains("HEX"),"D3: short/unknown ID kept raw instead of inventing part numbers");
        string extra=D3Offline.Decode("85 13 01 EE 03 10 FA 94");check(extra.Contains("311")&&extra.Contains("FA")&&extra.Contains("EE03"),"D3: offline ABS AE03 reply retains unknown values and maps known code");
        foreach(string defect in new[]{"TruncatedReply","WrongSelector","CorruptEcho","ReadFailure","FramingFailure","WriteFailure"}) {
            var c=new Clock();var w=new Wire(c,1);typeof(Wire).GetField(defect).SetValue(w,true);var s=new D3Session(c);var log=new StringWriter();var e=Run(w,s,log);
            check(e!=null&&!s.Result.Completed&&!w.Low&&w.Disposed&&s.Result.CodeReplies==0&&!w.Commands.Contains("A0")&&c.Now<10000,"D3: bounded abort without retransmission for "+defect);
            if(defect=="ReadFailure"||defect=="FramingFailure")check(log.ToString().Contains("RX_UNTRUSTED")&&log.ToString().Contains("UART-STATUS"),"D3: bytes retained before USB/UART error for "+defect);
        }
    }
}
