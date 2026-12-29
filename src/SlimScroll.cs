using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Fenix52
{
    // A permanent 12px gutter, with a 6px thumb. Never changes system metrics.
    internal sealed class SlimScrollBar : Control
    {
        public const int Gutter=12;
        private int total,page,value,grab;
        private bool dragging,hover;
        public event Action<int> Scrolled;
        public SlimScrollBar(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);TabStop=false;BackColor=Theme.Background;Width=Gutter;}
        public int Maximum {get{return Math.Max(0,total-page);}}
        public int Value {get{return value;}}
        public void SetRange(int extent,int visible,int position){total=Math.Max(0,extent);page=Math.Max(1,visible);value=Math.Max(0,Math.Min(Maximum,position));Invalidate();}
        internal static Rectangle Thumb(Rectangle track,int extent,int visible,int position)
        {
            if(extent<=visible||track.Height<4)return Rectangle.Empty;
            int h=Math.Min(track.Height,Math.Max(24,(int)((long)track.Height*visible/extent)));
            int y=track.Top+(int)((long)(track.Height-h)*Math.Max(0,Math.Min(extent-visible,position))/Math.Max(1,extent-visible));
            return new Rectangle(track.Left+(track.Width-6)/2,y,6,h);
        }
        internal static void PaintTrack(Graphics g,Rectangle track,int extent,int visible,int position,bool active,Color background)
        {
            using(var brush=new SolidBrush(background))g.FillRectangle(brush,track);
            Rectangle thumb=Thumb(track,extent,visible,position);if(thumb.IsEmpty)return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Theme.Shape(thumb,3))using(var brush=new SolidBrush(active?Theme.Muted:Color.FromArgb(86,86,86)))g.FillPath(brush,path);
        }
        private void MoveTo(int position){int next=Math.Max(0,Math.Min(Maximum,position));if(next==value)return;value=next;Invalidate();if(Scrolled!=null)Scrolled(value);}
        protected override void OnPaint(PaintEventArgs e){PaintTrack(e.Graphics,ClientRectangle,total,page,value,hover||dragging,BackColor);}
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left||Maximum==0)return;var thumb=Thumb(ClientRectangle,total,page,value);if(thumb.Contains(e.Location)){grab=e.Y-thumb.Top;dragging=true;Capture=true;}else MoveTo(value+(e.Y<thumb.Top?-page:page));}
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(!dragging)return;var thumb=Thumb(ClientRectangle,total,page,value);int travel=Height-thumb.Height;MoveTo(travel<=0?0:(int)((long)(e.Y-grab)*Maximum/travel));}
        protected override void OnMouseUp(MouseEventArgs e){dragging=false;Capture=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)dragging=false;base.OnMouseCaptureChanged(e);}
        protected override void OnMouseWheel(MouseEventArgs e){MoveTo(value-e.Delta/120*Math.Max(1,Math.Min(page,3)));var handled=e as HandledMouseEventArgs;if(handled!=null)handled.Handled=true;}
    }

    internal static class ScrollNative
    {
        [StructLayout(LayoutKind.Sequential)] private struct Styles {public uint Old,New;}
        [DllImport("user32.dll",CharSet=CharSet.Auto)] internal static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
        internal static void HideNativeStyle(ref Message m)
        {
            if(m.Msg!=0x7c||m.WParam.ToInt64()!=-16)return;
            var s=(Styles)Marshal.PtrToStructure(m.LParam,typeof(Styles));s.New&=~0x00300000u;Marshal.StructureToPtr(s,m.LParam,false);
        }
    }
    internal sealed class DarkTextBox : TextBox
    {
        public event Action ViewChanged;
        public int FirstLine {get{return IsHandleCreated?ScrollNative.SendMessage(Handle,0xCE,IntPtr.Zero,IntPtr.Zero).ToInt32():0;}}
        public int LineCount {get{return IsHandleCreated?ScrollNative.SendMessage(Handle,0xBA,IntPtr.Zero,IntPtr.Zero).ToInt32():1;}}
        public int PageLines {get{return Math.Max(1,ClientSize.Height/Math.Max(1,Font.Height));}}
        public void ScrollTo(int line){if(IsHandleCreated)ScrollNative.SendMessage(Handle,0xB6,IntPtr.Zero,new IntPtr(line-FirstLine));}
        protected override CreateParams CreateParams {get{var p=base.CreateParams;p.Style&=~0x00300000;return p;}}
        protected override void WndProc(ref Message m){
            if(m.Msg==0x20A){int delta=unchecked((short)((m.WParam.ToInt64()>>16)&65535));ScrollTo(Math.Max(0,Math.Min(Math.Max(0,LineCount-PageLines),FirstLine-delta/120*3)));m.Result=IntPtr.Zero;return;}
            ScrollNative.HideNativeStyle(ref m);base.WndProc(ref m);if(ViewChanged!=null&&(m.Msg==0xF||m.Msg==0x115||m.Msg==0x20A||m.Msg==0xB6||m.Msg==0xC||m.Msg==0xC2||m.Msg==0x5||m.Msg==0x101))ViewChanged();}
    }
    internal sealed class DarkListBox : ListBox
    {
        public event Action ViewChanged;
        public int PageItems {get{return Math.Max(1,ClientSize.Height/Math.Max(1,ItemHeight));}}
        protected override CreateParams CreateParams {get{var p=base.CreateParams;p.Style&=~0x00300000;return p;}}
        protected override void WndProc(ref Message m){
            if(m.Msg==0x20A){int delta=unchecked((short)((m.WParam.ToInt64()>>16)&65535));if(Items.Count>0)TopIndex=Math.Max(0,Math.Min(Math.Max(0,Items.Count-PageItems),TopIndex-delta/120*3));if(ViewChanged!=null)ViewChanged();m.Result=IntPtr.Zero;return;}
            ScrollNative.HideNativeStyle(ref m);base.WndProc(ref m);if(ViewChanged!=null&&(m.Msg==0xF||m.Msg==0x115||m.Msg==0x20A||m.Msg==0x197||m.Msg==0x5||m.Msg==0x100||m.Msg>=0x180&&m.Msg<=0x186))ViewChanged();}
    }
    internal sealed class DarkDataGridView : DataGridView
    {
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int count=Rows.Count,page=Math.Max(1,DisplayedRowCount(false));
            if(count>page)FirstDisplayedScrollingRowIndex=Math.Max(0,Math.Min(count-page,Math.Max(0,FirstDisplayedScrollingRowIndex)-e.Delta/120*3));
            var handled=e as HandledMouseEventArgs;if(handled!=null)handled.Handled=true;
        }
    }
    // Native editors retain text selection, keyboard navigation and accessibility.
    // Only their scrollbar is replaced; the editor width is constant.
    internal sealed class SlimScrollHost : Panel
    {
        private readonly Control editor;
        private readonly SlimScrollBar bar=new SlimScrollBar();
        private Func<int> extent,page,position;
        private Action<int> move;
        private bool syncing;
        public SlimScrollHost(DarkTextBox text):this((Control)text)
        {
            text.ScrollBars=ScrollBars.None;extent=delegate{return text.LineCount;};page=delegate{return text.PageLines;};position=delegate{return text.FirstLine;};move=text.ScrollTo;
            text.ViewChanged+=Sync;text.TextChanged+=delegate{Sync();};Sync();
        }
        public SlimScrollHost(DarkListBox list):this((Control)list)
        {
            list.HorizontalScrollbar=false;extent=delegate{return list.Items.Count;};page=delegate{return list.PageItems;};position=delegate{return list.TopIndex;};move=delegate(int n){if(list.Items.Count>0)list.TopIndex=n;};
            list.ViewChanged+=Sync;list.SelectedIndexChanged+=delegate{Sync();};Sync();
        }
        public SlimScrollHost(DarkDataGridView grid):this((Control)grid)
        {
            grid.ScrollBars=ScrollBars.None;extent=delegate{return grid.Rows.Count;};page=delegate{return Math.Max(1,(grid.ClientSize.Height-grid.ColumnHeadersHeight)/Math.Max(1,grid.RowTemplate.Height));};position=delegate{return Math.Max(0,grid.FirstDisplayedScrollingRowIndex);};move=delegate(int n){if(grid.Rows.Count>0)grid.FirstDisplayedScrollingRowIndex=n;};
            grid.Scroll+=delegate{Sync();};grid.RowsAdded+=delegate{Sync();};grid.RowsRemoved+=delegate{Sync();};grid.SelectionChanged+=delegate{Sync();};Sync();
        }
        private SlimScrollHost(Control control)
        {
            editor=control;DoubleBuffered=true;var grid=control as DataGridView;BackColor=grid==null?control.BackColor:grid.BackgroundColor;Margin=Padding.Empty;
            editor.Dock=DockStyle.None;editor.Margin=Padding.Empty;Controls.Add(editor);Controls.Add(bar);bar.BackColor=BackColor;
            bar.Scrolled+=delegate(int n){if(move!=null){move(n);Sync();}};
            editor.HandleCreated+=delegate{Sync();};editor.FontChanged+=delegate{Sync();};
        }
        protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);if(editor==null)return;editor.SetBounds(0,0,Math.Max(1,ClientSize.Width-SlimScrollBar.Gutter),ClientSize.Height);bar.SetBounds(Math.Max(0,ClientSize.Width-SlimScrollBar.Gutter),0,SlimScrollBar.Gutter,ClientSize.Height);Sync();}
        private void Sync(){if(syncing||extent==null||IsDisposed)return;syncing=true;try{bar.SetRange(extent(),page(),position());}finally{syncing=false;}}
    }
}
