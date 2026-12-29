using System;
using System.Collections.Generic;
using System.IO;
using Fenix52;

internal static class Dtm4Tests
{
    // Synthetic line; independent counts and edge times, no driver or vehicle.
    private sealed class Bus : IDiagnosticLine,IClock
    {
        internal string Mode;
        internal int EndFirst=10,EndSecond=12;
        internal double Time,Until,Prompt,Speed,Asserted;
        internal int Prompts,StopAt;
        internal bool Low;
        internal Dtm4Test Session;
        internal readonly List<double> Starts=new List<double>(),Widths=new List<double>();
        public double Milliseconds {get{return Time;}}
        public void Sleep(int ms)
        {
            Time+=ms;
            if(StopAt>0&&Low&&Starts.Count==StopAt)Session.Cancel=true;
            if(Mode=="late"&&Time==6000)Time+=100;
        }
        public void Dispose(){}
        public void SetLow(bool low)
        {
            if(low&&!Low){
                Starts.Add(Time);Asserted=Time;Low=true;
                if(Mode=="usb"&&Starts.Count==9)throw new IOException("synthetic USB failure");
                Prompt=0;
            }
            if(!low&&Low){
                Widths.Add(Time-Asserted);Low=false;
                if(Widths.Count==4&&Mode!="silent")Speed=Time+3640;
                if(Widths.Count==8||Widths.Count==EndFirst||Widths.Count==EndSecond){
                    Prompts++;
                    if(Mode=="missing"+Prompts)return;
                    Prompt=Time+(Mode=="early"?70:352);
                    Until=Prompt+(Mode=="noise"?3:98);
                }
            }
        }
        public bool ReadHigh()
        {
            if(Mode=="busy")return false;
            if(Low)return Mode=="noecho";
            if(Prompt!=0&&Time>=Prompt&&Time<Until)return false;
            if(Speed==0)return true;
            double dt=Time-Speed;
            foreach(int offset in new[]{0,100,200,600,1000,1100,1200}){
                if(Mode=="wrong"&&offset==100)continue;
                if(dt>=offset&&dt<offset+(Mode=="slow"?500:50))return false;
            }
            return !(Mode=="extra"&&dt>=1300&&dt<1350);
        }
    }
    public static void Run(Action<bool,string> check)
    {
        string file=Path.GetTempFileName();
        try{
            string[] modes={"ok","busy","noecho","silent","wrong","slow","extra","missing1","missing2","missing3","early","noise","late","usb","stop3","stop7","stop14"};
            int[] counts={15,0,1,4,4,4,4,8,10,12,8,8,4,9,4,8,15};
            for(int i=0;i<modes.Length;i++){
                string m=modes[i];
                var bus=new Bus{Mode=m,StopAt=m.StartsWith("stop")?Int32.Parse(m.Substring(4)):0};
                var job=new Dtm4Test(Dtm4Check.All[0],bus,null);bus.Session=job;
                Exception failure=null;
                try{job.Run(bus,file);}catch(Exception e){failure=e;}
                check(bus.Starts.Count==counts[i]&&!bus.Low&&(i==0?failure==null&&job.Transmitted:
                    bus.StopAt>0?failure is OperationCanceledException:failure!=null&&!job.Transmitted),
                    "DTM4 "+m+" pulses="+bus.Starts.Count+" release");
                if(i!=0)continue;
                int[] groups={4,4,2,2,3};int k=0;
                foreach(int group in groups)for(int j=0;j<group;j++,k++){
                    int width=k<4?500:50;
                    check(bus.Widths[k]==width&&(j==0? k==0||bus.Starts[k]-bus.Starts[k-1]>300:
                        bus.Starts[k]-bus.Starts[k-1]==2*width),"DTM4 pulse "+k);
                }
                string trace=File.ReadAllText(file);
                check(trace.Contains("rx_high")&&trace.Contains("digit_3")&&trace.Contains("actuator_feedback=unknown"),"DTM4 raw log, no false verdict");
            }
            string[] expected={"223","514","515","342","222","343","115","125","135","145","155"};
            check(Dtm4Check.All.Count==expected.Length,"B5252S: exactly 11 applicable checks");
            for(int i=0;i<expected.Length;i++){
                var target=Dtm4Check.All[i];
                string code=expected[i];
                check(target.Code==code,"B5252S selected "+code);
                int a=code[0]-'0',b=code[1]-'0',c=code[2]-'0';
                var bus=new Bus{Mode="ok",EndFirst=8+a,EndSecond=8+a+b};
                var test=new Dtm4Test(target,bus,null);bus.Session=test;
                test.Run(bus,file);
                int pulse=0;
                foreach(int count in new[]{4,4,a,b,c}){
                    for(int j=0;j<count;j++,pulse++){
                        double period=pulse<4?1000:100;
                        bool gap=pulse==0||(j==0?bus.Starts[pulse]-bus.Starts[pulse-1]>300:
                            bus.Starts[pulse]-bus.Starts[pulse-1]==period);
                        check(gap&&bus.Widths[pulse]==period/2,"DTM4 "+code+" pulse "+pulse);
                    }
                }
                check(bus.Widths.Count==pulse&&test.Transmitted&&!bus.Low&&bus.Prompts==3
                    &&File.ReadAllText(file).Contains("DTM4="+code+"; component="+target.Name),"Single command "+code);
                var missing=new Bus{Mode="missing3",EndFirst=8+a,EndSecond=8+a+b};
                var interrupted=new Dtm4Test(target,missing,null);missing.Session=interrupted;
                bool timeout=false;
                try{interrupted.Run(missing,file);}catch(TimeoutException){timeout=true;}
                check(timeout&&!interrupted.Transmitted&&!missing.Low&&missing.Starts.Count==8+a+b,"No blind final digit "+code);
            }
            var previous=EvidenceSession.Active;
            try{
                var evidence=new EvidenceSession(Path.Combine(Path.GetTempPath(),"fenix-dtm4-tests-20261220","evidence"));
                EvidenceSession.Active=evidence;
                var bus=new Bus{Mode="ok"};
                var test=new Dtm4Test(Dtm4Check.All[0],bus,null);bus.Session=test;
                test.RunRecorded("dtm4-test-223","SYNTHETIC",delegate{return bus;});
                string zip=evidence.Export();
                check(File.Exists(zip)&&File.ReadAllText(Path.Combine(evidence.Root,"events.tsv")).Contains("DTM4-END")
                    &&File.ReadAllText(Path.Combine(evidence.Root,"reports","dtm4-test-223.txt")).Contains("tx_pulses=15")
                    &&File.ReadAllText(Path.Combine(evidence.Root,"logs","dtm4-test-223.csv")).Contains("prompt_3"),
                    "DTM4 exported exchange, settings and report");
                Console.WriteLine("DTM4_ZIP="+zip);
            }finally{EvidenceSession.Active=previous;}
        }finally{File.Delete(file);}
    }
}
