using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Fenix52
{
    internal static class Theme
    {
        public const int ControlHeight=38;
        // UCM CredentialManager.ini [theme], 08.12.2026. Separate surfaces matter:
        // the native popup must not reuse the panel or closed-field brush.
        public static readonly Color Background=Color.FromArgb(11,11,11), Panel=Color.FromArgb(17,17,17),
            Surface=Color.FromArgb(27,27,27), Popup=Color.FromArgb(24,24,24),
            Text=Color.FromArgb(237,237,237), Muted=Color.FromArgb(138,138,138), Border=Color.FromArgb(45,45,45),
            Selection=Color.FromArgb(48,48,48), Hover=Color.FromArgb(41,41,41), Pressed=Color.FromArgb(53,53,53),
            FocusBorder=Color.FromArgb(119,119,119), HoverBorder=Color.FromArgb(59,59,59),
            DisabledBackground=Color.FromArgb(18,18,18), DisabledBorder=Color.FromArgb(32,32,32),
            DisabledText=Color.FromArgb(85,85,85), Separator=Color.FromArgb(80,80,80);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
        public static void ApplyWindow(Form window){
            window.HandleCreated+=delegate{
                int dark=1;
                if(DwmSetWindowAttribute(window.Handle,20,ref dark,4)!=0)DwmSetWindowAttribute(window.Handle,19,ref dark,4);
            };
        }
        public static GraphicsPath Shape(Rectangle r,int radius)
        {
            var p=new GraphicsPath();int d=radius*2;
            p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
        }
    }
    internal sealed class NeutralMenuColors : ProfessionalColorTable
    {
        public NeutralMenuColors(){UseSystemColors=false;}
        public override Color MenuItemSelected{get{return Theme.Selection;}}
        public override Color MenuItemBorder{get{return Theme.Border;}}
        public override Color MenuBorder{get{return Theme.Border;}}
        public override Color ToolStripDropDownBackground{get{return Theme.Popup;}}
        public override Color MenuItemSelectedGradientBegin{get{return Theme.Selection;}}
        public override Color MenuItemSelectedGradientEnd{get{return Theme.Selection;}}
        public override Color ImageMarginGradientBegin{get{return Theme.Popup;}}
        public override Color ImageMarginGradientMiddle{get{return Theme.Popup;}}
        public override Color ImageMarginGradientEnd{get{return Theme.Popup;}}
        public override Color SeparatorDark{get{return Theme.Separator;}}
        public override Color SeparatorLight{get{return Theme.Popup;}}
    }
    internal sealed class RoundedPanel : Panel
    {
        public RoundedPanel() { DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);BackColor=Theme.Background;Padding=new Padding(16); }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Background);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=Theme.Shape(new Rectangle(0,0,Width-1,Height-1),8))
            using(var brush=new SolidBrush(Theme.Panel))using(var pen=new Pen(Theme.Border)) { e.Graphics.FillPath(brush,p);e.Graphics.DrawPath(pen,p); }
        }
    }
    internal sealed class RoundedButton : Button
    {
        private bool hover,pressed;
        public bool Primary, StateOn;
        public RoundedButton() { Height=Theme.ControlHeight;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=Theme.Background;ForeColor=Theme.Text;Cursor=Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;pressed=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){pressed=true;Invalidate();base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnEnabledChanged(EventArgs e){Invalidate();base.OnEnabledChanged(e);}
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent==null?Theme.Background:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Color fill=!Enabled?Theme.DisabledBackground:hover?Theme.Hover:Theme.Surface;
            if(Enabled&&StateOn)fill=Color.FromArgb(49,100,66);
            if(pressed&&Enabled)fill=Theme.Pressed;
            using(var p=Theme.Shape(new Rectangle(0,0,Width-1,Height-1),6))using(var brush=new SolidBrush(fill))using(var pen=new Pen(!Enabled?Theme.DisabledBorder:Focused?Theme.FocusBorder:hover?Theme.HoverBorder:Theme.Border)) { e.Graphics.FillPath(brush,p);e.Graphics.DrawPath(pen,p); }
            Color ink=Enabled?Theme.Text:Theme.DisabledText;
            TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        }
    }
    // Like UCM's field wrapper: keep the native editor borderless inside a
    // buffered, rounded surface. Do not clip text/caret with a window region.
    internal sealed class RoundedField : Panel
    {
        private readonly Control editor;
        public RoundedField(Control value)
        {
            editor=value;Height=Theme.ControlHeight;DoubleBuffered=true;BackColor=Theme.Background;TabStop=false;
            var text=editor as TextBoxBase;if(text!=null)text.BorderStyle=BorderStyle.None;
            var numeric=editor as UpDownBase;if(numeric!=null)numeric.BorderStyle=BorderStyle.None;
            editor.BackColor=Theme.Surface;editor.ForeColor=Theme.Text;editor.Dock=DockStyle.None;editor.Margin=Padding.Empty;
            Controls.Add(editor);Watch(editor);
        }
        private void Watch(Control control)
        {
            control.GotFocus+=delegate{Invalidate();};control.LostFocus+=delegate{Invalidate();};
            foreach(Control child in control.Controls)Watch(child);
        }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);if(editor==null)return;
            var text=editor as TextBoxBase;bool multi=text!=null&&text.Multiline;
            int height=multi?Math.Max(1,Height-16):editor.PreferredSize.Height;
            editor.SetBounds(9,multi?8:Math.Max(4,(Height-height)/2),Math.Max(1,Width-18),Math.Min(height,Math.Max(1,Height-8)));
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent==null?Theme.Background:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Theme.Shape(new Rectangle(0,0,Width-1,Height-1),6))
            using(var fill=new SolidBrush(Theme.Surface))using(var line=new Pen(ContainsFocus?Theme.FocusBorder:Theme.Border)){
                e.Graphics.FillPath(fill,path);e.Graphics.DrawPath(line,path);
            }
        }
    }
    internal sealed class DarkCheckBox : CheckBox
    {
        public DarkCheckBox() { SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent==null?Theme.Background:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            int y=Math.Max(0,(Height-18)/2);
            using(var p=Theme.Shape(new Rectangle(1,y,17,17),3))using(var b=new SolidBrush(Theme.Surface))using(var pen=new Pen(Theme.Muted)) {e.Graphics.FillPath(b,p);e.Graphics.DrawPath(pen,p);}
            if(Checked)using(var pen=new Pen(Theme.Text,2)){e.Graphics.DrawLines(pen,new Point[]{new Point(4,y+8),new Point(8,y+12),new Point(15,y+4)});}
            TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(26,0,Width-26,Height),Enabled?Theme.Text:Theme.DisabledText,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        }
        protected override void OnCheckedChanged(EventArgs e){Invalidate();base.OnCheckedChanged(e);}
        protected override void OnEnabledChanged(EventArgs e){Invalidate();base.OnEnabledChanged(e);}
    }
    internal sealed class DarkComboBox : ComboBox
    {
        private bool hovered;
        private readonly ComboPopup popup=new ComboPopup();
        // Keep native selection/keyboard/popup behaviour, but paint the closed field once.
        // Native themed painting followed by Graphics.FromHwnd used to expose a light frame.
        [StructLayout(LayoutKind.Sequential)]
        private struct PaintData {
            public IntPtr Dc;public int Erase;public int Left,Top,Right,Bottom;public int Restore,IncUpdate;
            public int R0,R1,R2,R3,R4,R5,R6,R7;
        }
        [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr window,out PaintData data);
        [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr window,ref PaintData data);
        [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr window,string app,string classes);
        public DarkComboBox() { DropDownStyle=ComboBoxStyle.DropDownList;DrawMode=DrawMode.OwnerDrawFixed;BackColor=Theme.Surface;ForeColor=Theme.Text;FlatStyle=FlatStyle.Standard;ItemHeight=Theme.ControlHeight-6;MaxDropDownItems=12;IntegralHeight=false; }
        protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);SetWindowTheme(Handle,"","");popup.PrepareFor(Handle);}
        protected override void OnHandleDestroyed(EventArgs e){popup.ReleaseHandle();base.OnHandleDestroyed(e);}
        protected override void OnMouseEnter(EventArgs e){hovered=true;base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){hovered=false;base.OnMouseLeave(e);Invalidate();}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
        protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);Invalidate();}
        protected override void OnDropDown(EventArgs e){
            // Whole rows, including the last one; the UART list formerly had a
            // fixed 310px height for 32px rows, leaving a cut-off bottom item.
            // IntegralHeight stays false: changing it here recreates the HWND
            // mid-open. Explicit height already contains an integral row count.
            DropDownHeight=Math.Max(1,Math.Min(Items.Count,MaxDropDownItems))*ItemHeight+2;
            popup.PrepareFor(Handle);base.OnDropDown(e);Invalidate();
        }
        protected override void OnDropDownClosed(EventArgs e){base.OnDropDownClosed(e);Invalidate();}
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            bool active=(e.State&(DrawItemState.Selected|DrawItemState.HotLight))!=0;
            bool closed=(e.State&DrawItemState.ComboBoxEdit)!=0;
            Rectangle row=e.Bounds;
            if(!closed)row=popup.FullRow(row);
            using(var b=new SolidBrush(closed?Theme.Surface:active?Theme.Selection:Theme.Popup))e.Graphics.FillRectangle(b,row);
            var bounds=new Rectangle(row.X+17,row.Y,Math.Max(1,row.Width-34),row.Height);
            if(e.Index>=0&&e.Index<Items.Count)TextRenderer.DrawText(e.Graphics,GetItemText(Items[e.Index]),Font,bounds,Enabled?Theme.Text:Theme.DisabledText,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            // UCM uses the full selected row, not the native dotted focus box.
        }
        private void DrawClosed(Graphics g)
        {
            using(var background=new SolidBrush(Parent==null?Theme.Background:Parent.BackColor))g.FillRectangle(background,ClientRectangle);g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Theme.Shape(new Rectangle(0,0,Width-1,Height-1),6))
            using(var fill=new SolidBrush(!Enabled?Theme.DisabledBackground:hovered?Theme.Hover:Theme.Surface))using(var line=new Pen(!Enabled?Theme.DisabledBorder:Focused?Theme.FocusBorder:Theme.Border)){
                g.FillPath(fill,path);g.DrawPath(line,path);
            }
            string label=SelectedItem==null?"Кабель не выбран":GetItemText(SelectedItem);
            TextRenderer.DrawText(g,label,Font,new Rectangle(14,1,Math.Max(1,Width-44),Height-2),Enabled?Theme.Text:Theme.DisabledText,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            int x=Width-17,y=Height/2;using(var pen=new Pen(Enabled?Theme.Muted:Theme.DisabledText))g.DrawLines(pen,new Point[]{new Point(x-4,y-2),new Point(x,y+2),new Point(x+4,y-2)});
        }
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x0201||m.Msg==0x0100||(m.Msg==0x014f&&m.WParam!=IntPtr.Zero))popup.PrepareFor(Handle);
            // WinForms reflects WM_CTLCOLORLISTBOX back to the combo. Native
            // background/animation/scroll painting needs the same UCM brush.
            if(m.Msg==0x0134||m.Msg==0x2134){m.Result=ComboPopup.ColorList(m.WParam);return;}
            if(m.Msg==0x0014){m.Result=new IntPtr(1);return;} // full background is in the same buffer
            if(m.Msg==0x000f){
                PaintData paint;IntPtr dc=BeginPaint(Handle,out paint);
                try{if(dc!=IntPtr.Zero&&Width>0&&Height>0)using(var target=Graphics.FromHdc(dc))using(var buffer=BufferedGraphicsManager.Current.Allocate(target,ClientRectangle)){DrawClosed(buffer.Graphics);buffer.Render(target);}}
                finally{EndPaint(Handle,ref paint);}m.Result=IntPtr.Zero;return;
            }
            if((m.Msg==0x0317||m.Msg==0x0318)&&m.WParam!=IntPtr.Zero){using(var g=Graphics.FromHdc(m.WParam))DrawClosed(g);m.Result=IntPtr.Zero;return;}
            base.WndProc(ref m);
        }
    }

    // Port of UCM native/main.cpp preparePopupWindow + popupSubclass (23.11.2026).
    // The ComboLBox is a top-level HWND: buffering only the closed combo misses
    // USER32's animated first frame. Keep native animation and selection.
    internal sealed class ComboPopup : NativeWindow
    {
        [StructLayout(LayoutKind.Sequential)] private struct Rect {public int Left,Top,Right,Bottom;}
        [StructLayout(LayoutKind.Sequential)] private struct Info {public int Size;public Rect Item,Button;public int State;public IntPtr Combo,Edit,List;}
        [StructLayout(LayoutKind.Sequential)] private struct PaintData {public IntPtr Dc;public int Erase;public Rect Bounds;public int Restore,IncUpdate;public int R0,R1,R2,R3,R4,R5,R6,R7;}
        [StructLayout(LayoutKind.Sequential)] private struct Styles {public uint Old,New;}
        [StructLayout(LayoutKind.Sequential)] private struct Position {public IntPtr Window,After;public int X,Y,Width,Height;public uint Flags;}
        [DllImport("user32.dll")] private static extern bool GetComboBoxInfo(IntPtr window,ref Info info);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window,out Rect bounds);
        [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr window,out PaintData data);
        [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr window,ref PaintData data);
        [DllImport("user32.dll")] private static extern int FillRect(IntPtr dc,ref Rect bounds,IntPtr brush);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateSolidBrush(int color);
        [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] private static extern IntPtr GetLong64(IntPtr window,int index);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] private static extern int GetLong32(IntPtr window,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] private static extern IntPtr SetLong64(IntPtr window,int index,IntPtr value);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] private static extern int SetLong32(IntPtr window,int index,int value);
        [DllImport("user32.dll",EntryPoint="GetClassLongPtrW")] private static extern IntPtr GetClass64(IntPtr window,int index);
        [DllImport("user32.dll",EntryPoint="GetClassLongW")] private static extern uint GetClass32(IntPtr window,int index);
        [DllImport("user32.dll",EntryPoint="SetClassLongPtrW")] private static extern IntPtr SetClass64(IntPtr window,int index,IntPtr value);
        [DllImport("user32.dll",EntryPoint="SetClassLongW")] private static extern uint SetClass32(IntPtr window,int index,uint value);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr window,IntPtr region,bool redraw);
        [DllImport("user32.dll")] private static extern bool RedrawWindow(IntPtr window,IntPtr area,IntPtr region,uint flags);
        [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr window,string app,string classes);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
        // The class retains this brush, so it must live until process exit.
        private static readonly IntPtr BackgroundBrush=CreateSolidBrush(ColorTranslator.ToWin32(Theme.Popup));
        [DllImport("gdi32.dll")] private static extern int SetBkColor(IntPtr dc,int color);
        [DllImport("gdi32.dll")] private static extern int SetTextColor(IntPtr dc,int color);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll",ExactSpelling=true)] private static extern IntPtr GetProcAddress(IntPtr module,IntPtr ordinal);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate bool AllowDarkMode(IntPtr window,bool allow);
        internal static IntPtr ColorList(IntPtr dc){if(dc!=IntPtr.Zero){SetBkColor(dc,ColorTranslator.ToWin32(Theme.Popup));SetTextColor(dc,ColorTranslator.ToWin32(Theme.Text));}return BackgroundBrush;}
        internal Rectangle FullRow(Rectangle row){Rect bounds;if(Handle!=IntPtr.Zero&&GetClientRect(Handle,out bounds)){row.X=0;row.Width=Math.Max(1,bounds.Right-SlimScrollBar.Gutter);}return row;}
        private static void EnableDarkScrollbar(IntPtr window){
            // Same optional per-window API as UCM; no process/system theme changes.
            IntPtr entry=GetProcAddress(GetModuleHandle("uxtheme.dll"),new IntPtr(133));
            if(entry!=IntPtr.Zero)((AllowDarkMode)Marshal.GetDelegateForFunctionPointer(entry,typeof(AllowDarkMode)))(window,true);
        }
        private const long Borders=0x00800000|0x00400000|0x00040000|0x00300000, Edges=0x00000200|0x00020000|0x00000100|0x00000001, Composited=0x02000000;
        private static long GetLong(IntPtr h,int index){return IntPtr.Size==8?GetLong64(h,index).ToInt64():GetLong32(h,index);}
        private static void SetLong(IntPtr h,int index,long value){if(IntPtr.Size==8)SetLong64(h,index,new IntPtr(value));else SetLong32(h,index,unchecked((int)value));}
        private static long GetClass(IntPtr h,int index){return IntPtr.Size==8?GetClass64(h,index).ToInt64():GetClass32(h,index);}
        private static void SetClass(IntPtr h,int index,IntPtr value){if(IntPtr.Size==8)SetClass64(h,index,value);else SetClass32(h,index,unchecked((uint)value.ToInt32()));}
        internal void PrepareFor(IntPtr combo)
        {
            var info=new Info();info.Size=Marshal.SizeOf(typeof(Info));
            if(!GetComboBoxInfo(combo,ref info)||info.List==IntPtr.Zero)return;
            if(Handle!=info.List){ReleaseHandle();AssignHandle(info.List);EnableDarkScrollbar(Handle);SetWindowTheme(Handle,"DarkMode_Explorer",null);}
            SetClass(Handle,-10,BackgroundBrush);
            long classStyle=GetClass(Handle,-26);if((classStyle&0x00020000)!=0)SetClass(Handle,-26,new IntPtr(classStyle&~0x00020000));
            long style=GetLong(Handle,-16),extended=GetLong(Handle,-20);
            long clean=style&~Borders,cleanExtended=(extended&~Edges)|Composited;
            if(clean!=style||cleanExtended!=extended){SetLong(Handle,-16,clean);SetLong(Handle,-20,cleanExtended);SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,0x0001|0x0002|0x0004|0x0010|0x0008|0x0020);}
            SetWindowRgn(Handle,IntPtr.Zero,false);
            int smallCorners=3,dark=1,noBorder=-2;
            DwmSetWindowAttribute(Handle,33,ref smallCorners,4);DwmSetWindowAttribute(Handle,20,ref dark,4);DwmSetWindowAttribute(Handle,34,ref noBorder,4);
        }
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window,int msg,IntPtr w,IntPtr l);
        // ComboLBox already owns capture. Taking/releasing it closes the native dropdown.
        private bool draggingScroll;private int scrollGrab;
        private void ScrollMetrics(out Rectangle track,out int count,out int page,out int top)
        {
            Rect r;GetClientRect(Handle,out r);
            track=new Rectangle(Math.Max(0,r.Right-SlimScrollBar.Gutter),0,SlimScrollBar.Gutter,r.Bottom);
            count=Math.Max(0,SendMessage(Handle,0x18B,IntPtr.Zero,IntPtr.Zero).ToInt32());
            int itemHeight=Math.Max(1,SendMessage(Handle,0x1A1,IntPtr.Zero,IntPtr.Zero).ToInt32());
            page=Math.Max(1,r.Bottom/itemHeight);top=Math.Max(0,SendMessage(Handle,0x18E,IntPtr.Zero,IntPtr.Zero).ToInt32());
        }
        private void ScrollPopup(int position,int count,int page)
        {
            SendMessage(Handle,0x197,new IntPtr(Math.Max(0,Math.Min(Math.Max(0,count-page),position))),IntPtr.Zero);
            RedrawWindow(Handle,IntPtr.Zero,IntPtr.Zero,0x0001|0x0100);
        }
        private bool ScrollMessage(ref Message m)
        {
            if(m.Msg!=0x200&&m.Msg!=0x201&&m.Msg!=0x202&&m.Msg!=0x20A&&m.Msg!=0x215)return false;
            if(m.Msg==0x215){draggingScroll=false;return false;}
            Rectangle track;int count,page,top;ScrollMetrics(out track,out count,out page,out top);
            int x=unchecked((short)(m.LParam.ToInt64()&65535)),y=unchecked((short)((m.LParam.ToInt64()>>16)&65535));
            if(m.Msg==0x20A){int delta=unchecked((short)((m.WParam.ToInt64()>>16)&65535));ScrollPopup(top-delta/120*3,count,page);return true;}
            if(m.Msg==0x202&&draggingScroll){draggingScroll=false;return true;}
            if(m.Msg==0x200&&draggingScroll){var thumb=SlimScrollBar.Thumb(track,count,page,top);int travel=track.Height-thumb.Height;ScrollPopup(travel<=0?0:(int)((long)(y-scrollGrab)*Math.Max(0,count-page)/travel),count,page);return true;}
            if(!track.Contains(x,y))return false;
            if(m.Msg==0x201&&count>page){var thumb=SlimScrollBar.Thumb(track,count,page,top);if(thumb.Contains(x,y)){scrollGrab=y-thumb.Top;draggingScroll=true;}else ScrollPopup(top+(y<thumb.Top?-page:page),count,page);}
            return true;
        }
        private void PaintPopup(IntPtr dc)
        {
            Rect r;if(dc==IntPtr.Zero||!GetClientRect(Handle,out r)||r.Right<=0||r.Bottom<=0)return;
            using(var target=Graphics.FromHdc(dc))using(var buffer=BufferedGraphicsManager.Current.Allocate(target,new Rectangle(0,0,r.Right,r.Bottom))){
                buffer.Graphics.Clear(Theme.Popup);IntPtr memory=buffer.Graphics.GetHdc();
                try{var print=Message.Create(Handle,0x0318,memory,new IntPtr(4));base.WndProc(ref print);}
                finally{buffer.Graphics.ReleaseHdc(memory);}
                Rectangle track;int count,page,top;ScrollMetrics(out track,out count,out page,out top);
                SlimScrollBar.PaintTrack(buffer.Graphics,track,count,page,top,draggingScroll,Theme.Popup);
                buffer.Render(target);
            }
        }
        protected override void WndProc(ref Message m)
        {
            if(ScrollMessage(ref m)){m.Result=IntPtr.Zero;return;}
            if(m.Msg==0x0085||m.Msg==0x0083){m.Result=IntPtr.Zero;return;}
            if(m.Msg==0x0086){m.Result=new IntPtr(1);return;}
            if(m.Msg==0x0014){Rect r;if(m.WParam!=IntPtr.Zero&&GetClientRect(Handle,out r))FillRect(m.WParam,ref r,BackgroundBrush);m.Result=new IntPtr(1);return;}
            if(m.Msg==0x007c){var s=(Styles)Marshal.PtrToStructure(m.LParam,typeof(Styles));if(m.WParam.ToInt64()==-16)s.New&=unchecked((uint)~Borders);if(m.WParam.ToInt64()==-20)s.New=(s.New&unchecked((uint)~Edges))|(uint)Composited;Marshal.StructureToPtr(s,m.LParam,false);}
            if(m.Msg==0x000f){PaintData p;IntPtr dc=BeginPaint(Handle,out p);try{PaintPopup(dc);}finally{EndPaint(Handle,ref p);}m.Result=IntPtr.Zero;return;}
            if(m.Msg==0x0317||m.Msg==0x0318){PaintPopup(m.WParam);m.Result=IntPtr.Zero;return;}
            base.WndProc(ref m);
            if(m.Msg==0x0047||m.Msg==0x0018){long style=GetLong(Handle,-16);if((style&0x00300000)!=0)SetLong(Handle,-16,style&~0x00300000);}
            if(m.Msg==0x0047&&IsWindowVisible(Handle)){var p=(Position)Marshal.PtrToStructure(m.LParam,typeof(Position));if((p.Flags&0x0040)!=0||(p.Flags&0x0001)==0)RedrawWindow(Handle,IntPtr.Zero,IntPtr.Zero,0x0001|0x0100|0x0020);}
        }
    }
}
