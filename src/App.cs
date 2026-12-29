using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Fenix52
{
    public sealed class MainWindow : Form
    {
        private readonly ComboBox devices=new DarkComboBox(), mode=new DarkComboBox();
        private readonly RoundedButton launch=new RoundedButton(), tools=new RoundedButton();
        private readonly RoundedButton scan=new RoundedButton(), usbCheck=new RoundedButton(), catalog=new RoundedButton(), export=new RoundedButton();
        private readonly Label stage=new Label(), heading=new Label(), actual=new Label(), identity=new Label();
        private readonly WorkflowReport workflow=new WorkflowReport();
        public MainWindow()
        {
            Theme.ApplyWindow(this);Text="Fenix 5.2 · "+WorkflowReport.Version;
            BackColor=Theme.Background;ForeColor=Theme.Text;Font=new Font("Segoe UI",10);
            ClientSize=new Size(1040,420);MinimumSize=new Size(1000,460);AutoScaleMode=AutoScaleMode.Font;
            var layout=new TableLayoutPanel { Dock=DockStyle.Fill,Padding=new Padding(22),ColumnCount=1,RowCount=5,BackColor=Theme.Background };
            foreach(int h in new int[]{60,130,62,60})layout.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(layout);
            var header=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=2,BackColor=Theme.Background };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            header.Controls.Add(new Label { Text="FENIX 5.2  /  B5252S",Font=new Font("Segoe UI",20,FontStyle.Bold),ForeColor=Theme.Text,Dock=DockStyle.Fill });
            identity.Dock=DockStyle.Fill;identity.TextAlign=ContentAlignment.TopRight;identity.ForeColor=Theme.Muted;header.Controls.Add(identity);layout.Controls.Add(header);
            var statusPanel=new RoundedPanel { Dock=DockStyle.Fill,Margin=new Padding(0,0,0,12) };
            var states=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,BackColor=Theme.Panel,Margin=Padding.Empty };
            foreach(int h in new int[]{22,32,32})states.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
            foreach(var l in new Label[]{stage,heading,actual}) { l.Dock=DockStyle.Fill;l.Margin=Padding.Empty;l.ForeColor=Theme.Text;l.BackColor=Theme.Panel;states.Controls.Add(l); }
            stage.Font=new Font("Segoe UI",9,FontStyle.Bold);stage.ForeColor=Theme.Muted;heading.Font=new Font("Segoe UI",16,FontStyle.Bold);
            statusPanel.Controls.Add(states);layout.Controls.Add(statusPanel);
            var cable=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=2,Padding=new Padding(0,8,0,8),Margin=Padding.Empty };
            cable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));cable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,155));
            devices.DropDownStyle=ComboBoxStyle.DropDownList;devices.FlatStyle=FlatStyle.Standard;devices.DrawMode=DrawMode.OwnerDrawFixed;devices.ItemHeight=Theme.ControlHeight-6;devices.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            devices.BackColor=Theme.Surface;devices.ForeColor=Theme.Text;devices.Margin=new Padding(0,0,12,0);
            Init(scan,"Найти кабель",145);scan.Anchor=AnchorStyles.Left;scan.Primary=true;Init(usbCheck,"Проверить USB",175);cable.Controls.Add(devices);cable.Controls.Add(scan);layout.Controls.Add(cable);
            var controls=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=1,RowCount=1,Margin=Padding.Empty };
            controls.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var actions=new FlowLayoutPanel { Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty };
            mode.Width=420;mode.Anchor=AnchorStyles.Left;mode.Margin=new Padding(0,0,12,0);
            mode.Items.AddRange(new object[]{"Ошибки двигателя / ABS / SRS","Поток параметров двигателя","Проверка механизмов"});mode.SelectedIndex=0;
            Init(launch,"Открыть",165);launch.Primary=true;actions.Controls.AddRange(new Control[]{mode,launch});controls.Controls.Add(actions);
            launch.Click+=delegate {
                if(mode.SelectedIndex==0){using(var w=new D3Window(devices.SelectedItem as Device))w.ShowDialog(this);}
                else if(mode.SelectedIndex==2){using(var w=new ChecksWindow(devices.SelectedItem as Device))w.ShowDialog(this);}
                else {using(var w=new LiveWindow(devices.SelectedItem as Device))w.ShowDialog(this);}
            };
            mode.SelectedIndexChanged+=delegate {RefreshButtons();};
            layout.Controls.Add(controls);
            var footer=new FlowLayoutPanel { Dock=DockStyle.Fill,WrapContents=false,Margin=Padding.Empty,Padding=new Padding(0,9,0,0) };
            Init(export,"Файл сеанса",160);Init(catalog,"Коды ошибок",155);Init(tools,"Инструменты",180);footer.Controls.AddRange(new Control[]{export,tools});layout.Controls.Add(footer);
            var menu=new ContextMenuStrip {BackColor=Theme.Popup,ForeColor=Theme.Text,ShowImageMargin=false,Renderer=new ToolStripProfessionalRenderer(new NeutralMenuColors())};
            foreach(var command in new RoundedButton[]{usbCheck,catalog}) {var target=command;menu.Items.Add(target.Text,null,delegate{InvokeCommand(target);});}
            menu.Opening+=delegate{for(int i=0;i<2;i++)menu.Items[i].Enabled=new RoundedButton[]{usbCheck,catalog}[i].Enabled;};
            tools.Click+=delegate{menu.Show(tools,new Point(0,tools.Height));};FormClosed+=delegate{menu.Dispose();};
            devices.SelectedIndexChanged+=delegate { Device d=devices.SelectedItem as Device;workflow.Device=d==null?"не выбран":d.ToString();RefreshButtons(); };
            scan.Click+=delegate { ScanCable(); };usbCheck.Click+=delegate { ProbeUsb(); };
            catalog.Click+=delegate { ShowFaultCatalog(); };export.Click+=delegate { ExportReport(); };
            new SafeClose(this,delegate{return false;},delegate{},
                delegate{return workflow.ToText();},delegate(string text){heading.Text=text;});
            SetStatus("APP-00","ГОТОВО","Подключите кабель к USB","Кабель ещё не проверен.","Нажмите «Найти кабель», затем выберите режим. ");RefreshButtons();
        }
        private void ShowFaultCatalog(){using(var window=new FaultCatalogWindow())window.ShowDialog(this);}
        private void InvokeCommand(RoundedButton target)
        {
            if(!target.Enabled)return;
            if(target==usbCheck)ProbeUsb();else if(target==catalog)ShowFaultCatalog();
        }
        private void Init(RoundedButton b,string text,int width) { b.Text=text;b.Size=new Size(width,Theme.ControlHeight);b.Font=Font;b.Margin=new Padding(0,0,10,0); }
        private void RefreshButtons()
        {
            Device d=devices.SelectedItem as Device;
            launch.Enabled=d!=null&&d.SupportsReader;
            usbCheck.Enabled=d!=null&&!String.IsNullOrEmpty(d.Serial)&&(d.Flags&1)==0;
        }
        private void SetStatus(string code,string state,string title,string detail,string step)
        {
            if(InvokeRequired) { BeginInvoke(new Action(delegate { SetStatus(code,state,title,detail,step); }));return; }
            workflow.Record(code,state,title,detail,step);
            stage.Text=code+"  ·  "+state+"  ·  ДЕЙСТВИЕ "+workflow.Attempt.ToString("00");
            stage.ForeColor=state=="ОШИБКА"?Color.FromArgb(255,157,148):state=="ГОТОВО"?Color.FromArgb(166,221,177):Color.FromArgb(227,207,157);
            heading.Text=title;actual.Text=detail;
            identity.Text="Отчёт "+workflow.Id;
            Persist();
        }
        private void Persist()
        {
            try { var folder=EvidenceSession.Active.DirectoryOf("reports");var savedPath=Path.Combine(folder,workflow.Id+".txt");EvidenceSession.Active.WritePath(savedPath,workflow.ToText()); }
            catch(Exception e) { workflow.Technical.AppendLine("report_save_error: "+e);actual.Text="Отчёт не сохранён: "+e.Message; }
        }
        public void Say(string text)
        {
            if(InvokeRequired) { BeginInvoke(new Action<string>(Say),text);return; }
            workflow.Technical.AppendLine(DateTime.UtcNow.ToString("o")+" | "+text);
            Persist();
        }
        public string Transcript { get { return workflow.ToText(); } }
        public void ScanCable()
        {
            workflow.Begin("USB enumeration");
            SetStatus("USB-01","ПРОВЕРКА","Ищу кабель","Проверяю D2XX и список USB-устройств.","Дождитесь результата поиска.");
            var r=DeviceReport.Capture(new D2xxInfoApi(),null);workflow.Technical.AppendLine(r.Text);devices.Items.Clear();devices.Items.AddRange(r.Devices);if(devices.Items.Count>0)devices.SelectedIndex=0;
            if(!r.Success)SetStatus("USB-90","ОШИБКА","Не удалось проверить USB",r.LastOperation+": "+r.ErrorDetail,"Сохраните отчёт. Он содержит точный вызов и ошибку драйвера.");
            else if(r.Devices.Length==0)SetStatus("USB-02","НЕТ КАБЕЛЯ","Кабель не обнаружен","D2XX работает. Обнаружено устройств: 0.","Проверьте USB-подключение и драйвер, затем повторите поиск.");
            else {
                Device d=devices.SelectedItem as Device;
                SetStatus(d.SupportsReader?"USB-03":"USB-04",d.SupportsReader?"ГОТОВО":"НУЖНА ПРОВЕРКА",d.SupportsReader?"Кабель найден":"Кабель требует проверки",d.ToString(),d.SupportsReader?"Отключите OBD от автомобиля и выберите «Инструменты → Проверить USB».":"Сохраните отчёт: нужно проверить тип FTDI, серийный номер или занятость.");
            }
            RefreshButtons();
        }
        private void ProbeUsb()
        {
            var d=devices.SelectedItem as Device;if(d==null)return;
            if(MessageBox.Show(this,"Оставьте кабель подключённым только к USB. OBD-разъём отключён от автомобиля?","Проверка USB",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            workflow.Begin("USB open check");SetStatus("USB-10","ПРОВЕРКА","Проверяю открытие кабеля",d.ToString(),"Дождитесь проверки драйвера и закрытия устройства.");
            var r=DeviceReport.Capture(new D2xxInfoApi(),d.Serial);workflow.Technical.AppendLine(r.Text);
            SetStatus(r.Success?"USB-11":"USB-91",r.Success?"ГОТОВО":"ОШИБКА",r.Success?"USB-проверка пройдена":"USB-проверка остановлена",r.Success?"Устройство открыто и закрыто. Версия драйвера сохранена в отчёте.":r.LastOperation+": "+r.ErrorDetail,r.Success?"Выберите нужный режим диагностики.":"Сохраните отчёт для разбора точной причины.");
        }
        private void ExportReport() { Persist();EvidenceUi.Export(this); }
        public void Replay(string path)
        {
            workflow.Begin("CSV offline replay");EvidenceSession.Active.Import(path,Path.Combine(EvidenceSession.Active.DirectoryOf("imports"),Guid.NewGuid().ToString("N")+Path.GetExtension(path)));workflow.CsvPath=path;SetStatus("FILE-10","АНАЛИЗ ФАЙЛА","Разбираю запись",Path.GetFileName(path),"Дождитесь результата декодирования.");
            try {
                string phase=null;PulseDecoder decoder=null;int results=0,errors=0,rowNumber=0;double origin=0,last=-1;string lastResult="";
                foreach(string raw in File.ReadLines(path)) {
                    rowNumber++;
                    if(raw.StartsWith("#")){Say(raw);continue;}if(raw.StartsWith("time_ms,")||String.IsNullOrWhiteSpace(raw))continue;
                    string[] fields=raw.Split(',');if(fields.Length!=3||(fields[1]!="0"&&fields[1]!="1"))throw new FormatException("CSV, строка "+rowNumber+": ожидаются time_ms, 0/1 и фаза.");
                    double ms;if(!Double.TryParse(fields[0],NumberStyles.Float,CultureInfo.InvariantCulture,out ms)||Double.IsNaN(ms)||Double.IsInfinity(ms)||ms<0||ms<last)throw new FormatException("CSV, строка "+rowNumber+": неверное время «"+fields[0].Substring(0,Math.Min(40,fields[0].Length))+"».");last=ms;
                    if(fields[2]!=phase){if(decoder!=null&&!decoder.Code.HasValue&&decoder.Error==null){errors++;Say(phase+": неполная запись.");}phase=fields[2];origin=ms;decoder=phase.StartsWith("reply_")?new PulseDecoder():null;}
                    if(decoder==null||decoder.Code.HasValue||decoder.Error!=null)continue;decoder.Feed(ms-origin,fields[1]=="1");
                    if(decoder.Error!=null){errors++;Say(phase+": "+decoder.Error);}
                    if(decoder.Code.HasValue){results++;lastResult=FaultCatalog.Describe(decoder.Code.Value);Say(phase+": "+lastResult+(phase=="reply_prime"?" [служебный ответ]":""));}
                }
                if(decoder!=null&&!decoder.Code.HasValue&&decoder.Error==null){errors++;Say(phase+": запись оборвана до полного кода.");}
                SetStatus(errors>0||results==0?"FILE-21":"FILE-20",errors>0||results==0?"НЕПОЛНЫЕ ДАННЫЕ":"ГОТОВО","Запись разобрана","Ответов: "+results+"; неполных/ошибочных участков: "+errors+(lastResult.Length>0?". "+lastResult:""),"Это результат из файла. Сохраните отчёт для разбора.");
            }catch(Exception e){workflow.Technical.AppendLine(e.ToString());SetStatus("FILE-90","ОШИБКА","Не удалось разобрать запись",e.Message,"Сохраните отчёт вместе с исходным CSV.");throw;}
        }
    }
    internal static class Program
    {
        [STAThread] static void Main(string[] args)
        {
            // The executable targets CLR v4; application settings use the portable config name.
            AppDomain.CurrentDomain.SetData("APP_CONFIG_FILE",Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Fenix52.config"));
            if(args.Length==2 && args[0]=="--check-driver") {
                var report=DeviceReport.Capture(new D2xxInfoApi(),null);
                File.WriteAllText(args[1],report.Text,System.Text.Encoding.UTF8);
                Environment.ExitCode=report.Success?0:1; return;
            }
            if(args.Length==2 && args[0]=="--export-codes") { File.WriteAllText(args[1],FaultCatalog.AllText(),System.Text.Encoding.UTF8); return; }
            if(args.Length==3 && args[0]=="--decode-d3") {
                try { File.WriteAllText(args[2],D3Offline.Decode(File.ReadAllText(args[1])),System.Text.Encoding.UTF8); }
                catch(Exception e) { File.WriteAllText(args[2],e.Message,System.Text.Encoding.UTF8);Environment.ExitCode=1; } return;
            }
            if(args.Length==3 && (args[0]=="--decode-live"||args[0]=="--decode-live-407")) {
                try { var s=LiveReplay.Read(args[1]);File.WriteAllText(args[2],"FILE ONLY; frames="+s.Frames+"; rejected="+s.Rejected+"; checksum=none\r\n"+LiveFields.Describe(s.Payload,args[0]=="--decode-live-407",true),Encoding.UTF8); }
                catch(Exception e) { File.WriteAllText(args[2],e.ToString(),Encoding.UTF8);Environment.ExitCode=1; }return;
            }
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            try {
                EvidenceSession.Active=new EvidenceSession(Path.Combine(Application.StartupPath,"Logs"));
                EvidenceSession.Active.Flush();
                EvidenceSession.Active.Fingerprint(Application.ExecutablePath,"application");
                EvidenceSession.Active.Fingerprint(Path.Combine(Application.StartupPath,"ftd2xx.dll"),"D2XX");
            }catch(Exception e) { MessageBox.Show("Не удалось записать логи в "+Path.Combine(Application.StartupPath,"Logs")+".\r\nРаспакуйте программу в папку с правом записи.\r\n"+e.Message);Environment.ExitCode=1;return; }
            if((args.Length==2 || (args.Length==3 && (args[2]=="--errors" || args[2]=="--services"))) && args[0]=="--preview-frame") {
                using(var w=new LiveWindow(null)){w.ShowRecordedFrame(File.ReadAllBytes(args[1]),args[1]);if(args.Length==3)w.SelectParameterGroup(args[2]=="--errors"?5:4);Application.Run(w);}return;
            }
            if(args.Length==2 && args[0]=="--render-d3") {
                using(var w=new D3Window(null)){w.Show();Application.DoEvents();using(var b=new Bitmap(w.Width,w.Height)){w.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(args[1]);}}return;
            }
            if(args.Length==2 && args[0]=="--render-live") {
                using(var live=new LiveWindow(null)) { live.Show();Application.DoEvents();using(var b=new Bitmap(live.Width,live.Height)) {live.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(args[1]);} }return;
            }
            using(var window=new MainWindow()) {
                if(args.Length==3 && args[0]=="--check-replay") {
                    try { window.Replay(args[1]); } catch { Environment.ExitCode=1; } File.WriteAllText(args[2],window.Transcript,System.Text.Encoding.UTF8); return;
                }
                if(args.Length==2 && (args[0]=="--render" || args[0]=="--render-scan")) {
                    if(args[0]=="--render-scan")window.ScanCable();
                    window.Show(); Application.DoEvents();
                    using(var b=new Bitmap(window.Width,window.Height)) { window.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height)); b.Save(args[1]); }
                    return;
                }
                if(args.Length==3 && args[0]=="--render-replay") {
                    try { window.Replay(args[1]); } catch { } window.Show();Application.DoEvents();
                    using(var b=new Bitmap(window.Width,window.Height)){window.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(args[2]);}return;
                }
                if(args.Length==2 && args[0]=="--replay") window.Replay(args[1]);
                Application.Run(window);
            }
        }
    }
}
