using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Fenix52
{
    // Win32 D2XX API. No EEPROM writes, driver installation, erase or actuator commands.
    // FTDI FT232R only. Bundled native DLL must match the process architecture.
    internal static class Native
    {
        [DllImport("ftd2xx.dll")] internal static extern uint FT_CreateDeviceInfoList(out uint count);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_GetLibraryVersion(out uint version);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_GetDriverVersion(IntPtr h, out uint version);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_GetComPortNumber(IntPtr h, out int port);
        [DllImport("ftd2xx.dll", CharSet=CharSet.Ansi)] internal static extern uint FT_GetDeviceInfoDetail(uint i, out uint flags, out uint type, out uint id, out uint loc, StringBuilder serial, StringBuilder description, out IntPtr handle);
        [DllImport("ftd2xx.dll", CharSet=CharSet.Ansi)] internal static extern uint FT_OpenEx(string serial, uint flags, out IntPtr handle);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_Close(IntPtr h);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_SetBitMode(IntPtr h, byte mask, byte mode);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_GetBitMode(IntPtr h, out byte state);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_SetBaudRate(IntPtr h, uint baud);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_SetTimeouts(IntPtr h, uint read, uint write);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_Write(IntPtr h, byte[] data, uint length, out uint written);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_Read(IntPtr h, byte[] data, uint length, out uint read);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_GetQueueStatus(IntPtr h, out uint count);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_SetDataCharacteristics(IntPtr h, byte bits, byte stop, byte parity);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_SetFlowControl(IntPtr h, ushort flow, byte xon, byte xoff);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_SetLatencyTimer(IntPtr h, byte latency);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_ClrDtr(IntPtr h);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_ClrRts(IntPtr h);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_Purge(IntPtr h, uint mask);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_SetBreakOff(IntPtr h);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_SetBreakOn(IntPtr h);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_SetChars(IntPtr h, byte eventChar, byte eventEnabled, byte errorChar, byte errorEnabled);
        [DllImport("ftd2xx.dll")] internal static extern uint FT_GetModemStatus(IntPtr h, out uint status);
        internal static void Check(uint status,string operation="D2XX") { if (status != 0) { if(EvidenceSession.Active!=null)EvidenceSession.Active.Event("D2XX-ERROR",operation+": "+DeviceReport.Status(status));throw new InvalidOperationException(operation+": " + DeviceReport.Status(status)); } }
    }

    public sealed class Device
    {
        public string Serial, Description;
        public uint Type, Flags, Id, Location;
        public bool SupportsReader { get { return Type==5 && !String.IsNullOrEmpty(Serial) && (Flags&1)==0; } }
        public override string ToString() { return Description + " / " + Serial + " / " + DeviceReport.TypeName(Type); }
    }

    public interface IDiagnosticLine : IDisposable
    {
        void SetLow(bool low);
        bool ReadHigh();
    }
    public sealed class FtdiLine : IDiagnosticLine
    {
        private IntPtr handle;
        public static Device[] Enumerate()
        {
            uint n; Native.Check(Native.FT_CreateDeviceInfoList(out n),"FT_CreateDeviceInfoList");
            var devices = new List<Device>();
            for (uint i=0; i<n; i++) {
                uint f,t,id,loc; IntPtr h;
                var s=new StringBuilder(64); var d=new StringBuilder(128);
                Native.Check(Native.FT_GetDeviceInfoDetail(i,out f,out t,out id,out loc,s,d,out h),"FT_GetDeviceInfoDetail index="+i);
                devices.Add(new Device { Serial=s.ToString(),Description=d.ToString(),Type=t,Flags=f,Id=id,Location=loc });
            }
            return devices.ToArray();
        }
        public FtdiLine(Device device)
        {
            if (!device.SupportsReader)
                throw new InvalidOperationException("Эта сборка поддерживает FT232R с серийным номером. Другие FTDI пока не проверены.");
            DeviceReport.RequireUniqueSerial(Enumerate(),device.Serial);
            Native.Check(Native.FT_OpenEx(device.Serial,1,out handle),"FT_OpenEx");
            try {
                Native.Check(Native.FT_SetTimeouts(handle,100,100),"FT_SetTimeouts");
                // Preload high while all pins are inputs, then enable only TXD as output.
                Native.Check(Native.FT_SetBitMode(handle,0,1),"FT_SetBitMode mask=0 mode=1");
                Native.Check(Native.FT_SetBaudRate(handle,1000),"FT_SetBaudRate 1000");
                SetLow(false); Thread.Sleep(20);
                Native.Check(Native.FT_SetBitMode(handle,1,1),"FT_SetBitMode mask=1 mode=1");
                SetLow(false);
            } catch { Dispose(); throw; }
        }
        public void SetLow(bool low)
        {
            uint n; Native.Check(Native.FT_Write(handle,new byte[] { low ? (byte)0 : (byte)1 },1,out n),"FT_Write TXD="+(low?"0":"1"));
            if (n != 1) throw new InvalidOperationException("FTDI: неполная запись уровня TXD.");
        }
        public bool ReadHigh()
        {
            byte state; Native.Check(Native.FT_GetBitMode(handle,out state),"FT_GetBitMode RXD");
            return (state & 2) != 0; // FT232R RXD=D1. No UART-byte interpretation.
        }
        public void Dispose()
        {
            if (handle == IntPtr.Zero) return;
            try { SetLow(false); } finally {
                Native.FT_SetBitMode(handle,0,0);
                Native.FT_Close(handle); handle=IntPtr.Zero;
            }
        }
    }
}
