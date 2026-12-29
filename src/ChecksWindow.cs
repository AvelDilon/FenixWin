using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace Fenix52
{
    public sealed class ChecksWindow:Form
    {
        private readonly Device device;
        private readonly DarkComboBox choice=new DarkComboBox();
        private readonly Label title=new Label(), detail=new Label(), hint=new Label(), caution=new Label();
        private readonly RoundedButton next=new RoundedButton(), start=new RoundedButton(), reset=new RoundedButton();
        private readonly RoundedButton yes=new RoundedButton(), no=new RoundedButton();
        private readonly string[] steps={"Зажигание 0","Кабель: положение 3","Зажигание II"};
        private readonly string[] prompts={
            "Остановите двигатель и поверните ключ в положение 0.",
            "Установите переключатель на 3. Подключите кабель к автомобилю.",
            "Включите зажигание II. Двигатель оставьте выключенным."};
        private int step;
        private Dtm4Check selected;
        private Dtm4Test test;
        private bool busy, awaitingObservation;
        private string attempt;
        public ChecksWindow(Device cable)
        {
            device=cable;Theme.ApplyWindow(this);
            Text="Проверка механизмов · Fenix52 "+WorkflowReport.Version;StartPosition=FormStartPosition.CenterParent;
            BackColor=Theme.Background;ForeColor=Theme.Text;Font=new Font("Segoe UI",10);
            ClientSize=new Size(860,420);MinimumSize=Size;
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(22),ColumnCount=1,RowCount=5};
            foreach(int n in new int[]{44,52,154,58})grid.RowStyles.Add(new RowStyle(SizeType.Absolute,n));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(grid);
            grid.Controls.Add(new Label{Text="ПРОВЕРКА МЕХАНИЗМОВ",Dock=DockStyle.Fill,Font=new Font("Segoe UI",19,FontStyle.Bold)});
            var selection=new TableLayoutPanel{ColumnCount=2,RowCount=1,Dock=DockStyle.Fill};
            selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            selection.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,210));
            selection.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            choice.Anchor=AnchorStyles.Left|AnchorStyles.Right;choice.Margin=new Padding(0,0,10,0);
            choice.DropDownHeight=8*choice.ItemHeight+2;
            foreach(var item in Dtm4Check.All)choice.Items.Add(item);
            choice.SelectedIndex=0;
            reset.Text="Сменить проверку";reset.Size=new Size(210,Theme.ControlHeight);
            reset.Anchor=AnchorStyles.Right;reset.Margin=Padding.Empty;
            selection.Controls.Add(choice,0,0);selection.Controls.Add(reset,1,0);grid.Controls.Add(selection);
            var card=new RoundedPanel{Dock=DockStyle.Fill};
            var body=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Theme.Panel,ColumnCount=1,RowCount=4};
            foreach(int n in new int[]{32,25,24})body.RowStyles.Add(new RowStyle(SizeType.Absolute,n));
            body.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            title.Font=new Font("Segoe UI",13,FontStyle.Bold);
            hint.ForeColor=Color.FromArgb(193,193,193);
            foreach(var label in new[]{title,detail,hint,caution}){
                label.Dock=DockStyle.Fill;label.BackColor=Theme.Panel;body.Controls.Add(label);
            }
            card.Controls.Add(body);grid.Controls.Add(card);
            // Launch is physically separate from the three confirmation clicks.
            var row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1};
            foreach(int width in new int[]{240,168,168})row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            row.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            int col=0;
            foreach(var button in new[]{next,yes,no,start}){
                button.Size=new Size(button==next?230:button==start?216:158,Theme.ControlHeight);
                button.Margin=Padding.Empty;button.Anchor=button==start?AnchorStyles.Right:AnchorStyles.Left;
                row.Controls.Add(button,col++,0);
            }
            next.Primary=true;start.Primary=true;yes.Text="Есть отклик";no.Text="Нет отклика";
            grid.Controls.Add(row);
            grid.Controls.Add(new Label{Dock=DockStyle.Fill,ForeColor=Color.FromArgb(198,198,198),
                Text="Нейтраль, стояночный тормоз затянут. Держитесь в стороне от вентилятора и ремней.\r\nПри неожиданном срабатывании другого узла сразу поверните ключ в 0."});
            choice.SelectedIndexChanged+=delegate{if(!busy&&step==0)Prepare();};
            next.Click+=delegate{Advance();};
            reset.Click+=delegate{ResetCheck();};
            start.Click+=delegate{if(busy)CancelWork();else StartTest();};
            yes.Click+=delegate{Observe(true);};no.Click+=delegate{Observe(false);};
            new SafeClose(this,delegate{return busy;},CancelWork,
                delegate{return selected.Tag+"\r\n"+title.Text+"\r\n"+detail.Text+"\r\n"+hint.Text+"\r\n"+caution.Text;},
                delegate(string message){detail.Text=message;});
            Prepare();
        }
        private bool Usable {get{return device!=null&&device.SupportsReader;}}
        private void Prepare()
        {
            if(step==0)selected=(Dtm4Check)choice.SelectedItem;
            choice.Enabled=step==0;reset.Visible=step>0;reset.Enabled=true;
            next.Visible=step<3;next.Enabled=Usable&&step<3;
            if(step<3)next.Text=steps[step];
            start.Text="Запустить проверку";start.Visible=step==3;start.Enabled=Usable&&step==3;
            awaitingObservation=yes.Visible=no.Visible=false;
            title.Text=step<3?"Подготовка "+(step+1)+" из 3":"Готово к запуску";
            detail.Text=!Usable?"Выберите кабель в главном окне.":step<3?prompts[step]:"Перед запуском убедитесь, что двигатель остановлен.";
            hint.Text="DTM4  ·  3 с     "+selected.Observe;
            caution.Text=selected.Caution;
        }
        private void ResetCheck()
        {
            if(busy)return;
            step=0;test=null;attempt=null;Prepare();
        }
        private void Advance()
        {
            if(busy||!Usable||step>=3)return;
            try{
                if(step==0)attempt="dtm4-"+selected.Code+"-"+Guid.NewGuid().ToString("N").Substring(0,10);
                EvidenceSession.Active.Event("DTM4-SETUP",attempt+"; "+selected.Tag+"; user_confirmation="+steps[step]+"; measured=false");
                step++;Prepare();
            }catch(Exception e){Finish(e);}
        }
        private void Observe(bool observed)
        {
            if(busy||!awaitingObservation||step!=4)return;
            try{
                EvidenceSession.Active.Event("DTM4-OBSERVATION",attempt+"; "+selected.Tag+"; source=user; observed="+observed);
                awaitingObservation=yes.Visible=no.Visible=false;
                detail.Text=observed?"Отмечено срабатывание.":"Отклик не замечен. Проверьте запись обмена.";
            }catch(Exception e){hint.Text=e.Message;}
        }
        private void CancelWork()
        {
            if(!busy)return;
            test.Cancel=true;start.Enabled=false;start.Text="Останавливаю…";
            detail.Text="Поверните ключ в 0. Жду завершения группы импульсов.";
        }
        private void Finish(Exception error)
        {
            title.Text=error==null?"Результат наблюдения":error is OperationCanceledException?"Отмена":"Проверка прервана";
            busy=false;step=4;start.Enabled=start.Visible=next.Visible=false;
            reset.Enabled=reset.Visible=true;
            awaitingObservation=yes.Visible=no.Visible=error==null;
            detail.Text=error==null?"Команда передана. Вы заметили срабатывание?":
                error is OperationCanceledException?"Проверка остановлена.":error.Message;
            hint.Text="Выключите зажигание. "+(error==null?"Отметьте результат наблюдения.":"Этап — "+(test==null?"подготовка":test.Phase));
        }
        private void StartTest()
        {
            if(busy||step!=3||!Usable||choice.SelectedItem!=selected)return;
            var current=new Dtm4Test(selected,delegate(string message){
                BeginInvoke(new Action(delegate{if(busy&&!test.Cancel)detail.Text=message;}));
            });
            title.Text=selected.Name;test=current;busy=true;reset.Enabled=false;start.Text="Остановить";detail.Text="Открываю кабель";
            hint.Text="Двигатель должен оставаться выключенным.";
            var worker=new Thread(delegate(){
                Exception failure=null;
                try{current.RunRecorded(attempt,device.ToString(),delegate{return new FtdiLine(device);});}
                catch(Exception e){failure=e;}
                BeginInvoke(new Action(delegate{Finish(failure);}));
            });
            worker.IsBackground=true;
            try{worker.Start();}catch(Exception e){Finish(e);}
        }
    }
}
