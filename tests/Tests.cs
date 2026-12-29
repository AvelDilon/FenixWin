using System;
using System.IO;
using System.Collections.Generic;
using Fenix52;

internal static class Tests
{
    private sealed class FakeInfo : IDeviceInfoApi
    {
        public Device[] Devices=new Device[0];public int Opens,Closes;public uint OpenStatus,DriverStatus,CloseStatus;public bool ThrowLibrary,ThrowDriver;
        public uint LibraryVersion(out uint v) { if(ThrowLibrary)throw new DllNotFoundException("test"); v=0x00030221;return 0; }
        public Device[] Enumerate(){return Devices;}
        public uint Open(string s,out IntPtr h){Opens++;h=OpenStatus==0?new IntPtr(123):IntPtr.Zero;return OpenStatus;}
        public uint DriverVersion(IntPtr h,out uint v){if(ThrowDriver)throw new IOException("test driver failure");v=0x00021236;return DriverStatus;}
        public uint ComPort(IntPtr h,out int p){p=-1;return 0;}
        public uint Close(IntPtr h){Closes++;return CloseStatus;}
    }
    private static bool BadFrame(string hex) { try { D3Offline.Decode(hex);return false; } catch(FormatException) {return true;} }
    private static string Frame(byte ecu,params byte[] data) {
        var b=new List<byte>(); b.Add((byte)(0x81+data.Length));b.Add(0x13);b.Add(ecu);b.AddRange(data);
        int sum=0;foreach(byte x in b)sum+=x;b.Add((byte)(sum&255));return BitConverter.ToString(b.ToArray()).Replace('-',' ');
    }
    private sealed class TestClock : IClock
    {
        public double Now;
        public Action OnSleep;
        public double Milliseconds { get { return Now; } }
        public void Sleep(int ms) { Now+=ms; if(OnSleep!=null) OnSleep(); }
    }
    private sealed class FakeLine : IDiagnosticLine
    {
        private readonly TestClock clock;
        private readonly int[] replies;
        private readonly List<double[]> lows=new List<double[]>();
        public bool Low;
        public int Requests;
        public FakeLine(TestClock clock,params int[] replies) { this.clock=clock; this.replies=replies; }
        public void SetLow(bool low) {
            bool was=Low;Low=low;
            if(was && !low) {
                lows.Clear(); int index=Requests++;
                if(index>=replies.Length) return;
                int code=replies[index];double t=clock.Now+1600;
                foreach(int digit in new int[]{code/100,(code/10)%10,code%10}) {
                    for(int i=0;i<digit;i++) { lows.Add(new double[]{t,t+500});t+=1000; }
                    t+=2500;
                }
            }
        }
        public bool ReadHigh() { if(Low)return false;foreach(var w in lows)if(clock.Now>=w[0] && clock.Now<w[1])return false;return true; }
        public void Dispose() { Low=false; }
    }
    private static int n;
    private static void Check(bool condition,string name) { if(!condition) throw new Exception(name); n++; Console.WriteLine("PASS "+name); }
    private static PulseDecoder Wave(int code,int width,int intraGap,int groupGap)
    {
        var d=new PulseDecoder(); double t=0; d.Feed(t,true); t=400;
        int[] digits={code/100,(code/10)%10,code%10};
        foreach(int digit in digits) {
            for(int i=0;i<digit;i++) { d.Feed(t,false); t+=width; d.Feed(t,true); t+=intraGap; }
            t+=groupGap-intraGap; d.Feed(t,true);
        }
        return d;
    }
    static int Main()
    {
        try {
#if FENIX_X64
            Check(IntPtr.Size==8,"process is x64");
#else
            Check(IntPtr.Size==4,"process is x86");
#endif
            var info=new FakeInfo();var report=DeviceReport.Capture(info,null);
            Check(report.Success && report.Devices.Length==0 && info.Opens==0,"report without cable does not open a device");
            var dev=new Device { Serial="TEST",Description="test FTDI",Type=5,Id=0x04036001,Location=0x1234 };
            info=new FakeInfo { Devices=new Device[]{dev} };report=DeviceReport.Capture(info,null);
            Check(info.Opens==0 && report.Text.Contains("0403:6001") && report.Text.Contains("FT232R"),"enumeration report identifies chip and USB IDs without opening");
            report=DeviceReport.Capture(info,"TEST");
            Check(report.Success && info.Opens==1 && info.Closes==1 && report.Text.Contains("VCP не назначен"),"USB probe closes handle; missing VCP is allowed");
            info=new FakeInfo { Devices=new Device[]{dev},DriverStatus=4 };report=DeviceReport.Capture(info,"TEST");
            Check(!report.Success && info.Closes==1 && report.Text.Contains("FT_IO_ERROR"),"driver query failure closes handle and explains status");
            info=new FakeInfo { Devices=new Device[]{dev},ThrowDriver=true };report=DeviceReport.Capture(info,"TEST");
            Check(!report.Success && info.Closes==1,"exception in query still closes handle");
            info=new FakeInfo { Devices=new Device[]{dev},OpenStatus=3 };report=DeviceReport.Capture(info,"TEST");
            Check(!report.Success && info.Closes==0,"failed open is reported without closing an invalid handle");
            info=new FakeInfo { Devices=new Device[]{dev},CloseStatus=4 };report=DeviceReport.Capture(info,"TEST");
            Check(!report.Success && report.Text.Contains("FT_Close: FT_IO_ERROR"),"close failure is visible");
            info=new FakeInfo { Devices=new Device[]{dev,dev} };report=DeviceReport.Capture(info,"TEST");
            Check(!report.Success && info.Opens==0,"duplicate serial cannot open the wrong adapter");
            info=new FakeInfo { Devices=new Device[]{dev} };report=DeviceReport.Capture(info,"MISSING");
            Check(!report.Success && info.Opens==0,"removed adapter cannot be opened from a stale selection");
            dev.Flags=1;info=new FakeInfo { Devices=new Device[]{dev} };report=DeviceReport.Capture(info,"TEST");
            Check(!dev.SupportsReader && !report.Success && info.Opens==0,"busy device is not opened");dev.Flags=0;
            info=new FakeInfo { ThrowLibrary=true };report=DeviceReport.Capture(info,null);
            Check(!report.Success && report.Text.Contains("ftd2xx.dll"),"missing DLL still produces a useful report");
            Check(!new Device{Type=9,Serial="X"}.SupportsReader && DeviceReport.TypeName(9)=="FT-X","other FTDI detected but not silently supported");
            Check(DeviceReport.Version(0x00030221).Contains("3.02.21"),"FTDI version retains BCD components");
            info=new FakeInfo { Devices=new Device[]{dev},DriverStatus=4 };report=DeviceReport.Capture(info,"TEST");
            Check(report.LastOperation=="FT_GetDriverVersion" && report.ErrorDetail.Contains("FT_IO_ERROR"),"report preserves failed operation across successful close");
            info=new FakeInfo { ThrowLibrary=true };report=DeviceReport.Capture(info,null);
            Check(report.LastOperation=="FT_GetLibraryVersion","missing DLL has an exact stage");
            var workflow=new WorkflowReport();workflow.Begin("USB enumeration");workflow.Record("USB-02","НЕТ КАБЕЛЯ","Кабель не найден","devices=0","Проверить подключение");
            Check(workflow.ToText().Contains("CURRENT / USB-02") && workflow.ToText().Contains("actual: devices=0"),"support report includes current stage and actual evidence");
            workflow.Begin("CSV replay");workflow.Record("FILE-90","ОШИБКА","Файл повреждён","bad row","Сохранить исходник");
            Check(workflow.Attempt==2 && workflow.Events.Count==2 && workflow.Current.Code=="FILE-90","new attempt preserves prior timeline and current failure");
            Check(workflow.ToText().Contains("USB-02") && workflow.ToText().Contains("FILE-90") && workflow.ToText().Contains(workflow.Id),"export correlates all stages with one report ID");
            bool completeCatalog=true;foreach(int code in Profile.KnownCodes) if(FaultCatalog.Find(code)==null)completeCatalog=false;
            Check(completeCatalog && Profile.KnownCodes.Count==39,"all 39 Volvo Fenix codes have descriptions");
            Check(FaultCatalog.Find(121).Description.Contains("давления") && !FaultCatalog.Find(121).Description.Contains("расход"),"121 uses Fenix pressure description, not Motronic MAF");
            Check(FaultCatalog.Find(311).Scope.Contains("спорная") && FaultCatalog.Find(523).Note.Contains("исключает"),"model-year conflicts remain explicit");
            Check(FaultCatalog.Search("2-1-2").Count==1&&FaultCatalog.Search("2-1-2")[0].Code==212,"catalog: hyphenated code selects only the requested record");
            Check(FaultCatalog.Search("521").Count==1&&FaultCatalog.Search("521")[0].Code==521,"catalog: numeric search excludes cross-references in other cards");
            Check(FaultCatalog.Search("abracadabra").Count==0,"catalog: unknown search remains empty");
            Check(FaultCatalog.Find(212).Condition.Contains("4,84")&&FaultCatalog.Find(212).Condition.Contains("1 минуты"),"catalog: Volvo HO2S high-signal threshold and duration preserved");
            Check(FaultCatalog.Find(521).Condition.Contains("ток")&&FaultCatalog.Find(521).Checks.Contains("питание"),"catalog: heater circuit separated from oxygen signal diagnosis");
            Check(FaultCatalog.Find(144).Scope.Contains("АКПП")&&FaultCatalog.Find(524).Scope.Contains("механическая"),"catalog: automatic transmission codes marked for this manual car");
            Check(FaultCatalog.Find(432).Description.Contains("ЭБУ")&&FaultCatalog.Find(513).Condition.Contains("95"),"catalog: ECU-box temperature is not coolant; second threshold is 95 C");
            bool richCatalog=true;foreach(var item in FaultCatalog.Search(""))richCatalog&=item.Condition.Length>0&&item.Checks.Length>0&&item.Scope.Length>0&&item.Source.StartsWith("https://workshop-manuals.com/volvo/v70_1997_factory/");
            Check(richCatalog,"catalog: every entry has condition, checks, applicability and a V70 source");
            Check(FaultCatalog.Find(999)==null && FaultCatalog.Describe(999).Contains("неизвестный"),"unknown code is never assigned a guessed description");
            var contradictory=new CodeCycle();contradictory.Accept(111);bool conflict=false;try{contradictory.Accept(442);}catch(InvalidOperationException){conflict=true;}
            Check(conflict,"111 cannot coexist with fault codes");
            contradictory=new CodeCycle();contradictory.Accept(442);conflict=false;try{contradictory.Accept(111);}catch(InvalidOperationException){conflict=true;}
            Check(conflict,"fault cannot be followed by 111 in the same cycle");
            contradictory=new CodeCycle();contradictory.Accept(111);contradictory.Accept(111);Check(contradictory.Complete,"repeated 111 is a completed no-code cycle");
            Check(D3Offline.Decode(Frame(1,0xEE,1,0x10)).Contains("10 → 311"),"ABS raw hex10 maps to 311");
            Check(D3Offline.Decode(Frame(0x58,0xEE,1,0x10)).Contains("10 → 243"),"SRS hex10 uses separate table, not ABS table");
            Check(D3Offline.Decode(Frame(1,0xEE,1,0xFE)).Contains("неизвестное"),"unmapped raw byte is preserved");
            Check(D3Offline.Decode(Frame(1,0xEE,1)).Contains("в кадре нет кодов"),"empty EE01 is described only as an empty frame");
            Check(D3Offline.Decode(Frame(1,0x7F,0xAE,0x12)).Contains("не список"),"negative response not decoded as faults");
            Check(D3Offline.Decode(Frame(0x58,0x7E,0xB9,0x23)).Contains("промежуточный"),"pending response not decoded as faults");
            Check(BadFrame("84 13 01 EE 01 10 00"),"D3 corrupted checksum rejected");
            Check(BadFrame("85 13 01 EE 01 10 97"),"D3 wrong length rejected");
            Check(BadFrame("83 01 13 AE 01 46"),"request echo rejected as ECU response");
            Check(BadFrame(Frame(0x51,0xEE,1)),"unsupported ECU is not assigned ABS or SRS codes");
            Check(BadFrame("84 13 01 EE 01 1X 97"),"malformed hex rejected");
            Check(BadFrame("84 13 01 EE 01 10 97 00"),"extra bytes rejected instead of ignored");
            Check(Wave(442,500,500,3000).Code==442,"three groups decode 442");
            Check(Wave(111,500,500,3000).Code==111,"111 is a complete code, not silence");
            Check(Wave(524,470,530,2400).Code==524,"timing variation 524");
            Check(Wave(999,510,490,2600).Code==999,"pulse decoder preserves unknown code");
            Check(Wave(442,10,500,3000).Error!=null,"noise rejected instead of false code");
            var d=new PulseDecoder(); d.Feed(0,true);d.Feed(400,false);d.Feed(900,true);
            Check(d.Code==null,"partial input never padded to a code");
            d.Feed(2900,true);Check(d.DigitCount==1 && d.Code==null,"quiet interval finishes one digit only");
            d=new PulseDecoder();d.Feed(0,false);Check(d.Error!=null,"capture starting low rejected");
            d=new PulseDecoder();d.Feed(0,true);d.Feed(6000,true);Check(d.Error!=null,"silence is timeout, not no faults");
            d=new PulseDecoder();d.Feed(0,true);d.Feed(10,false);d.Feed(1600,false);Check(d.Error!=null,"stuck-low line rejected");
            d=new PulseDecoder();d.Feed(0,true); bool bad=false;try { d.Feed(-1,true); }catch(ArgumentException){bad=true;}Check(bad,"invalid timestamp rejected");
            d=new PulseDecoder();d.Feed(0,true);double t=300;for(int i=0;i<10;i++){d.Feed(t,false);t+=500;d.Feed(t,true);t+=500;}Check(d.Error!=null,"ten pulses rejected");
            var c=new CodeCycle();c.Accept(442);c.Accept(123);Check(!c.Complete,"partial cycle not complete");c.Accept(442);Check(c.Complete && c.Codes.Count==2,"return to first code completes cycle");
            c=new CodeCycle();bad=false;try { c.Accept(999); }catch(InvalidOperationException){bad=true;}Check(bad,"unknown code stops cycle");
            c=new CodeCycle();c.Accept(442);c.Accept(123);bad=false;try{c.Accept(123);}catch(InvalidOperationException){bad=true;}Check(bad,"unexpected repeated code stops cycle");
            string temp=Path.Combine(Path.GetTempPath(),"fenix52-tests-"+Guid.NewGuid().ToString("N")+".csv");
            try {
                var clock=new TestClock(); var fake=new FakeLine(clock,111,442,123,442); var messages=new List<string>();
                var session=new ReaderSession(messages.Add,clock);session.Run(fake,temp,false);
                Check(fake.Requests==4 && !fake.Low,"session primes once and stops at first-code repeat");
                Check(session.Requests==4 && session.Samples>0 && session.LastCode==442 && session.LastPhase=="reply_3","session records request/sample counts and exact final phase");
                Check(messages.Exists(s=>s.Contains("442, 123")),"complete session reports unique codes");
                Check(!messages.Exists(s=>s.Contains("Код Fenix: 111")),"priming code not reported as diagnostic result");
                Check(File.ReadAllText(temp).Contains("request_low"),"session records request and response samples");
                clock=new TestClock();fake=new FakeLine(clock);session=new ReaderSession(delegate{},clock);
                clock.OnSleep=delegate { if(fake.Low)session.Cancel=true; };bad=false;
                try { session.Run(fake,temp,false); }catch(OperationCanceledException){bad=true;}
                Check(bad && !fake.Low,"cancel during request releases line");
                clock=new TestClock();fake=new FakeLine(clock);session=new ReaderSession(delegate{},clock);
                bool stalled=false;clock.OnSleep=delegate {if(fake.Low && !stalled){clock.Now+=200;stalled=true;}};bad=false;
                try { session.Run(fake,temp,false); }catch(InvalidOperationException){bad=true;}
                Check(bad && !fake.Low,"polling stall aborts and releases line");
                Check(session.MaxPollGap>100 && session.LastPhase=="request_low","stall report preserves measured gap and phase");
                clock=new TestClock();fake=new FakeLine(clock);session=new ReaderSession(delegate{},clock);bad=false;
                try { session.Run(fake,temp,false); }catch(InvalidOperationException){bad=true;}
                Check(bad && !fake.Low,"no ECU response is an error and releases line");
            } finally { if(File.Exists(temp))File.Delete(temp); }
            LiveTests.Run(Check);
            LiveProfileTests.Run(Check);
            EvidenceTests.Run(Check);
            BackgroundLogTests.Run(Check);
            D3Tests.Run(Check);
            LiveConnectionTests.Run(Check);
            EngineEraseTests.Run(Check);
            Dtm4Tests.Run(Check);
            Console.WriteLine("PASS "+n+" checks; no FTDI or vehicle used.");return 0;
        } catch(Exception e) { Console.Error.WriteLine("FAIL "+e); return 1; }
    }
}

