using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Fenix52
{
    // Fixed 10400 8N1 entry verified in vehicle session 52388b5a.
    // One request per manually marked ignition cycle; no speed selection or retries.
    public sealed class LiveConnection
    {
        public const uint Baud=10400;
        public volatile bool Cancel;
        public Action<string,string> Changed;
        private readonly IClock clock;
        private readonly Func<uint,IUart> open;
        private readonly string directory;
        private readonly object gate=new object();
        private string waiting;
        private int ticket;
        private bool confirmed;
        public uint FoundRate {get;private set;}
        public int Attempts {get;private set;}
        public int Requests {get;private set;}
        public string FoundSource {get;private set;}
        public string Waiting {get{lock(gate)return waiting;}}
        public int Ticket {get{lock(gate)return ticket;}}
        public LiveConnection(IClock clock,Func<uint,IUart> open,string directory)
        {this.clock=clock;this.open=open;this.directory=directory;if(EvidenceSession.Active==null)Directory.CreateDirectory(directory);}
        // Ticket binds a click to this exact prompt, not a subsequent ignition cycle.
        public bool Confirm(int expectedTicket)
        {lock(gate){if(Cancel||waiting==null||confirmed||ticket!=expectedTicket)return false;confirmed=true;return true;}}
        private void Check()
        {
            if(Cancel)throw new OperationCanceledException("Подключение остановлено; записи сохранены.");
        }
        private void Notice(string stage,string message){if(Changed!=null)Changed(stage,message);}
        private void Prompt(string stage,string message)
        {lock(gate){waiting=stage;confirmed=false;ticket++;}Notice(stage,message);}
        private bool TakeConfirmation()
        {lock(gate){if(!confirmed)return false;waiting=null;confirmed=false;return true;}}
        private void ClearPrompt(){lock(gate){waiting=null;confirmed=false;}}
        private void Log(TextWriter log,double begin,string direction,string value)
        {
            string time=(clock.Milliseconds-begin).ToString("F3",CultureInfo.InvariantCulture);
            if(direction=="RX"||direction=="RX_UNTRUSTED"||direction=="TX_ATTEMPT"||direction=="TX_OK")log.WriteLine(time+","+direction+","+value);
            else log.WriteLine("# "+direction+" time_ms="+time+"; "+value.Replace('\r',' ').Replace('\n',' '));
            log.Flush();
        }

        public uint Run(Action<IUart,uint> receiveLive)
        {
            const uint rate=Baud;
            FoundRate=0;FoundSource="none";Attempts=0;Requests=0;
            using(var summary=EvidenceLog.Open(Path.Combine(directory,"summary.csv"),new UTF8Encoding(true)))
            {
                summary.WriteLine("attempt,baud,tx_attempted,tx_ok,bytes,frames,line_errors,first_window,second_window,result");summary.Flush();
                try {
                    {
                        Check();Attempts++;
                        string rateSource="fixed_vehicle_test_52388b5a";
                        string path=Path.Combine(directory,Attempts.ToString("00")+"-"+rate+"-entry.csv");
                        bool tx=false,txOk=false,first=false,second=false;long bytes=0;int errors=0;
                        string result="interrupted";var parser=new LiveFrameParser();double begin=clock.Milliseconds;
                        using(var log=EvidenceLog.Open(path,new UTF8Encoding(true)))
                        {
                            log.WriteLine("# FENIX52 FIXED CONNECTION; baud_requested="+rate+"; format=8N1; checksum=none; ignition_marks=manual; working_setting_tested_on_vehicle=true; physical_baud_measured=false");
                            log.WriteLine("# "+LiveEngineering.Metadata());
                            log.WriteLine("# capture_start_utc="+DateTime.UtcNow.ToString("o"));log.WriteLine("time_ms,direction,hex");log.Flush();
                            Log(log,begin,"SOURCE",rateSource);
                            try {
                                Prompt("ENTRY-OFF","Выключите зажигание и подтвердите. Двигатель должен быть остановлен.");
                                double wait=clock.Milliseconds;
                                while(true){Check();if(TakeConfirmation())break;if(clock.Milliseconds-wait>=120000)throw new TimeoutException("Нет отметки выключения зажигания за 120 секунд.");clock.Sleep(20);}
                                Log(log,begin,"MARK","ignition_off_manual");
                                Notice("ENTRY-PAUSE","Зажигание оставьте выключенным. Пауза 3 секунды перед подключением.");
                                double off=clock.Milliseconds;while(clock.Milliseconds-off<3000){Check();clock.Sleep(20);}
                                Check();
                                using(var uart=open(rate)){
                                    Log(log,begin,"OPEN",rate.ToString(CultureInfo.InvariantCulture));
                                    Check();Prompt("ENTRY-ON",rate+" бод: кабель готов. Включите зажигание II, двигатель не запускайте; сразу подтвердите.");
                                    double onWait=clock.Milliseconds,listenStart=-1,lastFrame=-1,lastNotice=clock.Milliseconds;
                                    const double duration=12000;
                                    var buffer=new byte[4096];
                                    while(true){
                                        Check();int count=uart.Read(buffer);
                                        if(count<0||count>buffer.Length)throw new IOException("Invalid UART byte count");
                                        double now=clock.Milliseconds;var status=uart as IUartStatus;
                                        bool error=status!=null&&((status.LineStatus&0x1e00)!=0||status.ReadStatus!=0);
                                        if(error){errors++;parser.ResetContinuity();first=false;lastFrame=-1;Log(log,begin,"LINE_ERROR",status.LineStatus+"; read_status="+status.ReadStatus);}
                                        if(lastFrame>=0&&now-lastFrame>3000){parser.ResetContinuity();first=false;lastFrame=-1;}
                                        if(count>0){
                                            bytes+=count;Log(log,begin,error?"RX_UNTRUSTED":"RX",BitConverter.ToString(buffer,0,count).Replace('-',' '));
                                            if(!error){
                                                // Process byte by byte: the second window starts at a NEW
                                                // delimiter; a single USB read cannot reuse the first five frames.
                                                var one=new byte[1];
                                                for(int i=0;i<count;i++){
                                                    one[0]=buffer[i];if(parser.Feed(one,1).Count>0)lastFrame=now;
                                                    if(parser.Consecutive>=5){
                                                        if(first){second=true;break;}
                                                        first=true;parser.ResetContinuity();
                                                        Notice("ENTRY-VERIFY",rate+" бод: первые 5 кадров получены; проверяю следующую отдельную группу.");
                                                    }
                                                }
                                            }
                                        }
                                        if(status!=null&&status.ReadStatus!=0)throw new IOException("UART read status="+status.ReadStatus+"; returned bytes saved");
                                        Check();
                                        if(second){
                                            ClearPrompt();FoundRate=rate;FoundSource=rateSource;result="stream_confirmed";Log(log,begin,"MATCH","two_disjoint_five_frame_windows; no_crc; source="+rateSource);
                                            summary.WriteLine(Attempts+","+rate+","+tx+","+txOk+","+bytes+","+parser.Frames+","+errors+",True,True,stream_confirmed");summary.Flush();
                                            Notice("ENTRY-FOUND",rate+" бод: поток подтверждён. Запись продолжается.");
                                            if(receiveLive!=null)receiveLive(uart,rate);
                                            return rate;
                                        }
                                        if(listenStart<0&&TakeConfirmation()){
                                            Log(log,begin,"MARK","ignition_on_manual; engine_off_manual");
                                            listenStart=clock.Milliseconds;
                                            // A stream already seen needs no request, even if confirmation
                                            // arrived during its initial five-frame verification.
                                            if(!first&&parser.Frames==0&&parser.Consecutive==0){
                                                tx=true;Log(log,begin,"TX_ATTEMPT","0F 55");Check();uart.Write(new byte[]{0x0f,0x55});Requests++;txOk=true;Log(log,begin,"TX_OK","0F 55");
                                            }else Log(log,begin,"TX_SKIPPED","frames_already_received");
                                            Notice("ENTRY-LISTEN",rate+" бод: принимаю ответ. Зажигание оставьте включённым, двигатель не запускайте.");
                                        }
                                        if(listenStart<0&&now-onWait>=120000)throw new TimeoutException("Нет отметки зажигания II за 120 секунд.");
                                        if(listenStart>=0&&now-listenStart>=duration){result="not_confirmed";break;}
                                        if(listenStart>=0&&now-lastNotice>=500){lastNotice=now;Notice("ENTRY-LISTEN",rate+" бод · байтов "+bytes+" · кадров "+parser.Frames+" · TX "+(txOk?"0F 55":"нет"));}
                                        clock.Sleep(10);
                                    }
                                }
                            }catch(Exception e){Log(log,begin,"ABORT",e.GetType().Name+": "+e.Message);throw;}
                            finally {
                                ClearPrompt();Log(log,begin,"END",result+"; bytes="+bytes+"; frames="+parser.Frames+"; tx_attempted="+tx+"; tx_ok="+txOk);
                                if(!second){summary.WriteLine(Attempts+","+rate+","+tx+","+txOk+","+bytes+","+parser.Frames+","+errors+","+first+","+second+","+result);summary.Flush();}
                            }
                        }
                    }
                    Notice("ENTRY-NOT-FOUND","Поток на 10400 бод не получен. Запись сохранена; проверьте подключение и передайте файл сеанса.");
                    return 0;
                }finally{ClearPrompt();}
            }
        }
    }
}
