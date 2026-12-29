using System;
using System.Collections.Generic;
using System.IO;
using Fenix52;

internal static class LiveTests
{
    private sealed class Clock : IClock { public double Now;public Action Tick;public double Milliseconds {get{return Now;}}public void Sleep(int ms){Now+=ms;if(Tick!=null)Tick();} }
    private sealed class Uart : IUart
    {
        public byte[] Input=new byte[0];public int Offset,Writes,Chunk=13;public bool FailWrite,Disposed;
        public int Read(byte[] buffer){int n=Math.Min(Chunk,Input.Length-Offset);Array.Copy(Input,Offset,buffer,0,n);Offset+=n;return n;}
        public void Write(byte[] data){Writes++;if(FailWrite)throw new IOException("partial write");if(data.Length!=2||data[0]!=15||data[1]!=85)throw new Exception("unexpected command");}
        public void Dispose(){Disposed=true;}
    }
    private static byte[] Wire(byte[] payload,int frames)
    {
        var b=new List<byte>();for(int f=0;f<frames;f++){b.Add(255);b.Add(0);foreach(byte x in payload){b.Add(x);if(x==255)b.Add(255);}}b.Add(255);b.Add(0);return b.ToArray();
    }
    private static bool Same(byte[] a,byte[] b){if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;}
    public static void Run(Action<bool,string> check)
    {
        byte[] payload=new byte[92];for(int i=0;i<92;i++)payload[i]=(byte)(i==0||i==91?255:i);byte[] wire=Wire(payload,2);
        for(int split=0;split<=wire.Length;split++) {
            var parser=new LiveFrameParser();var a=new byte[split];Array.Copy(wire,a,split);var b=new byte[wire.Length-split];Array.Copy(wire,split,b,0,b.Length);
            var frames=parser.Feed(a,a.Length);frames.AddRange(parser.Feed(b,b.Length));
            if(frames.Count!=2||!Same(frames[0],payload)||!Same(frames[1],payload)||parser.Rejected!=0)throw new Exception("UART split "+split);
        }
        check(true,"live parser: all chunk splits, including FF00 and FFFF boundaries");
        for(int value=0;value<256;value++) {
            for(int i=0;i<92;i++)payload[i]=(byte)value;
            var parser=new LiveFrameParser();var input=Wire(payload,1);var frames=parser.Feed(input,input.Length);
            if(frames.Count!=1||!Same(frames[0],payload))throw new Exception("byte value "+value);
        }
        check(true,"live parser: all byte values including all-FF payload");
        var p=new LiveFrameParser();wire=Wire(payload,1);p.Feed(wire,wire.Length-2);check(p.Frames==0&&p.Pending,"live parser waits for following boundary, never publishes truncated frame");
        var damaged=new List<byte>(Wire(new byte[91],1));damaged.AddRange(Wire(new byte[93],1));damaged.AddRange(new byte[]{255,0,255,17});damaged.AddRange(Wire(new byte[92],2));
        p=new LiveFrameParser();p.Feed(damaged.ToArray(),damaged.Count);check(p.Frames==2&&p.Rejected>=3&&p.Consecutive==2,"live parser rejects short/long/invalid escape and resynchronizes");
        p=new LiveFrameParser();wire=Wire(new byte[50],2);p.Feed(wire,wire.Length);check(p.Frames==0&&p.Rejected==2,"Renault 50-byte payload is not accepted as Volvo 92-byte payload");
        check(Math.Abs(LiveFields.BaudFromPact(0x00230000,4)-10416.6666667)<0.001&&Math.Abs(LiveFields.BaudFromPact(0x00250000,8)-5208.3333333)<0.001,"PACT formula is conditional on supplied clock, TX and RX maximum=4");
        bool bad=false;try{LiveFields.BaudFromPact(0x00230000,Double.NaN);}catch(ArgumentOutOfRangeException){bad=true;}check(bad,"invalid PACT tick rejected");
        check(!LiveFields.Describe(new byte[92],false).Contains("Дроссель")&&LiveFields.Describe(new byte[92],true).Contains("км/ч"),"unknown ECU receives no guessed sensor map");
        var clock=new Clock();var uart=new Uart();var session=new LiveSession(clock);var log=new StringWriter();bad=false;
        try{using(uart){session.Run(uart,log,10417,false);}}catch(TimeoutException){bad=true;}
        check(bad&&uart.Disposed&&uart.Writes==0&&clock.Now>=180000,"no bytes: timeout, zero automatic TX, caller closes UART");
        clock=new Clock();uart=new Uart();session=new LiveSession(clock);log=new StringWriter();session.RequestEntry();clock.Tick=delegate{session.Cancel=true;};bad=false;
        try{session.Run(uart,log,10417,false);}catch(InvalidOperationException){bad=true;}
        check(bad&&uart.Writes==0,"unqualified session cannot send entry bytes");
        clock=new Clock();uart=new Uart();session=new LiveSession(clock);log=new StringWriter();session.RequestEntry();session.RequestEntry();clock.Tick=delegate{session.Cancel=true;};
        try{session.Run(uart,log,10417,true);}catch(OperationCanceledException){}
        check(uart.Writes==1&&session.Requests==1&&log.ToString().Contains("TX_ATTEMPT,0F 55")&&log.ToString().Contains("TX_OK,0F 55"),"entry is explicit, coalesced and logged, no retries");
        clock=new Clock();uart=new Uart {FailWrite=true};session=new LiveSession(clock);log=new StringWriter();session.RequestEntry();bad=false;
        try{using(uart){session.Run(uart,log,10417,true);}}catch(IOException){bad=true;}
        check(bad&&uart.Disposed&&session.Requests==0&&log.ToString().Contains("TX_ATTEMPT")&&!log.ToString().Contains("TX_OK"),"failed write preserves intent and does not claim success");
        byte[] loggedPayload=new byte[92];for(int i=0;i<92;i++)loggedPayload[i]=(byte)(i==50?255:i);
        clock=new Clock();uart=new Uart {Input=Wire(loggedPayload,3)};session=new LiveSession(clock);log=new StringWriter();bool seenCurrent=false,seenStale=false;
        session.Changed=delegate(LiveSnapshot s){if(s.Current)seenCurrent=true;if(s.Stage=="LIVE-STALE"&&s.Payload==null)seenStale=true;};
        clock.Tick=delegate{if(clock.Now>4000)session.Cancel=true;};
        try{session.Run(uart,log,10417,false);}catch(OperationCanceledException){}
        check(seenCurrent&&seenStale&&uart.Writes==0,"stream is live after two frames, stale after silence, stale values hidden");
        string path=Path.GetTempFileName();
        try {
            File.WriteAllText(path,log.ToString());var result=LiveReplay.Read(path);
            check(result.Frames==3&&result.Payload.Length==92&&!result.Current,"hardware log replay recovers frames and never claims currently live");
            check(Same(result.Payload,loggedPayload)&&log.ToString().Contains(LiveEngineering.Revision)&&log.ToString().Contains("FF FF"),"raw UART log retains escaped bytes and formula revision; replay round-trip is exact");
            File.WriteAllText(path,"time_ms,direction,hex\nNaN,RX,FF 00\n");bad=false;try{LiveReplay.Read(path);}catch(FormatException){bad=true;}check(bad,"UART replay rejects invalid timestamp");
            File.WriteAllText(path,"time_ms,direction,hex\n0,RX,GG\n");bad=false;try{LiveReplay.Read(path);}catch(FormatException){bad=true;}check(bad,"UART replay rejects invalid HEX");
        }finally{File.Delete(path);}
        clock=new Clock();uart=new Uart();session=new LiveSession(clock){Cancel=true};log=new StringWriter();session.RequestEntry();
        try{session.Run(uart,log,10417,true);}catch(OperationCanceledException){}
        check(uart.Writes==0,"cancel before entry sends nothing");
    }
}
