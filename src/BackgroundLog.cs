using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace Fenix52
{
    // A single ordered disk queue. Producers never wait for disk writes or Flush.
    // Invoke is an explicit barrier for export/shutdown and pre-erase evidence,
    // never inside acquisition, timed pulses or paced UART byte transmission.
    public sealed class BackgroundLog
    {
        private sealed class Job { public Action Action; public int Cost; public ManualResetEvent Done; public Exception Error; }
        private readonly object gate=new object();
        private readonly Queue<Job> jobs=new Queue<Job>();
        private readonly HashSet<StreamWriter> writers=new HashSet<StreamWriter>();
        private readonly Thread worker;
        private readonly int limit;
        private int queuedBytes;
        private Exception failure;
        public BackgroundLog():this(16*1024*1024){}
        public BackgroundLog(int byteLimit)
        {
            if(byteLimit<=0)throw new ArgumentOutOfRangeException("byteLimit");
            limit=byteLimit;worker=new Thread(Run);worker.IsBackground=true;worker.Name="Fenix52 log writer";worker.Start();
        }
        private void Enqueue(Job job)
        {
            lock(gate){
                if(failure!=null&&job.Done==null)throw new IOException("Не удалось сохранить журнал.",failure);
                if(job.Done==null&&(queuedBytes+job.Cost>limit||jobs.Count>=10000))throw new IOException("Очередь журнала переполнена: диск не успевает сохранять данные.");
                jobs.Enqueue(job);queuedBytes+=job.Cost;Monitor.Pulse(gate);
            }
        }
        public void Post(Action action,int bytes) { Enqueue(new Job {Action=action,Cost=Math.Max(0,bytes)}); }
        public void Invoke(Action action)
        {
            if(Thread.CurrentThread==worker)throw new InvalidOperationException("Recursive disk queue barrier");
            var job=new Job {Action=action,Done=new ManualResetEvent(false)};
            try {Enqueue(job);job.Done.WaitOne();if(job.Error!=null)throw new IOException("Не удалось сохранить журнал.",job.Error);}
            finally{job.Done.Dispose();}
        }
        public void Drain(){Invoke(delegate{foreach(var w in writers)w.Flush();});}
        private void Run()
        {
            while(true){
                Job job;
                lock(gate){while(jobs.Count==0)Monitor.Wait(gate);job=jobs.Dequeue();queuedBytes-=job.Cost;}
                try{if(failure!=null)throw failure;job.Action();}
                catch(Exception e){
                    bool first;lock(gate){first=failure==null;if(first)failure=e;}job.Error=e;
                    if(first){foreach(var writer in writers){try{writer.Dispose();}catch{}}writers.Clear();}
                }
                finally{if(job.Done!=null)job.Done.Set();}
            }
        }
        public TextWriter Open(string path,Encoding encoding)
        {
            var output=new QueuedWriter(this,encoding);
            Post(delegate{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                output.Writer=new StreamWriter(new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.ReadWrite),encoding);
                writers.Add(output.Writer);
            },0);
            return output;
        }
        public void FlushStreams(){foreach(var w in writers)w.Flush();} // worker only
        private sealed class QueuedWriter:TextWriter
        {
            private readonly BackgroundLog owner;
            internal StreamWriter Writer;
            private bool closed;
            private readonly Encoding encoding;
            public QueuedWriter(BackgroundLog owner,Encoding encoding){this.owner=owner;this.encoding=encoding;}
            public override Encoding Encoding{get{return encoding;}}
            public override void Write(string text){if(closed)throw new ObjectDisposedException("log");if(text==null)return;owner.Post(delegate{Writer.Write(text);},text.Length*2);}
            public override void Write(char value){Write(value.ToString());}
            public override void WriteLine(string text){Write((text??"")+NewLine);}
            public override void Flush(){if(!closed)owner.Post(delegate{Writer.Flush();},0);}
            protected override void Dispose(bool disposing)
            {
                if(disposing&&!closed){closed=true;owner.Post(delegate{Writer.Dispose();owner.writers.Remove(Writer);},0);}
                base.Dispose(disposing);
            }
        }
    }
    public static class EvidenceLog
    {
        public static TextWriter Open(string path,Encoding encoding)
        {
            var evidence=EvidenceSession.Active;
            if(evidence!=null)return evidence.OpenLog(path,encoding);
            // Isolated offline/unit-test operation, without an application session.
            return new StreamWriter(path,false,encoding);
        }
    }
}
