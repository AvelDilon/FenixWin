using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace Fenix52
{
    // Independently implemented from the ROM TX loop, not from XR25 source.
    // A frame is published only at the FOLLOWING FF00 boundary: length alone
    // cannot detect extra bytes. There is no checksum in this candidate format.
    public sealed class LiveFrameParser
    {
        public const int PayloadSize=92;
        private readonly byte[] buffer=new byte[PayloadSize];
        private int length;
        private bool collecting, escape;
        public long Frames, Rejected, DiscardedBytes;
        public int Consecutive { get; private set; }
        public bool Pending { get { return collecting && (length>0 || escape); } }
        public void ResetContinuity() { collecting=false;escape=false;length=0;Consecutive=0; }
        public List<byte[]> Feed(byte[] data,int count)
        {
            if(data==null||count<0||count>data.Length)throw new ArgumentOutOfRangeException("count");
            var frames=new List<byte[]>();
            for(int i=0;i<count;i++) {
                byte value=data[i];
                if(escape) {
                    escape=false;
                    if(value==0) {
                        if(collecting) {
                            if(length==PayloadSize) { frames.Add((byte[])buffer.Clone());Frames++;Consecutive++; }
                            else { Rejected++;Consecutive=0; }
                        }
                        collecting=true;length=0;continue;
                    }
                    if(value!=255) { if(collecting)Rejected++;DiscardedBytes+=2;collecting=false;length=0;Consecutive=0;continue; }
                } else if(value==255) { escape=true;continue; }
                if(!collecting) { DiscardedBytes++;continue; }
                if(length==PayloadSize) { Rejected++;Consecutive=0;collecting=false;length=0;DiscardedBytes++;continue; }
                buffer[length++]=value;
            }
            return frames;
        }
    }

    public static class LiveFields
    {
        public static readonly int[] Indices={28,29,30,31,32,33,37,38,39};
        public static readonly string[] Names={"Давление впуска","Питание","Температура ОЖ","Температура воздуха","Дроссель","Лямбда","Температура ЭБУ","Обороты","Скорость"};
        public static string Describe(byte[] payload,bool profile407)
        {
            return Describe(payload,profile407,false);
        }
        public static string Describe(byte[] payload,bool profile407,bool details)
        {
            LiveProfile407.Validate(payload);
            var b=new StringBuilder();
            if(profile407) { b.Append(LiveByteProfile.DescribeStates(payload));b.AppendLine();b.Append(LiveEngineering.Describe(payload)); }
            else b.AppendLine("Профиль неизвестен. Только исходные байты.");
            if(profile407) { b.AppendLine();b.Append(LiveByteProfile.Describe(payload));b.AppendLine();b.Append(LiveProfile407.StateText(payload)); }
            b.AppendLine();b.AppendLine("RAW / все 92 байта");
            b.AppendLine(BitConverter.ToString(payload).Replace('-',' '));
            if(profile407&&details) { b.AppendLine();b.Append(LiveProfile407.EvidenceText(payload)); }
            return b.ToString();
        }
        // Exact documented relation, not an assertion of the ECU clock.
        public static double BaudFromPact(uint definition,double tickMicroseconds)
        {
            if(tickMicroseconds<=0||Double.IsNaN(tickMicroseconds)||Double.IsInfinity(tickMicroseconds))throw new ArgumentOutOfRangeException("tickMicroseconds");
            if((definition&0x10001)!=0x10000||(definition&0x60000)==0)throw new ArgumentException("Not a selected SCI timer definition.");
            uint radical=(definition>>23)&511, extra=(definition>>20)&7;
            uint maximum=(definition&0x80000)!=0?(extra<<13)|(radical<<4):(radical<<4)|(extra<<1);
            return 1000000.0/(4*(maximum+2)*tickMicroseconds);
        }
    }

    public interface IUart : IDisposable
    {
        int Read(byte[] buffer);
        void Write(byte[] data);
    }
    public sealed class LiveSnapshot
    {
        public string Stage;
        public byte[] Payload;
        public long Bytes, Frames, Rejected, Noise;
        public int Requests, Consecutive;
        public double AgeMs;
        public bool Current;
    }
    public sealed class LiveSession
    {
        public volatile bool Cancel;
        private int requestPending;
        private readonly IClock clock;
        public readonly LiveFrameParser Parser=new LiveFrameParser();
        public Action<LiveSnapshot> Changed;
        public long Bytes;
        public int Requests;
        public string LastStage="LIVE-OPEN";
        public LiveSession(IClock clock) { this.clock=clock; }
        public void RequestEntry() { Interlocked.Exchange(ref requestPending,1); }
        private void CheckCancel() { if(Cancel)throw new OperationCanceledException("Приём остановлен пользователем."); }
        public void Run(IUart uart,TextWriter log,uint baud,bool allowEntry)
        {
            // Caller owns UART and log, including disposal on errors.
            if(baud<300||baud>115200)throw new ArgumentOutOfRangeException("baud");
            log.WriteLine("# FENIX52 UART schema=1; source=hardware; app="+WorkflowReport.Version+"; baud_requested="+baud+"; format=8N1; handshake=manual-single; checksum=none; hardware_profile_unverified=true");
            log.WriteLine("# capture_start_utc="+DateTime.UtcNow.ToString("o"));
            log.WriteLine("# "+LiveEngineering.Metadata());
            log.WriteLine("time_ms,direction,hex");log.Flush();
            byte[] buffer=new byte[4096],last=null;double start=clock.Milliseconds,lastFrame=-1,lastNotice=-1000;long previousLineStatus=-1;
            double staleMs=Math.Max(3000,3*186*10000.0/baud);
            while(true) {
                CheckCancel();double now=clock.Milliseconds-start;
                if(Interlocked.Exchange(ref requestPending,0)!=0) {
                    if(!allowEntry)throw new InvalidOperationException("Передача 0F55 не разрешена для этой сессии.");
                    if(Parser.Consecutive>=2&&lastFrame>=0&&now-lastFrame<staleMs)throw new InvalidOperationException("Поток уже получен; повторный запрос не нужен.");
                    byte[] request={0x0f,0x55};
                    // Persist intent before I/O so partial/failed writes remain traceable.
                    log.WriteLine(now.ToString("F3",CultureInfo.InvariantCulture)+",TX_ATTEMPT,0F 55");log.Flush();
                    CheckCancel();uart.Write(request);Requests++;
                    log.WriteLine((clock.Milliseconds-start).ToString("F3",CultureInfo.InvariantCulture)+",TX_OK,0F 55");log.Flush();
                }
                int count=uart.Read(buffer);now=clock.Milliseconds-start;
                if(count<0||count>buffer.Length)throw new IOException("UART вернул недопустимую длину.");
                // A long silence breaks continuity even when the next read is valid.
                if(lastFrame>=0&&now-lastFrame>=staleMs) { Parser.ResetContinuity();lastFrame=-1;last=null; }
                var detailed=uart as IUartStatus;
                if(detailed!=null&&previousLineStatus!=detailed.LineStatus) { previousLineStatus=detailed.LineStatus;log.WriteLine("# LINE_STATUS time_ms="+now.ToString("F3",CultureInfo.InvariantCulture)+"; status=0x"+detailed.LineStatus.ToString("X4"));log.Flush(); }
                bool lineError=detailed!=null&&((detailed.LineStatus&0x1e00)!=0||detailed.ReadStatus!=0);
                if(lineError) { log.WriteLine("# LINE_ERROR time_ms="+now.ToString("F3",CultureInfo.InvariantCulture)+"; status=0x"+detailed.LineStatus.ToString("X4"));log.Flush();Parser.ResetContinuity();last=null;lastFrame=-1; }
                if(count>0) {
                    Bytes+=count;
                    log.WriteLine(now.ToString("F3",CultureInfo.InvariantCulture)+(lineError?",RX_UNTRUSTED,":",RX,")+BitConverter.ToString(buffer,0,count).Replace('-',' '));log.Flush();
                    var frames=lineError?new List<byte[]>():Parser.Feed(buffer,count);
                    if(frames.Count>0) { last=frames[frames.Count-1];lastFrame=now; }
                }
                if(detailed!=null&&detailed.ReadStatus!=0) { log.WriteLine("# READ_ERROR status="+detailed.ReadStatus);log.Flush();Native.Check(detailed.ReadStatus,"UART read"); }
                CheckCancel();
                bool current=last!=null&&Parser.Consecutive>=2;
                string stage=lineError?"LIVE-LINE-ERROR":current?"LIVE-STREAM":Parser.Frames>0&&last==null?"LIVE-STALE":Parser.Rejected>0?"LIVE-FRAMING":Bytes>0?"LIVE-SYNC":"LIVE-WAIT";
                if(stage!=LastStage||now-lastNotice>=500) {
                    LastStage=stage;lastNotice=now;
                    if(Changed!=null)Changed(new LiveSnapshot { Stage=stage,Payload=current?(byte[])last.Clone():null,Bytes=Bytes,Frames=Parser.Frames,Rejected=Parser.Rejected,Noise=Parser.DiscardedBytes,Requests=Requests,Consecutive=Parser.Consecutive,AgeMs=lastFrame<0?-1:now-lastFrame,Current=current });
                }
                if(Bytes==0&&now>=180000)throw new TimeoutException("За 180 секунд не принято ни одного байта. Проверьте скорость, линию и момент включения зажигания.");
                clock.Sleep(10);
            }
        }
    }
}
