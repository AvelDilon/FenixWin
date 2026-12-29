using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Fenix52
{
    public sealed class FaultCatalogWindow : Form
    {
        private readonly TextBox search=new TextBox();
        private readonly DarkTextBox details=new DarkTextBox();
        private readonly DarkListBox codes=new DarkListBox();
        private readonly Label title=new Label(),count=new Label();
        private readonly LinkLabel source=new LinkLabel(),table=new LinkLabel();
        public FaultCatalogWindow()
        {
            Theme.ApplyWindow(this);Text="Коды Fenix 5.2 · Volvo · "+WorkflowReport.Version;
            ClientSize=new Size(1160,780);MinimumSize=new Size(1000,700);
            StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",11);
            BackColor=Theme.Background;ForeColor=Theme.Text;
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(22),ColumnCount=1,RowCount=4};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,40));root.RowStyles.Add(new RowStyle(SizeType.Absolute,52));
            root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,30));Controls.Add(root);
            root.Controls.Add(new Label{Text="КОДЫ FENIX 5.2",Font=new Font("Segoe UI",19,FontStyle.Bold),Dock=DockStyle.Fill});
            var find=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
            find.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,200));find.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            find.Controls.Add(new Label{Text="Код или название",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft});
            search.BackColor=Theme.Surface;search.ForeColor=Theme.Text;search.BorderStyle=BorderStyle.None;
            find.Controls.Add(new RoundedField(search){Dock=DockStyle.Fill,Margin=new Padding(0,7,0,7)});root.Controls.Add(find);
            var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,350));body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.Controls.Add(body);
            var left=new RoundedPanel{Dock=DockStyle.Fill,Padding=new Padding(10),Margin=new Padding(0,0,12,0)};body.Controls.Add(left);
            codes.Dock=DockStyle.Fill;codes.BorderStyle=BorderStyle.None;codes.BackColor=Theme.Panel;codes.ForeColor=Theme.Text;
            codes.DrawMode=DrawMode.OwnerDrawFixed;codes.ItemHeight=38;codes.IntegralHeight=false;
            codes.DrawItem+=delegate(object sender,DrawItemEventArgs e){
                if(e.Index<0)return;bool selected=(e.State&DrawItemState.Selected)!=0;
                using(var brush=new SolidBrush(selected?Theme.Selection:Theme.Panel))e.Graphics.FillRectangle(brush,e.Bounds);
                var rect=e.Bounds;rect.Inflate(-8,0);
                TextRenderer.DrawText(e.Graphics,codes.Items[e.Index].ToString(),Font,rect,Theme.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            };left.Controls.Add(new SlimScrollHost(codes){Dock=DockStyle.Fill});
            var right=new RoundedPanel{Dock=DockStyle.Fill,Margin=Padding.Empty};body.Controls.Add(right);
            var card=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,BackColor=Theme.Panel};
            card.RowStyles.Add(new RowStyle(SizeType.Absolute,82));card.RowStyles.Add(new RowStyle(SizeType.Percent,100));card.RowStyles.Add(new RowStyle(SizeType.Absolute,36));right.Controls.Add(card);
            title.Font=new Font("Segoe UI",15,FontStyle.Bold);title.Dock=DockStyle.Fill;card.Controls.Add(title);
            details.Multiline=true;details.ReadOnly=true;details.ScrollBars=ScrollBars.Vertical;details.Dock=DockStyle.Fill;
            details.BackColor=Theme.Panel;details.ForeColor=Theme.Text;details.BorderStyle=BorderStyle.None;details.Font=Font;card.Controls.Add(new SlimScrollHost(details){Dock=DockStyle.Fill});
            var links=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,BackColor=Theme.Panel};
            foreach(var link in new[]{source,table}){link.AutoSize=true;link.LinkColor=Theme.Text;link.ActiveLinkColor=Theme.Text;link.VisitedLinkColor=Theme.Muted;link.Margin=new Padding(0,9,22,0);links.Controls.Add(link);}
            source.Text="Процедура Volvo";table.Text="Таблица Volvo";card.Controls.Add(links);
            count.Dock=DockStyle.Fill;count.ForeColor=Theme.Muted;count.TextAlign=ContentAlignment.MiddleLeft;root.Controls.Add(count);
            search.TextChanged+=delegate{Filter();};codes.SelectedIndexChanged+=delegate{ShowCode();};
            source.LinkClicked+=delegate{var item=codes.SelectedItem as FaultInfo;if(item!=null)OpenSource(item.Source);};
            table.LinkClicked+=delegate{OpenSource(FaultCatalog.Source);};Filter();
        }
        private void OpenSource(string url){try{Process.Start(url);}catch(Exception e){MessageBox.Show(this,e.Message,"Не удалось открыть источник");}}
        private void Filter()
        {
            var old=codes.SelectedItem as FaultInfo;codes.BeginUpdate();
            try{codes.Items.Clear();foreach(var item in FaultCatalog.Search(search.Text))codes.Items.Add(item);
                int selected=old==null?-1:codes.Items.IndexOf(old);codes.SelectedIndex=selected>=0?selected:codes.Items.Count>0?0:-1;
            }finally{codes.EndUpdate();}
            count.Text="Найдено: "+codes.Items.Count+" из 39 · Volvo V70 / Fenix 5.2 · копия руководства: Workshop Manuals";ShowCode();
        }
        private void ShowCode()
        {
            var item=codes.SelectedItem as FaultInfo;
            title.Text=item==null?"Код не найден":item.ToString();details.Text=item==null?"":item.DetailText();
            source.Enabled=item!=null;source.Visible=item!=null&&item.Source!=FaultCatalog.Source;
        }
    }
}
