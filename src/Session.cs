using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;

namespace Fenix52
{
    public interface IClock
    {
        double Milliseconds { get; }
        void Sleep(int ms);
    }
    public interface IDeadlineClock { void WaitUntil(double deadline); }
    internal sealed class MonotonicClock : IClock, IDeadlineClock
    {
        private readonly Stopwatch watch=Stopwatch.StartNew();
        public double Milliseconds { get { return watch.Elapsed.TotalMilliseconds; } }
        public void Sleep(int ms) { Thread.Sleep(ms); }
        // Used only for the short D3 inter-byte gap. Does not change system timer settings.
        public void WaitUntil(double deadline) { while(watch.Elapsed.TotalMilliseconds<deadline)Thread.SpinWait(64); }
    }
    public sealed class ReaderSession
    {
        public volatile bool Cancel;
        public Action<string> PhaseChanged;
        public string LastPhase="not_started";
        public long Samples;
        public int Requests;
        public double MaxPollGap;
        public int? LastCode;
        public DtcEraseResult EraseResult { get; private set; }
        private IDiagnosticLine line;
        private TextWriter log;
        private readonly IClock clock;
        private double previousPoll = -1;
        private readonly Action<string> report;
        public ReaderSession(Action<string> report) : this(report,new MonotonicClock()) { }
        public ReaderSession(Action<string> report,IClock clock) { this.report=report; this.clock=clock; }
        private bool Poll(string phase)
        {
            if(phase!=LastPhase) { LastPhase=phase;if(PhaseChanged!=null)PhaseChanged(phase); }
            if (Cancel) throw new OperationCanceledException();
            bool high=line.ReadHigh(); double now=clock.Milliseconds;
            Samples++;if(previousPoll>=0)MaxPollGap=Math.Max(MaxPollGap,now-previousPoll);
            log.WriteLine(now.ToString("F3",CultureInfo.InvariantCulture)+","+(high?"1":"0")+","+phase);
            if (previousPoll>=0 && now-previousPoll>Profile.MaximumPollGapMs)
                throw new InvalidOperationException("Пропуск опроса >100 мс: результат недостоверен. Чтение остановлено.");
            previousPoll=now;
            return high;
        }
        private void Hold(int ms,string phase)
        {
            double end=clock.Milliseconds+ms;
            do { Poll(phase); clock.Sleep(2); } while(clock.Milliseconds<end);
        }
        private void Request(bool prime)
        {
            if (!Poll("before_request")) throw new InvalidOperationException("Перед запросом линия не свободна. Проверьте полярность и подключение.");
            SetLevel(true);
            Requests++;
            try { Hold(Profile.RequestLowMs,"request_low"); }
            finally { SetLevel(false); }
            Hold(Profile.RequestHighMs,"request_high");
            if(prime) Hold(Profile.FirstExtraWaitMs,"prime_wait");
        }
        private void SetLevel(bool low)
        {
            log.WriteLine("# TX_LEVEL_ATTEMPT time_ms="+clock.Milliseconds.ToString("F3",CultureInfo.InvariantCulture)+"; low="+low);log.Flush();
            line.SetLow(low);
            log.WriteLine("# TX_LEVEL_OK time_ms="+clock.Milliseconds.ToString("F3",CultureInfo.InvariantCulture)+"; low="+low);log.Flush();
        }
        private int Receive(string phase)
        {
            var decoder=new PulseDecoder(); double start=clock.Milliseconds;
            while(!decoder.Code.HasValue && decoder.Error==null) {
                bool high=Poll(phase);
                decoder.Feed(clock.Milliseconds-start,high);
                clock.Sleep(2);
            }
            if(decoder.Error!=null) throw new InvalidOperationException(decoder.Error);
            LastCode=decoder.Code.Value;return decoder.Code.Value;
        }
        private void Trace(string code,string detail)
        {
            log.WriteLine("# "+code+" time_ms="+clock.Milliseconds.ToString("F3",CultureInfo.InvariantCulture)+"; "+detail.Replace("\r"," ").Replace("\n"," "));
            var evidence=EvidenceSession.Active;if(evidence!=null)evidence.Event(code,detail);
            report(detail);
        }
        private CodeCycle ReadCycle(string label)
        {
            Request(true);
            int prime=Receive("reply_"+label+"prime");
            Trace("ECU-PRIME","Начальный ответ: "+prime+" (служебный; ещё не результат опроса).");
            var cycle=new CodeCycle();
            for(int i=1;i<=Profile.MaximumRequests;i++) {
                Hold(Profile.BetweenRequestsMs,"between_requests");Request(false);
                int code=Receive("reply_"+label+i);cycle.Accept(code);
                Trace("ECU-CODE",label+" Код Fenix: "+FaultCatalog.Describe(code));
                if(cycle.Complete){Trace("ECU-CYCLE",label+" Первый код повторился. Цикл завершён: "+String.Join(", ",cycle.Codes));return cycle;}
            }
            throw new InvalidOperationException("Достигнут предел 16 запросов без повторения первого кода. Список неполный.");
        }
        private void WaitLevel(bool expected,int timeoutMs,int stableMs,string phase)
        {
            double end=clock.Milliseconds+timeoutMs,since=-1;
            while(clock.Milliseconds<end){
                bool high=Poll(phase);
                if(high!=expected)since=-1;
                else {if(since<0)since=clock.Milliseconds;if(clock.Milliseconds-since>=stableMs)return;}
                clock.Sleep(2);
            }
            throw new TimeoutException("Нет ожидаемого уровня линии на этапе "+phase+". Стирание автоматически не повторяется.");
        }
        private void EraseAndRead(CodeCycle before)
        {
            foreach(int code in before.Codes)EraseResult.Before.Add(code.ToString());
            EraseResult.BeforeRead=true;
            Trace("ECU-CLEAR-BEFORE",EraseResult.Text());
            // A durability barrier ONLY before the timed sequence. No disk waits inside pulses.
            log.Flush();var evidence=EvidenceSession.Active;if(evidence!=null)evidence.Flush();
            previousPoll=-1;
            WaitLevel(true,1000,20,"erase_ready");
            if(Cancel)throw new OperationCanceledException();
            Trace("ECU-CLEAR-BEGIN","Стирание двигателя: первый импульс 5,5 с.");
            EraseResult.Attempted=true;
            try {SetLevel(true);Hold(Profile.EraseHoldMs,"erase_first_low");}
            finally {SetLevel(false);}
            // Ignore our own low echo; require release before accepting a new ECU assertion.
            WaitLevel(true,1000,20,"erase_first_release");
            WaitLevel(false,Profile.EraseResponseTimeoutMs,20,"erase_ecu_ack");
            Trace("ECU-CLEAR-ACK","ЭБУ дал сигнал продолжения; второй импульс 5,5 с.");
            try {SetLevel(true);Hold(Profile.EraseHoldMs,"erase_second_low");}
            finally {SetLevel(false);}
            WaitLevel(true,Profile.EraseResponseTimeoutMs,100,"erase_final_release");
            EraseResult.CommandCompleted=true;
            Hold(1000,"erase_settle");
            Trace("ECU-CLEAR-REREAD","Стирание передано. Повторно читаю полный цикл ошибок двигателя.");
            CodeCycle after=ReadCycle("after_");
            foreach(int code in after.Codes)EraseResult.After.Add(code.ToString());
            EraseResult.AfterRead=true;EraseResult.NoCodesAfter=after.Codes.Count==1&&after.Codes[0]==111;
            Trace(EraseResult.StatusCode,EraseResult.Text());
        }
        public void Run(Device device,string path,bool erase=false)
        {
            LastPhase="usb_open";if(PhaseChanged!=null)PhaseChanged(LastPhase);
            using(var connected=new FtdiLine(device)) Run(connected,path,erase);
        }
        public void Run(IDiagnosticLine connected,string path,bool erase=false)
        {
            EraseResult=erase?new DtcEraseResult{Module="Двигатель Fenix 5.2"}:null;
            using(log=EvidenceLog.Open(path,new System.Text.UTF8Encoding(true)))
            {
                line=connected; previousPoll=-1;Samples=0;Requests=0;MaxPollGap=0;LastCode=null;
                try {
                log.WriteLine("# Fenix52 "+RuntimeInfo.Architecture+" experimental; nominal profile; hardware not qualified");
                log.WriteLine("# capture_start_utc="+DateTime.UtcNow.ToString("o"));
                log.WriteLine("time_ms,rx_high,phase");
                Hold(1000,"idle");
                CodeCycle cycle=ReadCycle(erase?"before_":"");
                if(erase)EraseAndRead(cycle);
                } catch(Exception e) {
                    try{Trace("ECU-ERROR",e.ToString());if(EraseResult!=null)Trace(EraseResult.StatusCode,EraseResult.Text());}catch{}
                    throw;
                } finally { line.SetLow(false); }
            }
        }
    }
}