internal static class EngineEraseTests
{
    private sealed class Clock:IClock
    {
        public double Now;public Action Tick;
        public double Milliseconds{get{return Now;}}
        public void Sleep(int ms){Now+=ms;if(Tick!=null)Tick();}
    }
    private sealed class Line:IDiagnosticLine
    {
        private readonly Clock clock;
        private readonly List<double[]> lows=new List<double[]>();
        private double began;private int reads;
        public bool Low,NoAck,BeforeSilent,AfterSilent,KeepCodes;
        public int LongPulses;public readonly List<double> Widths=new List<double>();
        public Line(Clock c){clock=c;}
        public void SetLow(bool low)
        {
            bool previous=Low;Low=low;
            if(!previous&&low)began=clock.Now;
            if(!previous||low)return;
            double width=clock.Now-began;Widths.Add(width);lows.Clear();
            if(width>5000){
                LongPulses++;
                if(LongPulses==1&&!NoAck)lows.Add(new double[]{clock.Now+1000,clock.Now+16000});
                return;
            }
            if((LongPulses==0&&BeforeSilent)||(LongPulses>=2&&AfterSilent))return;
            int code;
            if(LongPulses==0){int[] sequence={111,212,521,212};code=sequence[Math.Min(reads++,3)];}
            else code=KeepCodes?212:111;
            double t=clock.Now+1600;
            foreach(int digit in new[]{code/100,code/10%10,code%10}){
                for(int i=0;i<digit;i++){lows.Add(new double[]{t,t+500});t+=1000;}t+=2500;
            }
        }
        public bool ReadHigh(){if(Low)return false;foreach(var interval in lows)if(clock.Now>=interval[0]&&clock.Now<interval[1])return false;return true;}
        public void Dispose(){Low=false;}
    }
    public static void Run(Action<bool,string> check)
    {
        string path=Path.Combine(Path.GetTempPath(),"fenix-erase-test-"+Guid.NewGuid().ToString("N")+".csv");
        try {
            foreach(string scenario in new[]{"success","keep","before-silent","no-ack","after-silent","cancel-first","cancel-second","cancel-reread","stall"}){
                var clock=new Clock();var line=new Line(clock){KeepCodes=scenario=="keep",BeforeSilent=scenario=="before-silent",NoAck=scenario=="no-ack",AfterSilent=scenario=="after-silent"};
                var s=new ReaderSession(delegate{},clock);bool stalled=false;Exception error=null;
                clock.Tick=delegate {
                    if((scenario=="cancel-first"&&s.LastPhase=="erase_first_low")||
                       (scenario=="cancel-second"&&s.LastPhase=="erase_second_low")||
                       (scenario=="cancel-reread"&&s.LastPhase=="reply_after_prime"))s.Cancel=true;
                    if(scenario=="stall"&&s.LastPhase=="erase_first_low"&&!stalled){clock.Now+=200;stalled=true;}
                };
                try{s.Run(line,path,true);}catch(Exception e){error=e;}
                string expected=scenario=="success"?"CLEAR-VERIFIED":scenario=="keep"?"CLEAR-REMAIN":scenario=="before-silent"?"CLEAR-NOT-SENT":"CLEAR-UNKNOWN";
                check(s.EraseResult.StatusCode==expected&&!line.Low,"Fenix erase: outcome/release on "+scenario);
                check((error==null)==(scenario=="success"||scenario=="keep"),"Fenix erase: failure reported on "+scenario);
                if(scenario=="success"||scenario=="keep"){
                    check(line.LongPulses==2&&s.EraseResult.BeforeRead&&s.EraseResult.AfterRead&&s.EraseResult.Before.Count==2,"Fenix erase: full before/after cycles and two pulses");
                    check(line.Widths.FindAll(x=>x>5000).TrueForAll(x=>x>=5500&&x<=5502),"Fenix erase: both pulse durations exceed5 seconds");
                    string log=File.ReadAllText(path);check(log.Contains("ECU-CLEAR-BEFORE")&&log.Contains("erase_ecu_ack")&&log.Contains("reply_after_")&&log.Contains(expected),"Fenix erase: raw samples and before/after result preserved");
                }
                if(scenario=="no-ack")check(line.LongPulses==1&&!s.EraseResult.CommandCompleted,"Fenix erase: missing ECU acknowledgement prevents second pulse");
                if(scenario=="before-silent")check(line.LongPulses==0&&!s.EraseResult.Attempted,"Fenix erase: no erase before complete DTC cycle");
            }
            var previous=EvidenceSession.Active;
            var evidence=new EvidenceSession(Path.Combine(Path.GetTempPath(),"Fenix52-engine-clear-tests-"+Guid.NewGuid().ToString("N")));
            EvidenceSession.Active=evidence;
            try{
                var clock=new Clock();var line=new Line(clock);var s=new ReaderSession(delegate{},clock);
                s.Run(line,Path.Combine(evidence.DirectoryOf("logs"),"engine-clear.csv"),true);
                evidence.Write("engine-result.txt",s.EraseResult.Text());string zip=evidence.Export();
                check(File.ReadAllText(Path.Combine(evidence.Root,"events.tsv")).Contains("CLEAR-VERIFIED")&&File.Exists(zip),"Fenix erase: queued common events, raw pulses and result exported to ZIP");
                Console.WriteLine("CLEAR_ENGINE_EVIDENCE="+zip);
            }finally{EvidenceSession.Active=previous;}
        }finally{if(File.Exists(path))File.Delete(path);}
    }
}
