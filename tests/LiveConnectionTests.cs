using System;
using System.Collections.Generic;
using System.IO;
using Fenix52;

internal static class LiveConnectionTests
{
    private sealed class Clock:IClock {public double Now;public Action Tick;public double Milliseconds{get{return Now;}}public void Sleep(int ms){Now+=ms;if(Tick!=null)Tick();}}
    private sealed class Wire:IUart,IUartStatus
    {
        public bool Disposed,Existing,Sent,FailWrite;public byte[] Data=new byte[0];public int Writes;public Action ReadAction,WriteAction;
        public uint LineStatus{get;set;}public uint ReadStatus{get;set;}
        public int Read(byte[] buffer){if(ReadAction!=null)ReadAction();if(Sent||(!Existing&&Writes==0))return 0;Sent=true;Array.Copy(Data,buffer,Data.Length);return Data.Length;}
        public void Write(byte[] data){Writes++;if(data.Length!=2||data[0]!=15||data[1]!=85)throw new Exception("Unexpected TX");if(WriteAction!=null)WriteAction();if(FailWrite)throw new IOException("Partial TX 1/2");}
        public void Dispose(){Disposed=true;}
    }
    private static byte[] Frames(int n){var a=new List<byte>();for(int j=0;j<n;j++){a.Add(255);a.Add(0);for(int i=0;i<92;i++)a.Add((byte)i);}a.Add(255);a.Add(0);return a.ToArray();}
    private static void AutoMarks(LiveConnection s,Action<string> extra)
    {s.Changed=delegate(string stage,string message){if(extra!=null)extra(stage);if(stage=="ENTRY-OFF"||stage=="ENTRY-ON")s.Confirm(s.Ticket);};}
    public static void Run(Action<bool,string> check)
    {
        string root=Path.Combine(Path.GetTempPath(),"fenix-entry-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try {
            var clock=new Clock();var wires=new List<Wire>();int off=0,on=0;double markedOff=-1;bool openedAfterPause=true;
            var search=new LiveConnection(clock,delegate(uint rate){openedAfterPause&=clock.Now-markedOff>=3000;var w=new Wire{Data=rate==10400?Frames(12):new byte[]{15,85}};wires.Add(w);return w;},Path.Combine(root,"success"));
            AutoMarks(search,delegate(string stage){if(stage=="ENTRY-OFF"){off++;markedOff=clock.Now;}if(stage=="ENTRY-ON")on++;});
            bool sameHandle=false,liveReceived=false;uint found=search.Run(delegate(IUart uart,uint rate){sameHandle=Object.ReferenceEquals(uart,wires[0])&&!wires[0].Disposed&&rate==10400;
                wires[0].Sent=false;var live=new LiveSession(clock);var log=new StringWriter();
                live.Changed=delegate(LiveSnapshot snapshot){if(snapshot.Current){liveReceived=true;live.Cancel=true;}};
                try{live.Run(uart,log,rate,false);}catch(OperationCanceledException){}
                liveReceived&=log.ToString().Contains(",RX,FF 00")&&!log.ToString().Contains("TX_ATTEMPT");
            });
            check(found==10400&&search.Attempts==1&&off==1&&on==1,"fixed entry: only 10400, one OFF/ON cycle, then live handoff");
            check(openedAfterPause&&wires.TrueForAll(w=>w.Disposed&&w.Writes==1),"fixed entry: three seconds OFF before open, one exact request per cycle, handles closed");
            check(liveReceived,"fixed entry: continuous LiveSession records frames after handoff with no further TX");
            check(sameHandle,"fixed entry: live receiver inherits the SAME UART without purge or reopen");
            string csv=File.ReadAllText(Path.Combine(root,"success/01-10400-entry.csv"));
            check(csv.IndexOf("TX_ATTEMPT")<csv.IndexOf("TX_OK")&&csv.Contains("RX,FF 00")&&csv.Contains("ignition_on_manual")&&File.ReadAllText(Path.Combine(root,"success/summary.csv")).Contains("stream_confirmed"),"fixed entry: marks, TX intent/result, RX and candidate persisted");
            check(LiveReplay.Read(Path.Combine(root,"success/01-10400-entry.csv")).Frames==12,"fixed entry: saved attempt opens in existing UART replay with ignition metadata");

            clock=new Clock();int opens=0;search=new LiveConnection(clock,delegate(uint rate){opens++;return new Wire();},Path.Combine(root,"permission"));
            bool threw=false;
            search.Cancel=true;threw=false;try{search.Run(null);}catch(OperationCanceledException){threw=true;}
            check(threw&&opens==0,"fixed entry: cancellation before first cycle opens nothing");

            clock=new Clock();var existing=new Wire{Existing=true,Data=Frames(12)};
            search=new LiveConnection(clock,delegate(uint rate){return existing;},Path.Combine(root,"existing"));AutoMarks(search,null);
            check(search.Run(null)==10400&&existing.Writes==0,"fixed entry: existing stream is accepted without any request");

            clock=new Clock();var shortBurst=new Wire{Data=Frames(5)};
            search=new LiveConnection(clock,delegate(uint rate){return shortBurst;},Path.Combine(root,"short"));AutoMarks(search,null);
            check(search.Run(null)==0&&shortBurst.Writes==1,"fixed entry: one five-frame burst cannot satisfy both verification windows");
            clock=new Clock();var echo=new Wire{Data=new byte[]{15,85}};
            search=new LiveConnection(clock,delegate(uint rate){return echo;},Path.Combine(root,"echo"));AutoMarks(search,null);
            check(search.Run(null)==0&&echo.Writes==1,"fixed entry: cable echo is not an ECU frame or success");

            clock=new Clock();var bad=new Wire{Data=Frames(12),LineStatus=0x800};
            search=new LiveConnection(clock,delegate(uint rate){return bad;},Path.Combine(root,"error"));AutoMarks(search,null);
            check(search.Run(null)==0&&File.ReadAllText(Path.Combine(root,"error/01-10400-entry.csv")).Contains("RX_UNTRUSTED"),"fixed entry: UART error bytes retained but cannot confirm baud");

            clock=new Clock();opens=0;var partial=new Wire{FailWrite=true};
            search=new LiveConnection(clock,delegate(uint rate){opens++;return partial;},Path.Combine(root,"partial"));AutoMarks(search,null);
            threw=false;try{search.Run(null);}catch(IOException){threw=true;}
            csv=File.ReadAllText(Path.Combine(root,"partial/01-10400-entry.csv"));
            check(threw&&opens==1&&partial.Disposed&&partial.Writes==1&&csv.Contains("TX_ATTEMPT")&&!csv.Contains("TX_OK")&&csv.Contains("ABORT"),"fixed entry: partial TX aborts the connection, no retry or retry");

            clock=new Clock();opens=0;var readFailure=new Wire{Existing=true,Data=new byte[]{255,0,12,34},ReadStatus=4};
            search=new LiveConnection(clock,delegate(uint rate){opens++;return readFailure;},Path.Combine(root,"read-failure"));AutoMarks(search,null);
            threw=false;try{search.Run(null);}catch(IOException){threw=true;}
            check(threw&&opens==1&&readFailure.Disposed&&readFailure.Writes==0&&File.ReadAllText(Path.Combine(root,"read-failure/01-10400-entry.csv")).Contains("RX_UNTRUSTED,FF 00 0C 22"),"fixed entry: USB read failure retains partial bytes and prevents TX or retry");

            clock=new Clock();var stopped=new Wire();search=new LiveConnection(clock,delegate(uint rate){return stopped;},Path.Combine(root,"cancel-on"));
            search.Changed=delegate(string stage,string message){if(stage=="ENTRY-OFF")search.Confirm(search.Ticket);if(stage=="ENTRY-ON")search.Cancel=true;};
            threw=false;try{search.Run(null);}catch(OperationCanceledException){threw=true;}
            check(threw&&stopped.Writes==0&&stopped.Disposed,"fixed entry: Stop while waiting for ignition II prevents TX");

            clock=new Clock();opens=0;search=new LiveConnection(clock,delegate(uint rate){opens++;return new Wire();},Path.Combine(root,"no-click"));
            threw=false;try{search.Run(null);}catch(TimeoutException){threw=true;}
            check(threw&&opens==0&&search.Waiting==null,"fixed entry: missing OFF confirmation times out instead of assuming consent");

            clock=new Clock();var noOn=new Wire();search=new LiveConnection(clock,delegate(uint rate){return noOn;},Path.Combine(root,"no-on"));
            int old=0;bool staleRejected=false,duplicateRejected=false;
            search.Changed=delegate(string stage,string message){if(stage=="ENTRY-OFF"){old=search.Ticket;search.Confirm(old);duplicateRejected=!search.Confirm(old);}if(stage=="ENTRY-ON")staleRejected=!search.Confirm(old);};
            threw=false;try{search.Run(null);}catch(TimeoutException){threw=true;}
            check(threw&&staleRejected&&duplicateRejected&&noOn.Writes==0&&noOn.Disposed,"fixed entry: duplicate/stale clicks cannot acknowledge the next prompt; ON wait is bounded");

            clock=new Clock();opens=0;search=new LiveConnection(clock,delegate(uint rate){opens++;return new Wire();},Path.Combine(root,"pause-stop"));
            AutoMarks(search,null);clock.Tick=delegate{if(clock.Now>=1000)search.Cancel=true;};
            threw=false;try{search.Run(null);}catch(OperationCanceledException){threw=true;}
            check(threw&&opens==0,"fixed entry: Stop interrupts ignition-OFF pause before opening UART");
        }finally{Directory.Delete(root,true);}
    }
}
