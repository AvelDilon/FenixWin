using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Fenix52;

internal static class EvidenceTests
{
    private sealed class Clock : IClock { public double Now;public double Milliseconds { get {return Now;} }public void Sleep(int ms){Now+=ms;} }
    private sealed class ErrorUart : IUart,IUartStatus
    {
        public uint Flags=0x0800;
        public uint LineStatus {get{return Flags;}}public uint ReadStatus {get{return 4;}}
        public int Read(byte[] b){b[0]=255;b[1]=0;b[2]=17;return 3;}
        public void Write(byte[] b){throw new Exception("must not write");}public void Dispose(){}
    }
    public static void Run(Action<bool,string> check)
    {
        Clock clock;bool failed;
        clock=new Clock();var live=new LiveSession(clock);var log=new StringWriter();failed=false;
        try{live.Run(new ErrorUart(),log,9600,false);}catch(InvalidOperationException){failed=true;}
        check(failed&&live.Bytes==3&&log.ToString().Contains("RX_UNTRUSTED,FF 00 11")&&log.ToString().Contains("LINE_ERROR")&&log.ToString().Contains("READ_ERROR"),"UART: line and I/O errors retain bytes, never publish damaged frames");
        live=new LiveSession(new Clock());log=new StringWriter();failed=false;
        try{live.Run(new ErrorUart {Flags=0},log,9600,false);}catch(InvalidOperationException){failed=true;}
        check(failed&&log.ToString().Contains("RX_UNTRUSTED,FF 00 11"),"UART: failed read alone makes returned partial bytes untrusted");
        check(PortableZip.Crc(Encoding.ASCII.GetBytes("123456789"))==0xcbf43926,"ZIP: CRC32 published check vector");
        string parent=Path.Combine(Path.GetTempPath(),"Fenix52-evidence-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(parent);
        // Keep synthetic evidence for independent Python ZIP verification; unique owned test folder.
        var evidence=new EvidenceSession(parent);evidence.Event("TEST","synthetic only\nno hardware");evidence.Write("русский.txt","Пример UTF-8");
        evidence.Flush();
        check(EvidenceSession.Hash(Path.Combine(evidence.Root,"byte-profile.json"))==LiveByteProfile.Sha256,
              "session stores the exact embedded profile, verified by SHA256");
        byte[] random=new byte[131073];new Random(42).NextBytes(random);File.WriteAllBytes(Path.Combine(evidence.Root,"random.bin"),random);
        string rawDir=evidence.DirectoryOf("logs");evidence.Flush();
        string badCsv=Path.Combine(rawDir,"damaged.csv");var wire=new List<byte>();for(int f=0;f<3;f++){wire.Add(255);wire.Add(0);wire.AddRange(new byte[92]);}wire.Add(255);wire.Add(0);
        File.WriteAllText(badCsv,"time_ms,direction,hex\n1,RX_UNTRUSTED,"+BitConverter.ToString(wire.ToArray()).Replace('-',' '));failed=false;
        try { LiveReplay.Read(badCsv); }catch(FormatException){failed=true;}
        check(failed,"UART replay: syntactically valid frames from line-error reads are not trusted");
        File.AppendAllText(badCsv,"\n2,RX,"+BitConverter.ToString(wire.ToArray()).Replace('-',' '));
        check(LiveReplay.Read(badCsv).Frames==3,"UART replay: clean frames after error recover independently");
        string zip=evidence.Export();evidence.Write("later.txt","second export");evidence.Export();
        check(File.Exists(zip)&&!File.Exists(zip+".partial")&&File.ReadAllText(Path.Combine(evidence.Root,"manifest.sha256")).Contains("later.txt"),"evidence: atomic second export with manifest and retained originals");
        check(File.ReadAllText(Path.Combine(evidence.Root,"events.tsv")).Contains("synthetic only\\nno hardware"),"evidence: multiline events escape correctly");
        Console.WriteLine("SYNTHETIC_EVIDENCE="+zip);
    }
}
