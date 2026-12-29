using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Fenix52
{
    public sealed class LiveWindow : Form
    {
        private readonly Device device;
        private readonly ComboBox profile=new DarkComboBox();
        private readonly RoundedButton stop=new RoundedButton();
        private readonly Label title=new Label(),stats=new Label(),hint=new Label();
        private readonly DarkTextBox data=new DarkTextBox();
        private readonly RoundedPanel rawPanel=new RoundedPanel();
        private readonly EngineDashboard dashboard=new EngineDashboard();
        private readonly WorkflowReport report=new WorkflowReport();
        private readonly System.Windows.Forms.Timer refresh=new System.Windows.Forms.Timer();
        private readonly object sync=new object();
        private LiveSnapshot pending,latest;
        private byte[] lastPayload;
        private volatile LiveSession session;
        private LiveConnection connection;
        private int entryTicket;
        private readonly RoundedButton connect=new RoundedButton();
        private string reportPath,previousStage;
        private bool busy,profile407,streamConfirmed;
        public LiveWindow(Device selected)
        {
            Theme.ApplyWindow(this);device=selected;Text="Fenix 5.2 · поток параметров · "+WorkflowReport.Version;Size=new Size(1100,800);MinimumSize=new Size(1000,750);
            BackColor=Theme.Background;ForeColor=Theme.Text;Font=new Font("Segoe UI",10);StartPosition=FormStartPosition.CenterParent;
            var grid=new TableLayoutPanel { Dock=DockStyle.Fill,Padding=new Padding(22),RowCount=3,ColumnCount=1 };
            foreach(int h in new int[]{40,118})grid.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(grid);
            grid.Controls.Add(new Label { Text="ПОТОК ПАРАМЕТРОВ ДВИГАТЕЛЯ",Font=new Font("Segoe UI",19,FontStyle.Bold),Dock=DockStyle.Fill });
            var top=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(0,0,SlimScrollBar.Gutter,0),Margin=new Padding(0,0,0,10),ColumnCount=2,RowCount=1};
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,350));
            top.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.Controls.Add(top);
            var card=new RoundedPanel { Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(14) };
            var cardGrid=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,BackColor=Theme.Panel };
            cardGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,28));cardGrid.RowStyles.Add(new RowStyle(SizeType.Absolute,24));cardGrid.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            foreach(var l in new Label[]{title,stats,hint}) { l.Dock=DockStyle.Fill;l.BackColor=Theme.Panel;l.ForeColor=Theme.Text;cardGrid.Controls.Add(l); }
            title.Font=new Font("Segoe UI",13,FontStyle.Bold);hint.ForeColor=Theme.Muted;card.Controls.Add(cardGrid);top.Controls.Add(card,0,0);
            var setup=new TableLayoutPanel {Margin=new Padding(10,0,0,0),Dock=DockStyle.Fill,RowCount=3,ColumnCount=1};
            setup.RowStyles.Add(new RowStyle(SizeType.Absolute,Theme.ControlHeight));setup.RowStyles.Add(new RowStyle(SizeType.Percent,100));setup.RowStyles.Add(new RowStyle(SizeType.Absolute,Theme.ControlHeight));
            profile.DropDownStyle=ComboBoxStyle.DropDownList;profile.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;profile.Margin=Padding.Empty;
            profile.DrawMode=DrawMode.OwnerDrawFixed;profile.ItemHeight=Theme.ControlHeight-6;
            profile.Items.AddRange(new object[]{"Неизвестный ЭБУ","B5252S"});profile.SelectedIndex=1;profile407=true;setup.Controls.Add(profile,0,0);top.Controls.Add(setup,1,0);
            var buttons=new FlowLayoutPanel { Dock=DockStyle.Fill,WrapContents=false,FlowDirection=FlowDirection.RightToLeft,Margin=Padding.Empty,Padding=Padding.Empty };
            Button(connect,"Кабель: положение 3",232);Button(stop,"Стоп",92);connect.Margin=Padding.Empty;stop.Margin=new Padding(0,0,8,0);
            buttons.Controls.AddRange(new Control[]{connect,stop});setup.Controls.Add(buttons,0,2);
            data.Multiline=true;data.ReadOnly=true;data.ScrollBars=ScrollBars.Vertical;data.Dock=DockStyle.Fill;data.BackColor=Theme.Panel;data.ForeColor=Theme.Text;data.BorderStyle=BorderStyle.None;data.Font=new Font("Consolas",11);
            var content=new Panel {Dock=DockStyle.Fill,Margin=Padding.Empty};
            rawPanel.Dock=DockStyle.Fill;rawPanel.Controls.Add(new SlimScrollHost(data){Dock=DockStyle.Fill});dashboard.Dock=DockStyle.Fill;
            content.Controls.Add(rawPanel);content.Controls.Add(dashboard);grid.Controls.Add(content);
            rawPanel.Visible=profile.SelectedIndex==0;dashboard.Visible=profile.SelectedIndex==1;
            title.Text="LIVE-00 · Готов к подключению · 10400 бод";
            hint.Text="Установите переключатель кабеля в положение 3 и подтвердите кнопкой справа.";
            stats.Text="";
            data.Text="Обороты · напряжение · впрыск · угол · температуры · давление\r\n\r\nОжидание подключения.";
            connect.Click+=delegate {
                try {
                    if(connection!=null){if(connection.Confirm(entryTicket)){connect.Enabled=false;connect.Text="Подключение…";}return;}
                    StartConnection();
                }catch(Exception e){Failure(e);}
            };stop.Click+=delegate { StopWork(); };
            profile.SelectedIndexChanged+=delegate { profile407=profile.SelectedIndex==1;rawPanel.Visible=!profile407;dashboard.Visible=profile407;if(lastPayload!=null)SetData(LiveFields.Describe(lastPayload,profile407));Persist(); };
            
            new SafeClose(this,delegate{return busy;},StopWork,ReportText,
                delegate(string text){title.Text="LIVE-CLOSE";hint.Text=text;});
            refresh.Interval=200;refresh.Tick+=delegate { LiveSnapshot s;lock(sync) { s=pending;pending=null; }if(s!=null)ShowSnapshot(s); };refresh.Start();
            FormClosed+=delegate { refresh.Stop();refresh.Dispose(); };Buttons();
        }
        [DllImport("user32.dll",CharSet=CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
        // Updating a readout must not move the reader's viewport or selection.
        private void SetData(string text)
        {
            if(data.Text==text)return;
            if(!data.IsHandleCreated){data.Text=text;return;}
            int first=SendMessage(data.Handle,0xCE,IntPtr.Zero,IntPtr.Zero).ToInt32();
            int start=data.SelectionStart,length=data.SelectionLength;
            SendMessage(data.Handle,0xB,IntPtr.Zero,IntPtr.Zero);
            try {
                data.Text=text;data.Select(Math.Min(start,text.Length),Math.Min(length,Math.Max(0,text.Length-start)));
                int now=SendMessage(data.Handle,0xCE,IntPtr.Zero,IntPtr.Zero).ToInt32();
                SendMessage(data.Handle,0xB6,IntPtr.Zero,new IntPtr(first-now));
            } finally {SendMessage(data.Handle,0xB,new IntPtr(1),IntPtr.Zero);data.Invalidate();}
        }
        private static void Button(RoundedButton b,string label,int width) { b.Text=label;b.Width=width;b.Height=Theme.ControlHeight;b.Margin=new Padding(0,0,8,0); }
        private void Buttons() { stop.Visible=busy;stop.Enabled=busy;connect.Enabled=connection!=null?connection.Waiting!=null&&!connection.Cancel:!busy&&device!=null&&device.SupportsReader;profile.Enabled=!busy; }
        private void Record(string code,string detail)
        {
            report.Record(code,"ПРОТОКОЛ",title.Text,detail,hint.Text);Persist();
        }
        private string ReportText()
        {
            var b=new StringBuilder(report.ToText());
            b.AppendLine("\nLIVE / baud_requested="+LiveConnection.Baud+"; baud_source=fixed_vehicle_test_52388b5a; working_setting_tested_on_vehicle=true; framing=8N1; manual_profile="+profile.Text);
            b.AppendLine("current_stream_confirmed="+streamConfirmed+"; physical_baud_measured=false; checksum=none; engineering_units_verified=false");
            b.AppendLine("units_display_enabled="+profile407+"; "+LiveEngineering.Metadata());
            if(latest!=null) { b.AppendLine("stage="+latest.Stage+"; bytes="+latest.Bytes+"; frames="+latest.Frames+"; rejected="+latest.Rejected+"; noise="+latest.Noise+"; consecutive="+latest.Consecutive+"; requests="+latest.Requests+"; current="+latest.Current+"; age_ms="+latest.AgeMs.ToString(CultureInfo.InvariantCulture));if(latest.Payload!=null)b.AppendLine(LiveFields.Describe(latest.Payload,profile407,true)); }
            return b.ToString();
        }
        private void Persist()
        {
            try { string dir=EvidenceSession.Active.DirectoryOf("reports");reportPath=Path.Combine(dir,"live-"+report.Id+".txt");EvidenceSession.Active.WritePath(reportPath,ReportText()); }
            catch(Exception e) { hint.Text="Отчёт не сохранён: "+e.Message;report.Technical.AppendLine("report_save_error: "+e); }
        }
        private void Failure(Exception e) { title.Text="LIVE-ERROR · "+e.Message;hint.Text="Точный этап и исключение сохранены в отчёте.";report.Technical.AppendLine(e.ToString());Record("LIVE-ERROR",e.Message); }
        private void ShowSnapshot(LiveSnapshot s)
        {
            latest=s;
            string state=s.Stage=="LIVE-LINE-ERROR"?"Ошибка связи · байты сохранены":s.Stage=="LIVE-STREAM"?"Поток параметров":s.Stage=="LIVE-STALE"?"Данные устарели":s.Stage=="LIVE-FRAMING"?"Нарушено кадрирование":s.Stage=="FILE-LIVE"?"Результат из файла":s.Stage=="LIVE-SYNC"?"Байты есть · проверяю кадры":"Ожидаю байты";
            title.Text=s.Stage+" · "+state;
            stats.Text="Принято: "+s.Bytes+" байт   Кадров: "+s.Frames+"   Отклонено: "+s.Rejected+"   Запросов: "+s.Requests;
            hint.Text="Отчёт "+report.Id+" · "+(s.Current?"Принимаю параметры.":"Ожидаю устойчивый поток; этап и исходные байты сохраняются.");
            if(s.Current&&connection!=null&&connection.FoundRate>0)hint.Text="Запись продолжается. Теперь можно запустить двигатель; для завершения — «Стоп».";
            if(s.Payload!=null&&(s.Current||s.Stage=="FILE-LIVE")) {
                lastPayload=(byte[])s.Payload.Clone();
                dashboard.UpdateFrame(s.Payload,s.Frames);
                SetData(LiveFields.Describe(s.Payload,profile407));
            }
            if(previousStage!=s.Stage) { previousStage=s.Stage;Record(s.Stage,stats.Text); }
            Buttons();
        }
        private void StopWork()
        {
            if(connection!=null)connection.Cancel=true;
            if(session!=null)session.Cancel=true;
            connect.Enabled=false;
        }
        private void ShowEntryStage(LiveConnection current,string stage,string message,int token,string prompt)
        {
            title.Text=stage;stats.Text=message;
            if(stage=="ENTRY-OFF")hint.Text="Выключите зажигание и нажмите «Зажигание 0».";
            if(stage=="ENTRY-PAUSE")hint.Text="Оставьте зажигание выключенным. Программа ждёт 3 секунды.";
            if(stage=="ENTRY-ON")hint.Text="Включите зажигание II и нажмите «Зажигание II». Двигатель пока не запускайте.";
            if(stage=="ENTRY-LISTEN"||stage=="ENTRY-VERIFY")hint.Text="Дождитесь подтверждения потока; запись уже идёт.";
            SetData(data.Text+message+"\r\n");
            bool waiting=prompt!=null&&current.Waiting==prompt&&current.Ticket==token&&!current.Cancel;
            entryTicket=token;connect.Text=waiting?(prompt=="ENTRY-OFF"?"Зажигание 0":"Зажигание II"):"Подключение…";
            connect.Enabled=waiting;
            if(stage=="ENTRY-FOUND"){
                streamConfirmed=true;hint.Text="Запись продолжается. Теперь можно запустить двигатель; для завершения — «Стоп».";
                connect.Text="Поток запущен";
            }
            Record(stage,message+"; prompt_ticket="+token);
        }
        private void StartConnection()
        {
            if(busy||device==null||!device.SupportsReader)return;
            string directory=EvidenceSession.Active.DirectoryOf("live-"+DateTime.UtcNow.ToString("HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
            EvidenceSession.Active.Event("ENTRY-CABLE","cable_position=3; source=user_confirmation; measured=false");
            var current=new LiveConnection(new MonotonicClock(),delegate(uint rate){return new FtdiUart(device,rate);},directory);
            dashboard.BeginConnection();
            connection=current;latest=null;previousStage=null;streamConfirmed=false;profile407=profile.SelectedIndex==1;
            report.Begin("Fixed 10400 8N1 engine stream");report.Device=device.ToString();report.CsvPath=Path.Combine(directory,"summary.csv");
            busy=true;Buttons();connect.Text="Подключение…";
            title.Text="ENTRY-START · Подключение на 10400 бод";
            stats.Text="Один цикл зажигания → запрос 0F 55 → непрерывная запись";
            hint.Text="Машина стоит. Двигатель не запускайте до подтверждения потока. Отмена — «Стоп».";
            SetData("Запуск потока на проверенной скорости 10400 бод. Все результаты сохраняются.\r\n");
            Record("ENTRY-START","baud_requested=10400; source=fixed_vehicle_test_52388b5a; cable_position_confirmed=3; cable_position_source=user_confirmation; cable_position_measured=false; ignition_marks_manual=true");
            current.Changed=delegate(string stage,string message){
                EvidenceSession.Active.Event(stage,message);
                int token=current.Ticket;string prompt=current.Waiting;
                BeginInvoke(new Action(delegate {ShowEntryStage(current,stage,message,token,prompt);}));
            };
            var worker=new Thread(delegate(){
                Exception failure=null;bool stopped=false;
                try {
                    current.Run(delegate(IUart uart,uint rate){
                        var live=new LiveSession(new MonotonicClock());session=live;live.Cancel=current.Cancel;
                        live.Changed=delegate(LiveSnapshot snapshot){lock(sync)pending=snapshot;};
                        using(var log=EvidenceLog.Open(Path.Combine(directory,"live-10400.csv"),new UTF8Encoding(true)))live.Run(uart,log,rate,false);
                    });
                }catch(OperationCanceledException){stopped=true;}catch(Exception e){failure=e;}
                try{EvidenceSession.Active.Write(Path.GetFileName(directory)+"-result.txt","FIXED UART CONNECTION\r\nbaud_requested=10400\r\nstream_confirmed="+(current.FoundRate==LiveConnection.Baud)+"\r\nrequests_ok="+current.Requests+"\r\nstopped_by_user="+stopped+"\r\n"+(failure==null?"":failure.ToString()));}
                catch(Exception e){failure=failure==null?e:new AggregateException(failure,e);}
                BeginInvoke(new Action(delegate {
                    lock(sync)pending=null;
                    busy=false;connection=null;session=null;latest=null;streamConfirmed=current.FoundRate==LiveConnection.Baud;connect.Text="Кабель: положение 3";Buttons();
                    title.Text=stopped?"ENTRY-STOP · Запись остановлена":failure!=null?"ENTRY-ERROR · "+failure.Message:"ENTRY-NOT-FOUND · Поток не получен";
                    stats.Text="10400 бод · запросов: "+current.Requests+" · поток: "+(streamConfirmed?"подтверждён":"не получен");
                    hint.Text="";
                    SetData(data.Text+"\r\n"+stats.Text+"\r\n"+(failure!=null?failure.Message:stopped?"Остановка по команде пользователя.":"Проверьте подключение и передайте файл сеанса."));
                    Record("ENTRY-END",stats.Text+"; stopped_by_user="+stopped+"; "+(failure==null?"":failure.ToString()));
                    EvidenceUi.SaveAsync(this,delegate(string path){},delegate(Exception e){hint.Text="Архив не собран: "+e.Message;report.Technical.AppendLine("archive_save_error: "+e);});
                }));
            });worker.IsBackground=true;worker.Start();
        }
        public void Replay(string path)
        {
            report.Begin("UART file replay");if(EvidenceSession.Active!=null)EvidenceSession.Active.Import(path,Path.Combine(EvidenceSession.Active.DirectoryOf("imports"),Guid.NewGuid().ToString("N")+Path.GetExtension(path)));report.CsvPath=path;report.Technical.AppendLine("file_source="+path);
            LiveSnapshot s=LiveReplay.Read(path);s.Stage="FILE-LIVE";ShowSnapshot(s);hint.Text="Это запись из файла, не подключение к автомобилю.";Record("FILE-LIVE",stats.Text);
        }
        public void SelectParameterGroup(int index){dashboard.SelectGroup(index);}
        public void ShowRecordedFrame(byte[] payload,string source)
        {
            LiveProfile407.Validate(payload);report.Begin("Recorded frame preview");report.Technical.AppendLine("source="+source);
            dashboard.BeginConnection();ShowSnapshot(new LiveSnapshot{Payload=payload,Stage="FILE-LIVE",Frames=1,Bytes=92,Current=false});
            title.Text="Запись поездки · B5252S";stats.Text="Скорость: "+LiveByteProfile.Display("field_39",payload);hint.Text="Просмотр сохранённого кадра";
            Text="Fenix 5.2 · запись поездки · "+WorkflowReport.Version;Record("FILE-PREVIEW",source);
        }
    }
}
