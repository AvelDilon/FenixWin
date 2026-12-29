using System;
using System.Diagnostics;
using System.Windows.Forms;
namespace Fenix52
{
    internal static class EvidenceUi
    {
        public static string AutoSave()
        {
            return EvidenceSession.Active==null?"":EvidenceSession.Active.Export();
        }
        public static void SaveAsync(Form owner,Action<string> saved,Action<Exception> failed)
        {
            var evidence=EvidenceSession.Active;
            var worker=new System.Threading.Thread(delegate(){
                string archive="";Exception error=null;
                try{archive=evidence.Export();}catch(Exception e){error=e;}
                if(owner.IsDisposed||!owner.IsHandleCreated)return;
                try{owner.BeginInvoke(new Action(delegate{if(owner.IsDisposed)return;if(error==null)saved(archive);else failed(error);}));}catch(InvalidOperationException){}
            });worker.IsBackground=true;worker.Start();
        }
        public static void Export(Form owner)
        {
            SaveAsync(owner,delegate(string path){Process.Start("explorer.exe","/select,\""+path+"\"");},
                delegate(Exception e){MessageBox.Show(owner,"Не удалось сохранить ZIP: "+e.Message,"Файл сеанса",MessageBoxButtons.OK,MessageBoxIcon.Error);});
        }
    }
}
