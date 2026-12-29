using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace Fenix52
{
    public sealed class EngineDashboard : UserControl
    {
        private readonly DashboardCanvas canvas=new DashboardCanvas();
        private readonly Panel viewport=new Panel();
        private readonly SlimScrollBar scrollbar=new SlimScrollBar();
        private int scrollOffset;
        public EngineDashboard()
        {
            AutoScroll=false;BackColor=Theme.Background;viewport.BackColor=Theme.Background;
            viewport.Controls.Add(canvas);Controls.Add(viewport);Controls.Add(scrollbar);
            scrollbar.Scrolled+=SetScrollOffset;
            canvas.MouseWheel+=Wheel;viewport.MouseWheel+=Wheel;
            Resize+=delegate{LayoutCanvas();};canvas.GroupChanged+=delegate{LayoutCanvas();};LayoutCanvas();
        }
        public event Action ViewportChanged;
        public int ContentWidth {get{return canvas.Width;}}
        public new Point AutoScrollPosition {get{return new Point(0,-scrollOffset);}set{SetScrollOffset(value.Y);}}
        private bool arranging;
        private void LayoutCanvas()
        {
            if(arranging)return;arranging=true;
            try {
                int width=Math.Max(1,ClientSize.Width-SlimScrollBar.Gutter);
                viewport.SetBounds(0,0,width,ClientSize.Height);
                scrollbar.SetBounds(width,canvas.FixedHeight,SlimScrollBar.Gutter,Math.Max(1,ClientSize.Height-canvas.FixedHeight));
                canvas.Size=new Size(width,ClientSize.Height);SetScrollOffset(scrollOffset);
                if(ViewportChanged!=null)ViewportChanged();
                Invalidate(true);
            } finally {arranging=false;}
        }
        private void SetScrollOffset(int value)
        {
            int visible=Math.Max(1,viewport.Height-canvas.FixedHeight);
            int total=canvas.ErrorsSelected?visible:Math.Max(0,canvas.RequiredHeight-canvas.FixedHeight);
            scrollOffset=Math.Max(0,Math.Min(Math.Max(0,total-visible),value));
            canvas.Location=Point.Empty;canvas.LowerScrollOffset=scrollOffset;scrollbar.SetRange(total,visible,scrollOffset);
        }
        private void Wheel(object sender,MouseEventArgs e){if(e.Y>=canvas.FixedHeight&&!canvas.ErrorsSelected)SetScrollOffset(scrollOffset-e.Delta/120*48);var handled=e as HandledMouseEventArgs;if(handled!=null)handled.Handled=true;}
        protected override void OnMouseWheel(MouseEventArgs e){Wheel(this,e);}
        protected override Point ScrollToControl(Control activeControl){return DisplayRectangle.Location;}
        public void UpdateFrame(byte[] payload,long frame){canvas.UpdateFrame(payload,frame);}
        public void BeginConnection(){canvas.BeginConnection();}
        public string ReadoutText {get{return canvas.ReadoutText;}}
        public int HistoryCount {get{return canvas.HistoryCount;}}
        public void SelectGroup(int index){canvas.SelectGroup(index);}
    }

    internal sealed class DashboardCanvas : Control
    {
        private sealed class Row
        {
            public string Label,Id;
            public Row(string label,string id){Label=label;Id=id;}
        }
        private sealed class Group
        {
            public string Left,Right;public Row[] A,B;
            public Group(string left,Row[] a,string right,Row[] b){Left=left;A=a;Right=right;B=b;}
        }
        private sealed class Sample {public double Time;public double[] Values;public bool[] Substituted;}
        private readonly Stopwatch clock=Stopwatch.StartNew();
        private readonly List<Sample> history=new List<Sample>();
        private readonly RoundedButton[] tabs=new RoundedButton[6];
        private readonly Font small=new Font("Segoe UI",11,FontStyle.Regular,GraphicsUnit.Pixel),normal=new Font("Segoe UI",13,FontStyle.Regular,GraphicsUnit.Pixel),bold=new Font("Segoe UI",13,FontStyle.Bold,GraphicsUnit.Pixel),number=new Font("Segoe UI",34,FontStyle.Regular,GraphicsUnit.Pixel);
        private readonly DarkDataGridView errors=new DarkDataGridView();
        private SlimScrollHost errorHost;
        private readonly Dictionary<int,int> errorRows=new Dictionary<int,int>();
        private readonly Label errorHeading=new Label();
        private readonly Color amber=Color.FromArgb(233,183,87);
        private readonly string[] gaugeIds={"rpm","field_39","coolant_c","intake_c"},gaugeNames={"Обороты","Скорость","Охлаждающая жидкость","Воздух на впуске"},units={"об/мин","км/ч","°C","°C"};
        private readonly double[] minimum={0,0,-40,-40},maximum={8000,260,140,120};
        private readonly Color[] colors={Color.FromArgb(140,189,131),Color.FromArgb(167,189,156),Color.FromArgb(210,186,115),Color.FromArgb(180,180,162)};
        private byte[] payload;private long lastFrame=-1;private int selected;private float scale=1;
        public event Action GroupChanged;
        private static Row R(string name,string id){return new Row(name,id);}
        private readonly Group[] groups={
            new Group("Воздух и топливо",new[]{R("Давление впуска","map_A_kpa"),R("Сигнал дросселя","tps_signal_v"),R("Команда впрыска","inject_ms"),R("Угол зажигания","ignition_deg")},"Регулирование",new[]{R("Клапан ХХ · команда","iac_pwm_percent"),R("Лямбда-регулирование","field_87"),R("Подача топлива","field_84"),R("Вентилятор","fan_state")}),
            new Group("Смесь и лямбда",new[]{R("Сигнал лямбды","lambda_signal_v"),R("Регулирование","field_87"),R("Топливная стратегия","field_83"),R("Команда впрыска","inject_ms"),R("Контроль подогрева","heater_feedback"),R("Стартовое обогащение · код","field_89")},"Адаптация и подогрев",new[]{R("Регулятор смеси","lambda_regulator"),R("Аддитивная адаптация","additive_adaptation"),R("Мультипликативная","multiplicative_adaptation"),R("Команда подогрева","heater_command"),R("Обучение смеси","field_81")}),
            new Group("Холостой ход",new[]{R("Обороты","rpm"),R("Задание ХХ","idle_target_rpm"),R("Отклонение от задания","idle_difference"),R("Клапан ХХ · команда","iac_pwm_percent"),R("Адаптация ХХ","idle_adaptation")},"Условия работы",new[]{R("Дроссель / нагрузка","throttle_load_flags"),R("Сигнал дросселя","tps_signal_v"),R("Команда впрыска","inject_ms"),R("Давление впуска","map_A_kpa"),R("Выученный ноль TPS","field_74")}),
            new Group("Зажигание",new[]{R("УОЗ · расчёт ЭБУ","ignition_deg"),R("Режим двигателя","field_88"),R("Обороты","rpm"),R("Давление впуска","map_A_kpa")},"Детонация и коррекция",new[]{R("Канал 0 · уровень","knock_0"),R("Канал 4 · уровень","knock_4"),R("Внешний запрос УОЗ A","pulse_inputs_b#2"),R("Внешний запрос УОЗ B","pulse_inputs_b#4")}),
            new Group("Температуры и питание",new[]{R("Температура ЭБУ","ecu_temp_c"),R("Напряжение питания","battery_v"),R("Атмосферная опора","baro_A_kpa"),R("Вентилятор · команды","fan_commands"),R("Сводный запрос","fan_summary"),R("Давление кондиционера","field_34"),R("Команда EGR","egr_command"),R("Карта / режим","field_82")},"Состояния",new[]{R("Режим двигателя","field_88"),R("Внешние входы","external_inputs"),R("Лямбда-регулирование","field_87"),R("Топливная стратегия","field_83"),R("Импульс скорости A","pulse_inputs_a#2"),R("Датчик распредвала A","pulse_inputs_a#8"),R("Импульс скорости B","pulse_inputs_b#8"),R("Датчик распредвала B","pulse_inputs_b#1"),R("Вход диагностики","service_inputs_b#128")}),
            new Group("Ошибки из потока",new Row[0],"",new Row[0])
        };
        public DashboardCanvas()
        {
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            BackColor=Theme.Background;
            using(var g=CreateGraphics())scale=g.DpiX/96f;
            string[] names={"Обзор","Смесь","Холостой ход","Зажигание","Служебные","Ошибки"};int[] widths={85,85,140,115,120,95};int x=0;
            for(int i=0;i<tabs.Length;i++){int n=i;tabs[i]=new RoundedButton{Text=names[i],Bounds=new Rectangle((int)(x*scale),(int)(281*scale),(int)(widths[i]*scale),(int)(38*scale)),Font=new Font("Segoe UI",10)};tabs[i].Click+=delegate{SelectGroup(n);};Controls.Add(tabs[i]);x+=widths[i]+8;}
            InitializeErrors();Resize+=delegate{LayoutErrors();};SelectGroup(0);
        }
        public int FixedHeight {get{return (int)(332*scale);}}
        public bool ErrorsSelected {get{return selected==5;}}
        private int lowerScrollOffset;
        public int LowerScrollOffset {get{return lowerScrollOffset;}set{if(lowerScrollOffset==value)return;lowerScrollOffset=value;Invalidate(new Rectangle(0,FixedHeight,Width,Math.Max(1,Height-FixedHeight)));}}
        public int RequiredHeight {get{if(selected==5)return (int)(550*scale);return (int)((370+Math.Max(RowsHeight(groups[selected].A),RowsHeight(groups[selected].B)))*scale);}}
        private static int RowHeight(Row row){return row.Id=="external_inputs"?60:38;}
        private static int RowsHeight(Row[] rows){int h=0;foreach(Row row in rows)h+=RowHeight(row);return h;}
        public int HistoryCount {get{return history.Count;}}
        public void SelectGroup(int index){if(index<0||index>=groups.Length)throw new ArgumentOutOfRangeException("index");selected=index;errorHost.Visible=errorHeading.Visible=index==5;for(int i=0;i<tabs.Length;i++)tabs[i].Primary=i==index;Invalidate();if(GroupChanged!=null)GroupChanged();}
        // Keep the last display until a new complete frame arrives. A new connection
        // gets its own history/sequence without blanking the previous readings.
        public void BeginConnection(){lastFrame=-1;history.Clear();Invalidate();}
        public void UpdateFrame(byte[] p,long frame)
        {
            LiveProfile407.Validate(p);if(frame==lastFrame)return;
            payload=(byte[])p.Clone();lastFrame=frame;UpdateErrors();
            var sample=new Sample{Time=clock.Elapsed.TotalSeconds,Values=new double[4],Substituted=new bool[4]};
            for(int i=0;i<4;i++){sample.Values[i]=LiveByteProfile.ReadValue(gaugeIds[i],payload);sample.Substituted[i]=LiveByteProfile.IsSubstituted(gaugeIds[i],payload);}
            history.Add(sample);while(history.Count>0&&(sample.Time-history[0].Time>60||history.Count>400))history.RemoveAt(0);Invalidate();
        }
        private void InitializeErrors()
        {
            errorHeading.Text="Ошибки из потока · ожидание данных";errorHeading.ForeColor=Theme.Text;errorHeading.BackColor=Theme.Background;errorHeading.Font=new Font("Segoe UI",10);
            errors.ReadOnly=true;errors.AllowUserToAddRows=false;errors.AllowUserToDeleteRows=false;errors.AllowUserToResizeRows=false;
            errors.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.Single;errors.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
            errors.RowHeadersVisible=false;errors.MultiSelect=false;errors.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
            errors.BackgroundColor=Theme.Surface;errors.BorderStyle=BorderStyle.None;errors.GridColor=Theme.Border;
            errors.EnableHeadersVisualStyles=false;errors.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;errors.ColumnHeadersHeight=38;
            errors.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle {BackColor=Theme.Surface,ForeColor=Theme.Text,SelectionBackColor=Theme.Surface,SelectionForeColor=Theme.Text,WrapMode=DataGridViewTriState.True};
            errors.DefaultCellStyle=new DataGridViewCellStyle {BackColor=Theme.Surface,ForeColor=Theme.Text,SelectionBackColor=Color.FromArgb(55,55,55),SelectionForeColor=Theme.Text,WrapMode=DataGridViewTriState.True,Padding=new Padding(8,4,8,4)};
            errors.Font=new Font("Segoe UI",10);errors.RowTemplate.Height=62;errors.AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None;
            errors.Columns.Add(new DataGridViewTextBoxColumn {Name="code",HeaderText="Код",Width=66});
            errors.Columns.Add(new DataGridViewTextBoxColumn {Name="meaning",HeaderText="Значение ошибки",AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,MinimumWidth=300});
            errors.Columns.Add(new DataGridViewTextBoxColumn {Name="stored",HeaderText="Сохранена",Width=115});
            errors.Columns.Add(new DataGridViewTextBoxColumn {Name="condition",HeaderText="Флаг условия",Width=150});
            foreach(DataGridViewColumn column in errors.Columns)column.SortMode=DataGridViewColumnSortMode.NotSortable;
            errorHost=new SlimScrollHost(errors);Controls.Add(errorHeading);Controls.Add(errorHost);LayoutErrors();
        }
        private void LayoutErrors()
        {
            errorHeading.SetBounds(0,(int)(332*scale),Width,(int)(28*scale));
            if(errorHost!=null)errorHost.SetBounds(0,(int)(364*scale),Width,Math.Max(1,Height-(int)(364*scale)));
        }
        private void UpdateErrors()
        {
            var stored=new HashSet<int>(LiveProfile407.Codes(payload,false));
            var conditions=new HashSet<int>(LiveProfile407.Codes(payload,true));
            var present=new SortedSet<int>(stored);present.UnionWith(conditions);
            int first=errors.FirstDisplayedScrollingRowIndex;
            // Keep rows already seen in this window, so clearing a flag never moves the reader.
            foreach(int code in present)if(!errorRows.ContainsKey(code)) {
                FaultInfo info=FaultCatalog.Find(code);
                errorRows.Add(code,errors.Rows.Add(code.ToString(),info==null?"Расшифровка отсутствует":info.Description,"", ""));
            }
            foreach(var item in errorRows) {
                DataGridViewRow row=errors.Rows[item.Value];
                string saved=stored.Contains(item.Key)?"Да":"Нет",condition=conditions.Contains(item.Key)?"Выставлен":"Не выставлен";
                if(!Object.Equals(row.Cells[2].Value,saved))row.Cells[2].Value=saved;
                if(!Object.Equals(row.Cells[3].Value,condition))row.Cells[3].Value=condition;
            }
            if(first>=0&&first<errors.Rows.Count&&errors.FirstDisplayedScrollingRowIndex!=first)errors.FirstDisplayedScrollingRowIndex=first;
            errorHeading.Text=present.Count==0?"Ошибки из потока · известные флаги не выставлены":"Ошибки из потока";
        }
        private string Display(string id)
        {
            if(payload==null)return "—";
            int separator=id.IndexOf('#');
            if(separator>=0)return LiveByteProfile.DisplayBit(id.Substring(0,separator),Int32.Parse(id.Substring(separator+1),CultureInfo.InvariantCulture),payload);
            if(id=="idle_difference")return (LiveByteProfile.ReadValue("rpm",payload)-LiveByteProfile.ReadValue("idle_target_rpm",payload)).ToString("+0;-0;0",CultureInfo.GetCultureInfo("ru-RU"))+" об/мин";
            string value=LiveByteProfile.Display(id,payload);
            return value+(LiveByteProfile.IsSubstituted(id,payload)?" · подстановка":"");
        }
        public string ReadoutText {get{var b=new StringBuilder();foreach(string id in gaugeIds)b.AppendLine(id+": "+Display(id));foreach(Group group in groups)foreach(Row[] rows in new[]{group.A,group.B})foreach(Row row in rows)b.AppendLine(row.Label+": "+Display(row.Id));if(payload!=null)foreach(bool conditions in new[]{false,true})foreach(int code in LiveProfile407.Codes(payload,conditions))b.AppendLine((conditions?"Условие: ":"Сохранена: ")+FaultCatalog.Describe(code));return b.ToString();}}
        private void Text(Graphics g,string value,Font font,Color color,RectangleF bounds,StringAlignment align)
        {using(var brush=new SolidBrush(color))using(var format=new StringFormat{Alignment=align,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisWord})g.DrawString(value,font,brush,bounds,format);}
        private void Card(Graphics g,Rectangle bounds)
        {using(var path=Theme.Shape(bounds,9))using(var brush=new SolidBrush(Theme.Surface))using(var pen=new Pen(Theme.Border)){g.FillPath(brush,path);g.DrawPath(pen,path);}}
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);var g=e.Graphics;g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;
            float w=Width/scale,gap=10,gw=(w-3*gap)/4;
            for(int i=0;i<4;i++) {
                int left=(int)Math.Round(i*(gw+gap));
                int right=i==3?(int)w-1:(int)Math.Round((i+1)*(gw+gap))-11;
                Gauge(g,i,new Rectangle(left,0,right-left,225));
            }
            string mode=payload==null?"—":LiveByteProfile.Display("field_88",payload);
            string lambda=payload==null?"—":LiveByteProfile.Display("field_87",payload);
            Text(g,"Режим: "+mode+"     Питание: "+Display("battery_v"),normal,Theme.Text,new RectangleF(2,232,w-4,22),StringAlignment.Near);
            Text(g,"Лямбда: "+lambda,normal,payload!=null&&payload[87]==8?amber:Theme.Text,new RectangleF(2,254,w-4,22),StringAlignment.Near);
            if(selected==5)return;
            var lowerState=g.Save();
            g.SetClip(new RectangleF(0,332,w,Math.Max(0,Height/scale-332)),CombineMode.Intersect);
            g.TranslateTransform(0,-lowerScrollOffset/scale);
            Group group=groups[selected];float half=(w-12)/2;
            Card(g,new Rectangle(0,332,(int)w-1,(int)(RequiredHeight/scale)-334));
            DrawGroup(g,group.Left,group.A,new Rectangle(0,332,(int)half,(int)(RequiredHeight/scale)-334));
            DrawGroup(g,group.Right,group.B,new Rectangle((int)half+12,332,(int)half-1,(int)(RequiredHeight/scale)-334));
            g.Restore(lowerState);
        }
        private void Gauge(Graphics g,int index,Rectangle r)
        {
            Card(g,r);Text(g,gaugeNames[index],bold,Theme.Text,new RectangleF(r.X+12,8,r.Width-24,24),StringAlignment.Near);
            float d=Math.Min(r.Width-28,158),cx=r.X+r.Width/2f,cy=36+d/2;
            var arc=new RectangleF(cx-d/2,cy-d/2,d,d);
            double value=payload==null?0:LiveByteProfile.ReadValue(gaugeIds[index],payload);
            int active=payload==null?0:(int)Math.Round(Math.Max(0,Math.Min(1,(value-minimum[index])/(maximum[index]-minimum[index])))*42);
            for(int i=0;i<42;i++)using(var pen=new Pen(i<active?colors[index]:Color.FromArgb(54,54,54),7))g.DrawArc(pen,arc,140+i*260f/42,260f/42*.72f);
            string numberText=payload==null?"—":value.ToString(index<2?"F0":"F1",CultureInfo.GetCultureInfo("ru-RU"));
            Text(g,numberText,number,Theme.Text,new RectangleF(r.X,cy-24,r.Width,44),StringAlignment.Center);
            Text(g,units[index],small,Theme.Muted,new RectangleF(r.X,cy+18,r.Width,18),StringAlignment.Center);
            float endY=cy+(float)Math.Sin(140*Math.PI/180)*d/2+8;
            float dx=(float)Math.Abs(Math.Cos(140*Math.PI/180))*d/2;
            Text(g,minimum[index].ToString(),small,Theme.Muted,new RectangleF(cx-dx-22,endY,44,16),StringAlignment.Center);
            Text(g,maximum[index].ToString(),small,Theme.Muted,new RectangleF(cx+dx-22,endY,44,16),StringAlignment.Center);
            bool substituted=payload!=null&&LiveByteProfile.IsSubstituted(gaugeIds[index],payload);
            Trace(g,index,new RectangleF(r.X+12,190,r.Width-24,16));
            string sub=substituted?"Подстановка ЭБУ":index==0?"Задание ХХ · "+Display("idle_target_rpm"):"";
            Text(g,sub,small,substituted?amber:Theme.Muted,new RectangleF(r.X+4,207,r.Width-8,16),StringAlignment.Center);
        }
        private void Trace(Graphics g,int index,RectangleF r)
        {
            if(history.Count<2)return;double end=history[history.Count-1].Time,lo=Double.MaxValue,hi=Double.MinValue;
            foreach(Sample sample in history){lo=Math.Min(lo,sample.Values[index]);hi=Math.Max(hi,sample.Values[index]);}
            double range=Math.Max(hi-lo,index==0?64:index==1?2:1);
            using(var pen=new Pen(colors[index],1.3f))for(int i=1;i<history.Count;i++){
                Sample a=history[i-1],b=history[i];if(b.Time-a.Time>3||a.Substituted[index]!=b.Substituted[index])continue;
                g.DrawLine(pen,r.X+(float)((a.Time-end+60)/60*r.Width),r.Bottom-2-(float)((a.Values[index]-lo)/range*(r.Height-4)),r.X+(float)((b.Time-end+60)/60*r.Width),r.Bottom-2-(float)((b.Values[index]-lo)/range*(r.Height-4)));
            }
        }
        private void DrawGroup(Graphics g,string heading,Row[] rows,Rectangle r)
        {
            Text(g,heading,bold,Theme.Muted,new RectangleF(r.X+14,r.Y+8,r.Width-28,26),StringAlignment.Near);
            float y=r.Y+34;
            for(int i=0;i<rows.Length;i++){
                int height=RowHeight(rows[i]);string value=Display(rows[i].Id);bool warning=payload!=null&&(LiveByteProfile.IsSubstituted(rows[i].Id,payload)||(rows[i].Id=="field_87"&&payload[87]==8));
                Text(g,rows[i].Label,normal,Theme.Muted,new RectangleF(r.X+14,y,r.Width*.41f-16,height-4),StringAlignment.Near);
                Text(g,value,normal,warning?amber:Theme.Text,new RectangleF(r.X+r.Width*.41f,y,r.Width*.59f-14,height-4),StringAlignment.Far);
                if(i<rows.Length-1)using(var pen=new Pen(Theme.Border))g.DrawLine(pen,r.X+14,y+height-2,r.Right-14,y+height-2);
                y+=height;
            }
        }
        protected override void Dispose(bool disposing){if(disposing){small.Dispose();normal.Dispose();bold.Dispose();number.Dispose();errors.Font.Dispose();errorHeading.Font.Dispose();foreach(var tab in tabs)if(tab!=null)tab.Font.Dispose();}base.Dispose(disposing);}
    }
}
