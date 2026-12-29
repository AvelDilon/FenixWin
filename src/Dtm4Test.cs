using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Fenix52
{
    // VCC-018237 pp. 2-3. Only the fast path, starting in a fresh ignition cycle.
    // 403K 438E: send 313, 4596 / 3F18: leave DTM4. Enter again at x10.
    // 4365 / 43DC: ECU pulls low for each digit, samples external low during
    // brief releases (FB0D..FB45). 44B6: 223 -> AA. No DTM3 preamble.
    internal sealed class Dtm4Test
    {
        private readonly Dtm4Check target;
        private readonly IClock clock;
        private readonly Action<string> progress;
        private IDiagnosticLine line;
        private TextWriter log;
        // Group samples before enqueueing: a disk error must not change a
        // four-pulse train to three or a final digit from three to two.
        private readonly StringBuilder trace=new StringBuilder(256*1024);
        private void Commit()
        {
            if(trace.Length==0)return;
            log.Write(trace.ToString());trace.Length=0;
        }
        private double previous=-1;
        private bool inTrain;
        internal volatile bool Cancel;
        internal bool Transmitted {get;private set;}
        internal string Phase {get;private set;}
        internal int Pulses {get;private set;}
        internal double MaxGap {get;private set;}
        private const int Fast=50, Slow=500;
        internal Dtm4Test(Dtm4Check check,Action<string> report):this(check,new MonotonicClock(),report){}
        internal Dtm4Test(Dtm4Check check,IClock time,Action<string> report)
        {
            if(check==null||!Dtm4Check.All.Contains(check))throw new ArgumentException("Выберите проверку для B5252S.");
            target=check;clock=time;progress=report;Phase="open";
        }
        private static string Ms(double n){return n.ToString("F3",CultureInfo.InvariantCulture);}
        internal string Summary {
            get {return target.Tag+"; phase="+Phase+"; tx_pulses="+Pulses+"; max_gap_ms="+Ms(MaxGap)+
                "; waveform_sent="+Transmitted+"; actuator_feedback=unknown; cancel_requested="+Cancel;}
        }
        private void CheckCancel(){if(Cancel&&!inTrain)throw new OperationCanceledException();}
        private void Stage(string name,string description)
        {
            Commit();Phase=name;log.WriteLine("# "+Ms(clock.Milliseconds)+" "+name+" "+description);
            if(progress!=null)progress(description);
        }
        private bool Sample(int limit)
        {
            CheckCancel();
            bool high=line.ReadHigh();
            double now=clock.Milliseconds;
            trace.Append(Ms(now)).Append(high?",1,":",0,").AppendLine(Phase);
            if(!inTrain&&trace.Length>=32768)Commit();
            if(previous>=0){
                double gap=now-previous;MaxGap=Math.Max(MaxGap,gap);
                if(gap>limit)throw new InvalidOperationException("Пауза опроса "+Ms(gap)+" мс. Ответ ненадёжен.");
            }
            previous=now;
            return high;
        }
        private void Tick()
        {
            // Thread.Sleep(1) can take a whole Windows scheduler tick.
            var deadline=clock as IDeadlineClock;
            if(deadline!=null)deadline.WaitUntil(clock.Milliseconds+1);
            else clock.Sleep(1);
        }
        private void Quiet(int ms,int limit)
        {
            double end=clock.Milliseconds+ms;
            do {
                if(!Sample(limit))throw new InvalidOperationException("Линия занята. Проверьте подключение.");
                Tick();
            }while(clock.Milliseconds<end);
        }
        private void Drive(bool low)
        {
            line.SetLow(low);
            trace.Append("# TX ").Append(Ms(clock.Milliseconds)).Append(" low=").Append(low).Append(" phase=").AppendLine(Phase);
        }
        private void Hold(bool low,int ms)
        {
            double start=clock.Milliseconds;
            int tolerance=ms==Fast?10:45;
            bool seen=false;
            do {
                bool correct=Sample(tolerance)!=low;
                double elapsed=clock.Milliseconds-start;
                if(correct)seen=true;
                else if(elapsed>=tolerance)throw new InvalidOperationException("Уровень RX не соответствует TX. Проверьте кабель.");
                if(elapsed>=ms) {
                    if(!seen||elapsed>ms+tolerance)throw new InvalidOperationException("Нарушена длительность импульса.");
                    return;
                }
                Tick();
            }while(true);
        }
        // Do not truncate 4 to 3 (all actuators) or 223 to 222 (main relay)
        // on user cancellation. Stop at the next boundary. No automatic retry.
        private void Train(int count,int ms)
        {
            CheckCancel();inTrain=true;
            try {
                for(int i=0;i<count;i++){
                    if(i>0)Hold(false,ms);
                    try{Drive(true);Pulses++;Hold(true,ms);}
                    finally{Drive(false);}
                }
            }finally{inTrain=false;Commit();}
        }
        private void Release()
        {
            double start=clock.Milliseconds;
            while(!Sample(12)){
                if(clock.Milliseconds-start>=10)throw new InvalidOperationException("Линия осталась активной.");
                Tick();
            }
        }
        private double Edge(bool high,int timeout)
        {
            double end=clock.Milliseconds+timeout;
            do{
                if(Sample(14)==high)return clock.Milliseconds;
                Tick();
            }while(clock.Milliseconds<end);
            throw new TimeoutException("Нет ожидаемого перехода на линии ("+Phase+").");
        }
        private void Expect313()
        {
            Release();
            double last=clock.Milliseconds;
            // 7 pulses. Reject a slow DTC, a wrong digit, extra pulses or noise.
            for(int i=0;i<7;i++){
                double start=Edge(false,i==0?5500:1100);
                double gap=start-last;
                bool separator=i==3||i==4;
                if(i==0?gap<2600:separator?gap<170:gap<25||gap>85)
                    throw new InvalidOperationException("Интервалы ответа не совпали с 3-1-3.");
                last=Edge(true,110);
                if(last-start<25||last-start>85)throw new InvalidOperationException("Нет быстрого ответа 3-1-3.");
            }
            Quiet(600,14);
        }
        private void Digit(int number,int count)
        {
            Phase="prompt_"+number;
            Release();
            double start=clock.Milliseconds;
            double edge=Edge(false,700);
            if(edge-start<235)throw new InvalidOperationException("Преждевременный сигнал перед цифрой "+number+".");
            do{
                Tick();
                if(Sample(12))throw new InvalidOperationException("Короткая помеха вместо приглашения ЭБУ.");
            }while(clock.Milliseconds-edge<7);
            Phase="digit_"+number;
            trace.AppendLine("# DIGIT "+number+" count="+count);
            Train(count,Fast);
        }
        internal void RunRecorded(string attempt,string device,Func<IDiagnosticLine> open)
        {
            var evidence=EvidenceSession.Active;
            string path=Path.Combine(evidence.DirectoryOf("logs"),attempt+".csv");
            evidence.Event("DTM4-BEGIN",attempt+"; "+target.Tag+"; DLC_pin=3; ignition=II; engine=off; source=user; device="+device);
            Exception failure=null;
            try{
                evidence.Flush();CheckCancel();
                using(var port=open())Run(port,path);
            }catch(Exception e){failure=e;throw;}
            finally{
                string report=attempt+"; "+Summary+"\r\n"+(failure==null?"":failure.ToString());
                evidence.Event("DTM4-END",report);
                evidence.Write(Path.Combine("reports",attempt+".txt"),report);
                evidence.Flush();
            }
        }
        internal void Run(IDiagnosticLine port,string path)
        {
            if(line!=null)throw new InvalidOperationException("Повторный запуск запрещён.");
            line=port;
            using(log=EvidenceLog.Open(path,new UTF8Encoding(true))){
                try{
                    log.WriteLine("# Fenix52 "+WorkflowReport.Version+" "+target.Tag+", initial_ms=500, fast_ms=50, UTC="+DateTime.UtcNow.ToString("o"));
                    log.WriteLine("time_ms,rx_high,phase");
                    Stage("idle","Проверяю свободную линию");
                    Quiet(800,12);
                    Stage("enter","Вход в DTM4");
                    Train(4,Slow);
                    Stage("speed","Жду ответ ЭБУ 3-1-3");
                    Expect313();
                    Stage("fast","Получен 3-1-3. Передаю "+target.DisplayCode+" по приглашениям ЭБУ");
                    Train(4,Fast);
                    for(int i=0;i<target.Code.Length;i++)Digit(i+1,target.Code[i]-'0');
                    Transmitted=true;
                    Phase="release";Release();
                    Stage("observe",target.Observe);
                    double end=clock.Milliseconds+4200;
                    while(clock.Milliseconds<end){Sample(100);clock.Sleep(2);}
                    Stage("done","Команда передана. Выключите зажигание.");
                }catch(Exception e){Commit();log.WriteLine("# STOP "+e.Message);throw;}
                finally{line.SetLow(false);Commit();log.WriteLine("# "+Summary);}
            }
        }
    }
}
