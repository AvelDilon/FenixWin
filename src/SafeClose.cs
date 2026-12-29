using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Fenix52
{
    // UI-thread state machine. Workers keep their handles and writers until they
    // finish; only their existing completion callbacks may clear the busy flag.
    public sealed class SafeClose
    {
        private readonly Form form;
        private readonly Func<bool> busy;
        private readonly Action stop;
        private readonly Func<string> snapshot;
        private readonly Action<string> status;
        private readonly Action<string> save;
        private readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
        private bool ready,saving;
        public bool Pending {get;private set;}
        public SafeClose(Form form,Func<bool> busy,Action stop,Func<string> snapshot,Action<string> status)
            :this(form,busy,stop,snapshot,status,null){}
        public SafeClose(Form form,Func<bool> busy,Action stop,Func<string> snapshot,Action<string> status,Action<string> save)
        {
            this.form=form;this.busy=busy;this.stop=stop;this.snapshot=snapshot;this.status=status;
            this.save=save??SaveEvidence;
            timer.Interval=50;timer.Tick+=delegate{FinishIfIdle();};
            form.FormClosing+=Closing;
            form.EnabledChanged+=delegate{if(Pending&&form.Enabled)form.Enabled=false;};
            form.FormClosed+=delegate{timer.Stop();timer.Dispose();};
            form.Disposed+=delegate{timer.Dispose();};
        }
        private static void SaveEvidence(string text)
        {
            var evidence=EvidenceSession.Active;
            if(evidence==null)throw new InvalidOperationException("Общий журнал не открыт.");
            evidence.DirectoryOf("reports");
            evidence.Write(Path.Combine("reports","window-close-"+Guid.NewGuid().ToString("N")+".txt"),text);
            evidence.Event("WINDOW-CLOSE-SAVED","Final window report saved; packaging complete session");
            evidence.Export();
        }
        private void Closing(object sender,FormClosingEventArgs e)
        {
            if(ready)return;
            e.Cancel=true;
            if(Pending)return;
            Pending=true;form.Enabled=false;form.UseWaitCursor=true;
            status("Останавливаю запись и сохраняю. Окно закроется автоматически…");
            try {
                stop();
                // Closing the main window also waits for any owned diagnostic
                // window to finish its own worker and save sequence.
                foreach(Form child in form.OwnedForms)if(!child.IsDisposed&&child.Visible)child.Close();
                timer.Start();
            }catch(Exception error){Failed(error);}
        }
        private void FinishIfIdle()
        {
            if(!Pending||saving||busy())return;
            foreach(Form child in form.OwnedForms)if(!child.IsDisposed&&child.Visible)return;
            timer.Stop();saving=true;
            string text;
            try {text="Window: "+form.GetType().Name+"\r\nApp: "+WorkflowReport.Version+"\r\n"+snapshot();status("Сохраняю общий журнал и ZIP. Окно закроется автоматически…");}
            catch(Exception error){Failed(error);return;}
            var worker=new Thread(delegate(){
                Exception failure=null;try{save(text);}catch(Exception error){failure=error;}
                if(form.IsDisposed)return;
                form.BeginInvoke(new Action(delegate{
                    saving=false;
                    if(failure!=null){Failed(failure);return;}
                    ready=true;Pending=false;form.UseWaitCursor=false;form.Close();
                }));
            });worker.IsBackground=true;worker.Start();
        }
        private void Failed(Exception error)
        {
            timer.Stop();Pending=false;saving=false;form.Enabled=true;form.UseWaitCursor=false;
            try{if(EvidenceSession.Active!=null)EvidenceSession.Active.Event("CLOSE-SAVE-ERROR",error.ToString());}catch{}
            status("Не удалось сохранить ZIP: "+error.Message+". Окно оставлено открытым; исходные записи — в Logs.");
        }
    }
}
