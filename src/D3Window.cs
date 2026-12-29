using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Fenix52
{
    // Shared fault window. Each block retains its own transport and decoder.
    public sealed class D3Window : Form
    {
        private readonly Device device;
        private readonly RoundedButton prepare=new RoundedButton(),abs=new RoundedButton(),erase=new RoundedButton(),reset=new RoundedButton();
        private readonly DarkTextBox output=new DarkTextBox();
        private readonly ComboBox moduleChoice=new DarkComboBox();
        private readonly Label stage=new Label(),detail=new Label(),identity=new Label();
        private bool busy,stopping;
        private D3Session session;
        private ReaderSession engineSession;
        // 0: ignition off; 1: cable position; 2: ignition II; 3: ready.
        private int preparation;
        public D3Window(Device selected):this(selected,0){}
        public D3Window(Device selected,bool srsSelected):this(selected,srsSelected?2:1){}
        private D3Window(Device selected,int selectedModule)
        {
            Theme.ApplyWindow(this);device=selected;Text="Ошибки двигателя / ABS / SRS · Fenix52 "+WorkflowReport.Version;
            Size=new Size(1020,780);MinimumSize=new Size(980,730);
            BackColor=Theme.Background;ForeColor=Theme.Text;Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterParent;
            var grid=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(22)};
            foreach(int h in new int[]{48,110,48,48})grid.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(grid);
            grid.Controls.Add(new Label {Text="ОШИБКИ ДВИГАТЕЛЯ / ABS / SRS",Font=new Font("Segoe UI",19,FontStyle.Bold),Dock=DockStyle.Fill});
            var card=new RoundedPanel {Dock=DockStyle.Fill};
            var text=new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,BackColor=Theme.Panel};
            foreach(int h in new int[]{30,25,25})text.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
            foreach(var l in new Label[]{stage,detail,identity}){l.Dock=DockStyle.Fill;l.BackColor=Theme.Panel;text.Controls.Add(l);}
            stage.Font=new Font("Segoe UI",13,FontStyle.Bold);identity.ForeColor=Theme.Muted;card.Controls.Add(text);grid.Controls.Add(card);
            var selection=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
            selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));selection.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,210));
            selection.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            moduleChoice.Items.AddRange(new object[]{"Двигатель","ABS","SRS"});moduleChoice.SelectedIndex=selectedModule;
            moduleChoice.Width=260;moduleChoice.Anchor=AnchorStyles.Top|AnchorStyles.Left;moduleChoice.Margin=Padding.Empty;selection.Controls.Add(moduleChoice,0,0);grid.Controls.Add(selection);
            var actions=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false};
            Button(prepare,"Зажигание 0",240);Button(abs,"Начать чтение",185);Button(erase,"Стереть ошибки",180);Button(reset,"Выбрать другой блок",210);
            reset.Anchor=AnchorStyles.Top|AnchorStyles.Right;reset.Margin=Padding.Empty;selection.Controls.Add(reset,1,0);
            prepare.Primary=true;abs.Primary=true;actions.Controls.AddRange(new Control[]{prepare,abs,erase});grid.Controls.Add(actions);
            var body=new RoundedPanel {Dock=DockStyle.Fill};
            output.BackColor=Theme.Panel;output.ForeColor=Theme.Text;output.BorderStyle=BorderStyle.None;
            output.Multiline=true;output.ReadOnly=true;output.ScrollBars=ScrollBars.Vertical;output.Dock=DockStyle.Fill;output.Font=new Font("Consolas",11);
            body.Controls.Add(new SlimScrollHost(output){Dock=DockStyle.Fill});grid.Controls.Add(body);
            identity.Text=device==null?"Кабель не выбран — найдите его в главном окне.":device.ToString();
            prepare.Click+=delegate{ConfirmPreparation();};
            abs.Click+=delegate{if(busy)CancelWork();else StartSelected(false);};
            erase.Click+=delegate{StartSelected(true);};
            reset.Click+=delegate{ResetPreparation();};
            moduleChoice.SelectedIndexChanged+=delegate{if(!busy&&preparation==0)ShowPreparation();};
            new SafeClose(this,delegate{return busy;},CancelWork,
                delegate{return stage.Text+"\r\n"+detail.Text+"\r\n"+output.Text;},
                delegate(string message){stage.Text="DTC-CLOSE";detail.Text=message;});
            ShowPreparation();
        }
        private string ModuleName {get{return moduleChoice.SelectedIndex==0?"Двигатель":moduleChoice.SelectedIndex==1?"ABS":"SRS";}}
        private int CablePin {get{return moduleChoice.SelectedIndex==0?3:7;}}
        private static void Button(RoundedButton b,string text,int width){b.Text=text;b.Size=new Size(width,Theme.ControlHeight);b.Margin=new Padding(0,0,9,0);}
        private void Buttons()
        {
            bool can=!busy&&device!=null&&device.SupportsReader,ready=preparation==3;
            moduleChoice.Enabled=!busy&&preparation==0;
            prepare.Visible=!ready;prepare.Enabled=can;
            prepare.Text=preparation==0?"Зажигание 0":preparation==1?"Кабель: положение "+CablePin:"Зажигание II";
            abs.Visible=ready;abs.Enabled=busy?!stopping:can&&ready;abs.Text=busy?(stopping?"Останавливаю…":"Остановить"):"Начать чтение";
            erase.Visible=ready;erase.Enabled=can&&ready;
            reset.Visible=preparation>0;reset.Enabled=!busy;
        }
        private void ShowPreparation()
        {
            stage.Text="DTC-SETUP-"+preparation+" · "+ModuleName;
            detail.Text=preparation==0?"Выключите зажигание: ключ в положение 0.":preparation==1?"Установите переключатель кабеля в положение "+CablePin+".":preparation==2?"Включите зажигание II. Двигатель не запускайте.":"Выберите чтение или стирание ошибок.";
            Buttons();
        }
        private void ConfirmPreparation()
        {
            if(busy||preparation>=3||device==null||!device.SupportsReader)return;
            string mark=preparation==0?"ignition=0":preparation==1?"cable_position="+CablePin:"ignition=II; engine=off";
            try{EvidenceSession.Active.Event("DTC-SETUP",ModuleName+"; "+mark+"; source=user_confirmation; measured=false");}
            catch(Exception e){stage.Text="LOG-ERROR";detail.Text=e.Message;return;}
            output.AppendText(DateTime.Now.ToString("HH:mm:ss")+" · "+ModuleName+" · "+prepare.Text+"\r\n");
            preparation++;ShowPreparation();
        }
        private void ResetPreparation()
        {
            if(busy)return;
            try{EvidenceSession.Active.Event("DTC-SETUP-RESET",ModuleName+"; next_operation_requires_all_confirmations=true");}
            catch(Exception e){stage.Text="LOG-ERROR";detail.Text=e.Message;return;}
            preparation=0;ShowPreparation();
        }
        private void CancelWork()
        {
            if(!busy)return;
            stopping=true;if(session!=null)session.Cancel=true;if(engineSession!=null)engineSession.Cancel=true;
            stage.Text="DTC-STOP · Завершаю опрос";Buttons();
        }
        private void StartSelected(bool eraseRequested)
        {
            if(busy||preparation!=3||device==null||!device.SupportsReader)return;
            if(moduleChoice.SelectedIndex==0)StartEngine(eraseRequested);
            else Start(moduleChoice.SelectedIndex==1?(byte)1:(byte)0x58,eraseRequested);
        }
        private void Post(string code,string message)
        {
            BeginInvoke(new Action(delegate{
                if(!stopping){stage.Text=code+" · "+ModuleName;detail.Text=message.Split(new char[]{'\r','\n'})[0];}
                output.AppendText(DateTime.Now.ToString("HH:mm:ss")+" ["+code+"] "+message+"\r\n\r\n");
            }));
        }
        private void BeginOperation(string label,bool eraseRequested)
        {
            busy=true;stopping=false;Buttons();
            stage.Text="DTC-OPEN · "+label;
            detail.Text=eraseRequested?"Читаю ошибки перед стиранием…":"Читаю ошибки…";
            output.AppendText("\r\n—— "+label+" · "+(eraseRequested?"Стирание и перечитывание":"Чтение")+" ——\r\n");
        }
        private string Settings(string module,int pin)
        {
            return "module="+module+"\r\nDLC_pin="+pin+"\r\nignition_off_confirmed=true\r\ncable_position_confirmed=true\r\nignition_II_confirmed=true\r\nconfirmation_source=user\r\nconditions_measured=false\r\ndevice="+device+"\r\napp="+WorkflowReport.Version+"\r\n";
        }
        private void Complete(string label,string code,string summary,string result,Exception failure)
        {
            busy=false;stopping=false;session=null;engineSession=null;Buttons();
            output.AppendText("\r\n"+label+" · результат\r\n"+result+(failure==null?"":"\r\n"+failure.Message)+"\r\n\r\n");
            stage.Text=failure==null?code+" · "+label:failure is OperationCanceledException?"DTC-STOPPED · "+label:"DTC-ERROR · "+label;
            detail.Text=failure==null?summary:failure.Message;
        }
        private void StartEngine(bool eraseRequested)
        {
            var evidence=EvidenceSession.Active;
            string name="engine-"+(eraseRequested?"clear-":"read-")+DateTime.UtcNow.ToString("HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6);
            string logPath,reportPath;
            try{
                logPath=Path.Combine(evidence.DirectoryOf("logs"),name+".csv");reportPath=Path.Combine(evidence.DirectoryOf("reports"),name+".txt");
                evidence.Write(name+"-settings.txt",Settings("engine",3));
                evidence.Event("ECU-BEGIN",name+"; operation="+(eraseRequested?"erase_and_reread":"read")+"; device="+device);
            }catch(Exception e){stage.Text="LOG-ERROR";detail.Text=e.Message;return;}
            var transcript=new StringBuilder();
            engineSession=new ReaderSession(delegate(string message){transcript.AppendLine(message);Post("ECU",message);});
            var current=engineSession;
            current.PhaseChanged=delegate(string phase){
                BeginInvoke(new Action(delegate{if(!stopping){stage.Text="ECU-READ · Двигатель";detail.Text="Фаза: "+phase;}}));
            };
            BeginOperation("Двигатель",eraseRequested);
            var worker=new Thread(delegate(){
                Exception failure=null;
                try{current.Run(device,logPath,eraseRequested);}catch(Exception e){failure=e;}
                string facts="phase="+current.LastPhase+"; requests="+current.Requests+"; samples="+current.Samples+"; max_poll_gap_ms="+current.MaxPollGap.ToString("F3",CultureInfo.InvariantCulture)+"; last_code="+current.LastCode;
                string result=current.EraseResult==null?transcript.ToString():current.EraseResult.Text();
                try{
                    evidence.Event("ECU-END",name+"; "+facts+"; failure="+(failure==null?"":failure.ToString()));
                    evidence.WritePath(reportPath,"FENIX52 ENGINE / "+evidence.Id+" / "+name+"\r\n"+facts+"\r\n"+transcript+"\r\n"+result+"\r\n"+(failure==null?"":failure.ToString()));
                    evidence.Export();
                }catch(Exception e){failure=failure==null?e:new AggregateException(failure,e);}
                BeginInvoke(new Action(delegate{
                    Complete("Двигатель",current.EraseResult==null?"ECU-30":current.EraseResult.StatusCode,current.EraseResult==null?"Цикл чтения завершён.":current.EraseResult.Summary,result,failure);
                }));
            });worker.IsBackground=true;worker.Start();
        }
        private void Start(byte module,bool eraseRequested=false)
        {
            if(busy||preparation!=3||device==null||!device.SupportsReader)return;
            var evidence=EvidenceSession.Active;string label=module==1?"ABS":"SRS";
            string name="d3-"+label.ToLowerInvariant()+(eraseRequested?"-clear":"")+"-"+DateTime.UtcNow.ToString("HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6);
            string logPath,reportPath;
            try{
                logPath=Path.Combine(evidence.DirectoryOf("logs"),name+".csv");reportPath=Path.Combine(evidence.DirectoryOf("reports"),name+".txt");
                evidence.Write(name+"-settings.txt",Settings(module.ToString("X2"),7)+"baud=10400\r\nframing=8N1\r\n");
                evidence.Event("D3-BEGIN",name+"; operation="+(eraseRequested?"erase_and_reread":"read")+"; device="+device);
            }catch(Exception e){stage.Text="LOG-ERROR";detail.Text=e.Message;return;}
            session=new D3Session(new MonotonicClock());var current=session;current.Result.Module=module;
            current.Changed=delegate(string code,string message){evidence.Event(code,name+"; "+message);Post(code,message);};
            BeginOperation(label,eraseRequested);
            var worker=new Thread(delegate(){
                Exception failure=null;
                try{using(var log=EvidenceLog.Open(logPath,new UTF8Encoding(false)))using(var wire=new FtdiUart(device,10400))current.Run(wire,log,module,eraseRequested);}
                catch(Exception e){failure=e;}
                try{
                    string result=current.Result.Text();if(failure!=null){evidence.Event("D3-WORKER-ERROR",name+"; "+failure);result+="\r\nWORKER ERROR:\r\n"+failure;}
                    evidence.WritePath(reportPath,"FENIX52 D3 / "+evidence.Id+" / "+name+"\r\n"+result);evidence.Export();
                }catch(Exception e){failure=failure==null?e:new AggregateException(failure,e);}
                BeginInvoke(new Action(delegate{
                    Complete(label,current.Result.Stage,current.Result.Erase==null?"Опрос завершён.":current.Result.Erase.Summary,current.Result.Text(),failure);
                }));
            });worker.IsBackground=true;worker.Start();
        }
    }
}