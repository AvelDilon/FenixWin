using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Fenix52
{
    public interface ID3Wire : IUart, IUartStatus
    {
        void SetRate(uint baud);
        void SetBreak(bool active);
    }
    public static class D3Protocol
    {
        public static string Hex(byte[] b) { return BitConverter.ToString(b).Replace('-',' '); }
        public static void Module(byte address) { if(address!=1&&address!=0x58)throw new ArgumentException("Разрешены только ABS 01 и SRS 58."); }
        public static byte WakeByte(byte address)
        {
            Module(address);int ones=0;for(int bit=0;bit<7;bit++)ones+=(address>>bit)&1;
            return (byte)(address|((ones%2==0)?128:0));
        }
        public static byte[] Request(byte address,params byte[] payload)
        {
            Module(address);
            bool allowed=(payload.Length==1&&payload[0]==0xa0)||
                (payload.Length==2&&payload[0]==0xb9&&payload[1]==0xf0)||
                (payload.Length==2&&payload[0]==0xaf&&payload[1]==1)||
                (payload.Length==2&&payload[0]==0xae&&(payload[1]==1||(address==1&&payload[1]==3)));
            if(!allowed)throw new InvalidOperationException("Команда не входит в список чтения или стирания ошибок ABS/SRS.");
            var frame=new byte[payload.Length+4];frame[0]=(byte)(0x81+payload.Length);frame[1]=address;frame[2]=0x13;
            Array.Copy(payload,0,frame,3,payload.Length);int sum=0;for(int i=0;i<frame.Length-1;i++)sum+=frame[i];frame[frame.Length-1]=(byte)(sum&255);return frame;
        }
        public static byte[] Reply(byte[] frame,byte ecu)
        {
            Module(ecu);
            if(frame.Length<5||(frame[0]&0xc0)!=0x80||(frame[0]&63)<2||frame.Length!=(frame[0]&63)+3)throw new InvalidDataException("D3: неверная длина/заголовок ответа.");
            int sum=0;for(int i=0;i<frame.Length-1;i++)sum+=frame[i];if((sum&255)!=frame[frame.Length-1])throw new InvalidDataException("D3: неверная контрольная сумма.");
            if(frame[1]!=0x13||frame[2]!=ecu)throw new InvalidDataException("D3: неверный адрес отправителя/получателя; это не ответ выбранного блока.");
            var data=new byte[frame.Length-4];Array.Copy(frame,3,data,0,data.Length);return data;
        }
        public static string Identification(byte[] payload)
        {
            if(payload.Length!=17||payload[0]!=0xf9||payload[1]!=0xf0||payload[2]!=0)
                return "Идентификатор: формат пока не распознан. HEX: "+Hex(payload);
            return "Номер оборудования: "+Bcd(payload,3)+" / ревизия "+Revision(payload,7)+
                "\r\nНомер ПО: "+Bcd(payload,10)+" / ревизия "+Revision(payload,14)+"\r\nID HEX: "+Hex(payload);
        }
        private static string Bcd(byte[] b,int p)
        {
            var s=new StringBuilder();for(int i=p;i<p+4;i++){if((b[i]>>4)>9||(b[i]&15)>9)return "не BCD (см. HEX)";s.Append(b[i].ToString("X2"));}
            string v=s.ToString().TrimStart('0');return v.Length==0?"0":v;
        }
        private static string Revision(byte[] b,int p) { for(int i=p;i<p+3;i++)if(b[i]<32||b[i]>126)return "не ASCII";return Encoding.ASCII.GetString(b,p,3).Trim(); }
    }
    public sealed class D3Result
    {
        public byte Module;
        public bool Handshake,Completed,CloseConfirmed;
        public int Requests,Replies,NegativeResponses,CodeReplies;
        public double? SrsRereadDelayMs;
        public long RxBytes,TxBytes;
        public string Stage="D3-OPEN",Id="Идентификация ещё не получена",Failure="",CleanupError="";
        public DtcEraseResult Erase;
        public readonly List<string> Findings=new List<string>();
        public string Text()
        {
            var b=new StringBuilder((Module==1?"ABS":"SRS")+" · "+Stage+"\r\n");b.AppendLine(Id);b.AppendLine();
            foreach(string x in Findings)b.AppendLine(x);
            if(SrsRereadDelayMs.HasValue)b.AppendLine("От ответа на AF 01 до контрольного AE 01: "+SrsRereadDelayMs.Value.ToString("F1",CultureInfo.InvariantCulture)+" мс");
            if(Erase!=null)b.AppendLine("\r\n"+Erase.Text());
            b.AppendLine("\r\nЗапросов: "+Requests+"; ответов: "+Replies+"; отрицательных: "+NegativeResponses+"; списков кодов: "+CodeReplies);
            b.AppendLine("RX: "+RxBytes+" байт; TX: "+TxBytes+" байт; связь D3: "+Handshake+"; цикл завершён: "+Completed+"; A0 подтверждён: "+CloseConfirmed);
            if(Failure.Length>0)b.AppendLine("\r\nОшибка: "+Failure);if(CleanupError.Length>0)b.AppendLine("Завершение связи: "+CleanupError);
            b.AppendLine("Таблицы кодов предварительные: ABS 850 / SRS AB6.2; соответствие установленному блоку не подтверждено.");return b.ToString();
        }
    }
    public sealed class D3Session
    {
        public volatile bool Cancel;
        public Action<string,string> Changed;
        public readonly D3Result Result=new D3Result();
        private readonly IClock clock;
        private const int SrsMinimumDelayMs=10000;
        private double? srsEraseReplyTime;
        private readonly Queue<byte> received=new Queue<byte>();
        private readonly byte[] buffer=new byte[4096];
        private ID3Wire wire;private TextWriter log;private double origin;private bool boundary,closing;
        public D3Session(IClock clock) { this.clock=clock; }
        private double Now {get{return clock.Milliseconds-origin;}}
        private void Event(string code,string detail)
        {
            log.WriteLine("# "+Now.ToString("F3",CultureInfo.InvariantCulture)+" "+code+" "+detail.Replace("\r"," ").Replace("\n"," "));log.Flush();
        }
        private void Stage(string code,string detail) { Result.Stage=code;Event(code,detail);if(Changed!=null)Changed(code,detail); }
        private void CheckCancel() { if(Cancel&&!closing)throw new OperationCanceledException("Опрос остановлен пользователем."); }
        private void Wait(double milliseconds)
        {
            double until=clock.Milliseconds+milliseconds;while(clock.Milliseconds<until){CheckCancel();clock.Sleep((int)Math.Min(5,Math.Max(1,until-clock.Milliseconds)));}
        }
        private int Pump(bool duringInit)
        {
            int n=wire.Read(buffer);if(n<0||n>buffer.Length)throw new IOException("D3: недопустимая длина чтения.");
            bool error=wire.ReadStatus!=0||(wire.LineStatus&0x1e00)!=0;
            if(n>0){Result.RxBytes+=n;log.WriteLine(Now.ToString("F3",CultureInfo.InvariantCulture)+","+(duringInit?"RX_INIT":error?"RX_UNTRUSTED":"RX")+","+BitConverter.ToString(buffer,0,n).Replace('-',' '));log.Flush();}
            if(error)Event("UART-STATUS","line=0x"+wire.LineStatus.ToString("X4")+"; read="+wire.ReadStatus+"; init="+duringInit);
            if(wire.ReadStatus!=0||(!duringInit&&error))throw new IOException("D3: ошибка UART; полученные байты сохранены, разбор остановлен.");
            for(int i=0;i<n;i++)received.Enqueue(buffer[i]);if(received.Count>8192)throw new IOException("D3: превышен буфер приёма.");return n;
        }
        private byte ReadByte(double deadline,bool duringInit)
        {
            while(received.Count==0){CheckCancel();if(clock.Milliseconds>=deadline)throw new TimeoutException("D3: таймаут на этапе "+Result.Stage);if(Pump(duringInit)==0)clock.Sleep(1);}
            CheckCancel();return received.Dequeue();
        }
        private void Send(byte[] bytes)
        {
            CheckCancel();log.WriteLine(Now.ToString("F3",CultureInfo.InvariantCulture)+",TX_ATTEMPT,"+D3Protocol.Hex(bytes));log.Flush();
            wire.Write(bytes);Result.TxBytes+=bytes.Length;log.WriteLine(Now.ToString("F3",CultureInfo.InvariantCulture)+",TX_OK,"+D3Protocol.Hex(bytes));log.Flush();
        }
        private void SendFrame(byte[] frame)
        {
            // Queue a complete intent before starting. No disk I/O or logging between bytes.
            Event("TX-FRAME-INTENT",D3Protocol.Hex(frame));
            var starts=new double[frame.Length];var ends=new double[frame.Length];
            int attempted=0,completed=0;double previousStart=-1,previousEnd=-1;
            Exception failure=null;
            try{
                for(int i=0;i<frame.Length;i++){
                    if(previousEnd>=0){
                        double due=previousEnd+5;var precise=clock as IDeadlineClock;
                        if(precise!=null)precise.WaitUntil(due);
                        else while(clock.Milliseconds<due){CheckCancel();clock.Sleep(1);}
                    }
                    CheckCancel();double begin=clock.Milliseconds;
                    if(previousStart>=0&&begin-previousStart>25)
                        throw new IOException("D3: интервал между началами отправки байтов "+(begin-previousStart).ToString("F3",CultureInfo.InvariantCulture)+" мс превышает 25 мс. Кадр прерван.");
                    starts[i]=begin-origin;attempted++;
                    wire.Write(new byte[]{frame[i]});Result.TxBytes++;completed++;
                    previousStart=begin;previousEnd=clock.Milliseconds;ends[i]=previousEnd-origin;
                }
            }catch(Exception e){failure=e;throw;}
            finally{
                double min=Double.MaxValue,max=0;
                for(int i=0;i<attempted;i++){
                    log.WriteLine(starts[i].ToString("F3",CultureInfo.InvariantCulture)+",TX_ATTEMPT,"+frame[i].ToString("X2"));
                    if(i<completed)log.WriteLine(ends[i].ToString("F3",CultureInfo.InvariantCulture)+",TX_OK,"+frame[i].ToString("X2"));
                    if(i>0){double gap=starts[i]-starts[i-1];min=Math.Min(min,gap);max=Math.Max(max,gap);}
                }
                Event("TX-TIMING","host_timestamps=true; physical_timing_measured=false; target_gap_after_write_ms=5; start_interval_min_ms="+(attempted>1?min:0).ToString("F3",CultureInfo.InvariantCulture)+"; start_interval_max_ms="+max.ToString("F3",CultureInfo.InvariantCulture)+"; completed="+completed+"/"+frame.Length);
                if(failure!=null)Event("TX-ABORT",failure.ToString());
                log.Flush();
            }
        }
        private void ExpectEcho(byte[] expected,double timeout)
        {
            double deadline=clock.Milliseconds+timeout;foreach(byte b in expected)if(ReadByte(deadline,false)!=b)throw new InvalidDataException("D3: эхо кабеля не совпало с отправкой.");
            Event("ECHO-OK",D3Protocol.Hex(expected));
        }
        private void SlowInit(byte address)
        {
            Stage("D3-WAKE","5 бод; адрес "+address.ToString("X2")+"; 200 мс/бит");
            wire.SetRate(10400);Event("BAUD","10400 8N1 before slow init; keep receive buffer after stop bit");
            // Drains and records old echo before wake-up. Never purges possible keyword bytes.
            double drainDeadline=Now+4000;
            while(Pump(true)>0) {received.Clear();CheckCancel();if(Now>drainDeadline)throw new IOException("Линия непрерывно занята перед инициализацией.");}received.Clear();
            byte wake=D3Protocol.WakeByte(address);double beginning=clock.Milliseconds;bool? previous=null;
            try {
                for(int slot=0;slot<10;slot++) {
                    CheckCancel();double due=beginning+slot*200;double late=clock.Milliseconds-due;
                    if(late>25)throw new IOException("5-baud init: задержка Windows "+late.ToString("F1",CultureInfo.InvariantCulture)+" мс; остановка.");
                    bool high=slot==9||(slot>0&&((wake>>(slot-1))&1)!=0);
                    if(previous!=high){wire.SetBreak(!high);previous=high;}
                    Event("INIT-BIT","slot="+slot+"; high="+high+"; late_ms="+late.ToString("F3",CultureInfo.InvariantCulture));
                    double until=beginning+(slot+1)*200;while(clock.Milliseconds<until){CheckCancel();clock.Sleep((int)Math.Min(5,Math.Max(1,until-clock.Milliseconds)));}
                }
                if(clock.Milliseconds-beginning>2025)throw new IOException("5-baud init: нарушена длительность стопового бита.");
            }finally { wire.SetBreak(false); }
            Stage("D3-KEYS","Ожидаю 55 D3 B0");double end=clock.Milliseconds+1500;int skipped=0;
            while(ReadByte(end,true)!=0x55){if(++skipped>64)throw new InvalidDataException("D3: нет синхронизации в 64 принятых байтах.");}
            if(ReadByte(Math.Min(end,clock.Milliseconds+300),true)!=0xd3||ReadByte(Math.Min(end,clock.Milliseconds+300),true)!=0xb0)
                throw new InvalidDataException("Ответ не содержит ключи D3 B0. Запросы блоку не отправлены.");
            Event("KEYS-OK","55 D3 B0; ignored_init_bytes="+skipped);Wait(30);Send(new byte[]{0x4f});
            double ackDeadline=clock.Milliseconds+170;ExpectEcho(new byte[]{0x4f},170);
            if(ReadByte(ackDeadline,false)!=(byte)(wake^255))throw new InvalidDataException("D3: неверное подтверждение адреса после ключей.");
            Result.Handshake=true;boundary=true;Stage("D3-LINK","Связь D3 установлена с "+(address==1?"ABS":"SRS"));
        }
        private byte[] ReadFrame(double end)
        {
            byte first=ReadByte(end,false);if((first&0xc0)!=0x80||(first&63)<2)throw new InvalidDataException("D3: неверный первый байт кадра.");
            var frame=new byte[(first&63)+3];frame[0]=first;
            for(int i=1;i<frame.Length;i++)frame[i]=ReadByte(Math.Min(end,clock.Milliseconds+200),false);
            Event("FRAME",D3Protocol.Hex(frame));return frame;
        }
        private byte[] Exchange(byte[] request)
        {
            byte[] frame=D3Protocol.Request(Result.Module,request);CheckCancel();Wait(request[0]==0xb9?650:50);
            if(received.Count>0||Pump(false)>0)throw new InvalidDataException("D3: неожиданные байты перед новым запросом; они записаны в лог.");
            if(srsEraseReplyTime.HasValue&&request[0]==0xae){
                double elapsed=Now-srsEraseReplyTime.Value;
                if(elapsed<SrsMinimumDelayMs)throw new InvalidOperationException("Слишком раннее контрольное чтение SRS.");
                Result.SrsRereadDelayMs=elapsed;
                Event("SRS-RECHECK","elapsed_ms="+elapsed.ToString("F3",CultureInfo.InvariantCulture)+"; minimum_ms="+SrsMinimumDelayMs);
            }
            boundary=false;Result.Requests++;Event("REQUEST",D3Protocol.Hex(request));
            if(request[0]==0xaf){if(Result.Erase==null||!Result.Erase.BeforeRead||Result.Erase.Attempted)throw new InvalidOperationException("Стирание разрешено один раз после чтения исходных ошибок.");Result.Erase.Attempted=true;}
            SendFrame(frame);
            ExpectEcho(frame,300);double end=clock.Milliseconds+(closing?700:5000);bool pending=false;
            while(true) {
                byte[] raw=ReadFrame(pending?end:Math.Min(end,clock.Milliseconds+1000));byte[] data=D3Protocol.Reply(raw,Result.Module);
                if(data[0]==0x7e) {
                    if(data.Length<3||data[1]!=request[0])throw new InvalidDataException("D3: промежуточный ответ не соответствует запросу.");
                    pending=true;Event("PENDING",D3Protocol.Hex(data));if(clock.Milliseconds>=end)throw new TimeoutException("D3: блок не завершил ответ за 5 секунд.");continue;
                }
                if(data[0]==0x7f) { if(data.Length<3||data[1]!=request[0])throw new InvalidDataException("D3: отрицательный ответ не соответствует запросу."); }
                else if(data[0]!=(byte)(request[0]+0x40)||(request.Length>1&&(data.Length<2||data[1]!=request[1])))throw new InvalidDataException("D3: ответ на другую команду.");
                Result.Replies++;boundary=true;return data;
            }
        }
        private bool Negative(byte[] data,string operation)
        {
            if(data[0]!=0x7f)return false;Result.NegativeResponses++;Result.Findings.Add(operation+": блок отклонил запрос ("+D3Protocol.Hex(data)+"). Это не отсутствие ошибок.");return true;
        }
        private bool ReadCodes(string phase,List<string> codes)
        {
            bool primary=false;
            foreach(byte page in Result.Module==1?new byte[]{1,3}:new byte[]{1}) {
                Stage("D3-DTC",phase+": читаю ошибки / AE "+page.ToString("X2"));
                byte[] data=Exchange(new byte[]{0xae,page});
                if(Negative(data,phase+" AE "+page.ToString("X2")))continue;
                Result.CodeReplies++;
                if(page==1){
                    primary=true;
                    for(int i=2;i<data.Length;i++){int? code=D3Offline.Code(Result.Module,data[i]);codes.Add(data[i].ToString("X2")+" → "+(code.HasValue?code.Value.ToString():"неизвестный код/значение"));}
                    string answer=phase+" AE 01: "+(codes.Count==0?"ответ получен, кодов в нём нет":String.Join(", ",codes));
                    Result.Findings.Add(answer);Event("DTC-RESULT",answer);
                }else{
                    // AE03 structure in this ABS is not fully decoded. Preserve, never infer faults/clear from it.
                    string answer=phase+" AE 03 (дополнительные данные): "+D3Protocol.Hex(data);
                    Result.Findings.Add(answer);Event("DTC-EXTRA",answer);
                }
            }
            return primary;
        }
        private void EndLink()
        {
            closing=true;
            try {
                Stage("D3-END","Завершаю сеанс блока");
                byte[] end=Exchange(new byte[]{0xa0});
                Result.CloseConfirmed=end.Length==1&&end[0]==0xe0;
                if(!Result.CloseConfirmed)Result.CleanupError="A0 не подтверждён: "+D3Protocol.Hex(end);
            }finally{boundary=false;closing=false;}
        }
        private void PrepareSrsReread(byte[] firstId)
        {
            // Volvo V70 MY1998 SRS-232: allow at least 10 s after the final AF reply.
            // End D3 normally rather than depending on an undocumented idle timeout.
            EndLink();
            if(!Result.CloseConfirmed)throw new IOException("SRS не подтвердил завершение связи. Выполните отдельное чтение.");
            CheckCancel();
            Stage("D3-CLEAR-WAIT","Через 10 с подключусь к SRS для проверки. Оставьте зажигание II.");
            Wait(SrsMinimumDelayMs);
            CheckCancel();
            Result.CloseConfirmed=false;
            Stage("D3-RECONNECT","Повторное подключение к SRS для чтения ошибок");
            SlowInit(Result.Module);
            Stage("D3-ID","Проверяю идентификатор SRS");
            byte[] secondId=Exchange(new byte[]{0xb9,0xf0});
            if(Negative(secondId,"Повторная идентификация")||firstId[0]!=0xf9||
               D3Protocol.Hex(firstId)!=D3Protocol.Hex(secondId))
                throw new InvalidDataException("Не удалось подтвердить тот же блок SRS. Выполните отдельное чтение.");
        }
        public void Run(ID3Wire connection,TextWriter journal,byte module,bool erase=false)
        {
            D3Protocol.Module(module);wire=connection;log=journal;origin=clock.Milliseconds;Result.Module=module;
            Result.Erase=erase?new DtcEraseResult{Module=module==1?"ABS":"SRS"}:null;
            log.WriteLine("# FENIX52 D3 schema=1; app="+WorkflowReport.Version+"; module="+module.ToString("X2")+"; baud=10400; DLC_pin=7; capture_start_utc="+DateTime.UtcNow.ToString("o"));log.WriteLine("time_ms,direction,hex");log.Flush();
            try {
                CheckCancel();Stage("D3-ECHO","Проверка эха KKL");wire.SetRate(9600);Send(new byte[]{0x55});ExpectEcho(new byte[]{0x55},100);Wait(500);SlowInit(module);
                Stage("D3-ID","Читаю идентификатор блока");byte[] id=Exchange(new byte[]{0xb9,0xf0});if(!Negative(id,"Идентификация"))Result.Id=D3Protocol.Identification(id);
                if(!erase)ReadCodes("Чтение",new List<string>());
                else {
                    var result=Result.Erase;
                    result.BeforeRead=ReadCodes("До стирания",result.Before);
                    Stage("D3-CLEAR-BEFORE",result.Text());
                    if(!result.BeforeRead)throw new IOException("Исходный список ошибок не получен: стирание не отправлено.");
                    log.Flush();var evidence=EvidenceSession.Active;if(evidence!=null)evidence.Flush();
                    Stage("D3-CLEAR-SEND","Стираю ошибки "+result.Module+" / AF 01");
                    byte[] reply=Exchange(new byte[]{0xaf,1});
                    if(module==0x58)srsEraseReplyTime=Now;
                    result.Rejected=Negative(reply,"Стирание AF 01");
                    result.CommandCompleted=!result.Rejected&&reply.Length==2&&reply[0]==0xef&&reply[1]==1;
                    Stage("D3-CLEAR-REPLY","Ответ на стирание: "+D3Protocol.Hex(reply));
                    // Reread even after an explicit refusal; never retry AF01 automatically.
                    if(module==0x58)PrepareSrsReread(id);
                    else Wait(500);
                    result.AfterRead=ReadCodes(result.Rejected?"После отказа":"После стирания",result.After);
                    result.NoCodesAfter=result.AfterRead&&result.After.Count==0;
                    Stage(result.StatusCode,result.Text());
                }
                Result.Completed=true;
            }catch(Exception e) { Result.Failure=e.ToString();Event("D3-ERROR",Result.Failure);throw; }
            finally {
                try {
                if(Result.Handshake&&boundary) {
                    try { EndLink(); }
                    catch(Exception e){Result.CleanupError=e.ToString();Event("D3-END-ERROR",e.ToString());}
                } else if(!Result.CloseConfirmed)Event("D3-END-SKIPPED","No valid session boundary; release line and close USB, no extra frame");
                } finally {
                    // Release must run even if recording the cleanup error also fails.
                    try { wire.SetBreak(false); }catch(Exception e){Result.CleanupError+="\r\nRelease: "+e;try{Event("D3-RELEASE-ERROR",e.ToString());}catch{}}
                }
                string last=Result.Failure.Length>0?(Cancel?"D3-STOPPED":"D3-ERROR"):Result.Erase!=null?Result.Erase.StatusCode:Result.NegativeResponses>0||Result.CleanupError.Length>0?"D3-PARTIAL":"D3-DONE";
                Stage(last,Result.Text());
            }
        }
    }
}
