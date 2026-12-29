using System;
using System.IO;

namespace Fenix52
{
    // UART is deliberately separate from the 500 ms blink/bit-bang transport.
    public interface IUartStatus { uint LineStatus { get; } uint ReadStatus { get; } }
    public sealed class FtdiUart : IUart, IUartStatus, ID3Wire
    {
        private IntPtr handle;
        public uint LineStatus { get; private set; }
        public uint ReadStatus { get; private set; }
        private static void Check(uint status,string operation)
        {
            if(EvidenceSession.Active!=null)EvidenceSession.Active.Event("UART-CONFIG",operation+" -> "+DeviceReport.Status(status));
            Native.Check(status,operation);
        }
        public FtdiUart(Device device,uint baud)
        {
            if(device==null||!device.SupportsReader)throw new InvalidOperationException("Требуется свободный FT232R с уникальным серийным номером.");
            if(baud<300||baud>115200)throw new ArgumentOutOfRangeException("baud");
            DeviceReport.RequireUniqueSerial(FtdiLine.Enumerate(),device.Serial);
            try {
                Check(Native.FT_OpenEx(device.Serial,1,out handle),"UART FT_OpenEx");
                Check(Native.FT_SetBitMode(handle,0,0),"UART reset bit mode");
                Check(Native.FT_SetTimeouts(handle,100,100),"UART timeouts");
                Check(Native.FT_SetDataCharacteristics(handle,8,0,0),"UART 8N1");
                Check(Native.FT_SetBreakOff(handle),"UART clear BREAK");
                Check(Native.FT_SetChars(handle,0,0,0,0),"UART disable special character substitution");
                Check(Native.FT_SetFlowControl(handle,0,0,0),"UART no flow control");
                Check(Native.FT_ClrDtr(handle),"UART clear DTR");
                Check(Native.FT_ClrRts(handle),"UART clear RTS");
                Check(Native.FT_SetBaudRate(handle,baud),"UART baud_requested="+baud);
                Check(Native.FT_SetLatencyTimer(handle,2),"UART latency=2ms");
                Check(Native.FT_Purge(handle,3),"UART purge before session");
            }catch { if(handle!=IntPtr.Zero) { Native.FT_Close(handle);handle=IntPtr.Zero; }throw; }
        }
        public int Read(byte[] buffer)
        {
            uint status;Native.Check(Native.FT_GetModemStatus(handle,out status),"UART line status");
            LineStatus=status;ReadStatus=0;
            uint queued,n;Native.Check(Native.FT_GetQueueStatus(handle,out queued),"UART queue");
            if(queued==0)return 0;
            uint wanted=Math.Min(queued,(uint)buffer.Length);
            ReadStatus=Native.FT_Read(handle,buffer,wanted,out n);
            if(n>wanted)throw new IOException("UART read length exceeds buffer.");return (int)n;
        }
        public void Write(byte[] data)
        {
            uint n;uint status=Native.FT_Write(handle,data,(uint)data.Length,out n);
            Native.Check(status,"UART write; bytes_written="+n+"; requested="+data.Length);
            if(n!=data.Length)throw new IOException("UART: неполная передача: "+n+"/"+data.Length+". Автоповтора нет.");
        }
        public void SetRate(uint baud) { if(baud!=9600&&baud!=10400)throw new ArgumentOutOfRangeException("baud");Check(Native.FT_SetBaudRate(handle,baud),"D3 baud="+baud); }
        public void SetBreak(bool active) { Check(active?Native.FT_SetBreakOn(handle):Native.FT_SetBreakOff(handle),"D3 BREAK="+active); }
        public void Dispose()
        {
            if(handle==IntPtr.Zero)return;
            IntPtr h=handle;handle=IntPtr.Zero;
            uint release=Native.FT_SetBreakOff(h);
            uint closed=Native.FT_Close(h); // release resources before any logging can fail
            if(release!=0&&EvidenceSession.Active!=null)EvidenceSession.Active.Event("UART-RELEASE-ERROR",DeviceReport.Status(release));
            Check(closed,"UART close");
        }
    }
}
