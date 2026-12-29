using System;
using System.IO;
using System.Text;
using System.Threading;
using Fenix52;

internal static class BackgroundLogTests
{
    private static string ReadShared(string path) { using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var reader=new StreamReader(file))return reader.ReadToEnd(); }
    public static void Run(Action<bool,string> check)
    {
        string root=Path.Combine(Path.GetTempPath(),"Fenix52-background-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var queue=new BackgroundLog();
        var blocked=new ManualResetEvent(false);var release=new ManualResetEvent(false);
        var produced=new ManualResetEvent(false);var drained=new ManualResetEvent(false);
        Exception producerError=null,barrierError=null;int diskThread=0,producerThread=0;
        string file=Path.Combine(root,"ordered.txt");
        queue.Post(delegate {diskThread=Thread.CurrentThread.ManagedThreadId;blocked.Set();release.WaitOne();},0);
        check(blocked.WaitOne(3000),"background log: test disk worker is blocked");
        var producer=new Thread(delegate(){
            try {
                producerThread=Thread.CurrentThread.ManagedThreadId;
                using(var writer=queue.Open(file,new UTF8Encoding(false))){
                    for(int i=0;i<1000;i++){writer.WriteLine(i.ToString());writer.Flush();}
                }
            }catch(Exception e){producerError=e;}finally{produced.Set();}
        });producer.IsBackground=true;producer.Start();
        try {
            check(produced.WaitOne(3000)&&producerError==null,"background log: 1000 writes, Flush and Dispose finish while disk is blocked");
            check(!File.Exists(file)&&producerThread!=diskThread,"background log: opening and writing occur only on the separate disk thread");
            var barrier=new Thread(delegate(){try{queue.Drain();}catch(Exception e){barrierError=e;}finally{drained.Set();}});
            barrier.IsBackground=true;barrier.Start();
            check(!drained.WaitOne(100),"background log: completion barrier waits for blocked writes");
        }finally{release.Set();}
        check(drained.WaitOne(5000)&&barrierError==null,"background log: barrier finishes after disk resumes");
        string[] lines=File.ReadAllLines(file);bool ordered=lines.Length==1000;
        for(int i=0;i<lines.Length;i++)ordered&=lines[i]==i.ToString();
        check(ordered,"background log: all records retained in enqueue order including final line");

        var evidence=new EvidenceSession(root);
        string csv=Path.Combine(evidence.DirectoryOf("logs"),"open.csv");
        var live=evidence.OpenLog(csv,new UTF8Encoding(false));live.WriteLine("first");
        string zip=evidence.Export();
        check(File.Exists(zip)&&ReadShared(csv).Contains("first"),"background log: export flushes an open capture writer");
        live.WriteLine("last");live.Dispose();evidence.Export();
        check(File.ReadAllText(csv).Contains("last")&&File.ReadAllText(Path.Combine(evidence.Root,"manifest.sha256")).Contains(EvidenceSession.Hash(csv)),"background log: final export waits for queued tail and hashes saved contents");
        Console.WriteLine("ASYNC_EVIDENCE="+zip);

        var bounded=new BackgroundLog(16);var entered=new ManualResetEvent(false);var resume=new ManualResetEvent(false);
        bounded.Post(delegate{entered.Set();resume.WaitOne();},0);check(entered.WaitOne(3000),"background log: bounded queue disk blocked");
        bool overflow=false;try{bounded.Post(delegate{},16);bounded.Post(delegate{},1);}catch(IOException){overflow=true;}finally{resume.Set();}
        bounded.Drain();check(overflow,"background log: queue limit reports overflow instead of blocking or silently dropping data");

        var failed=new BackgroundLog();string failedFile=Path.Combine(root,"failure.txt");
        var held=failed.Open(failedFile,new UTF8Encoding(false));held.WriteLine("saved before failure");failed.Drain();
        failed.Post(delegate{throw new IOException("simulated disk full");},0);
        bool surfaced=false;try{failed.Drain();}catch(IOException e){surfaced=e.InnerException!=null&&e.InnerException.Message.Contains("simulated disk full");}
        check(surfaced,"background log: disk failure reaches export/close barrier");
        bool rejected=false;try{held.WriteLine("cannot be saved");}catch(IOException){rejected=true;}
        check(rejected,"background log: later producers see the persistent disk error");
        using(var exclusive=new FileStream(failedFile,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            check(exclusive.Length>0,"background log: failure closes open files and retains saved data");
    }
}
