using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace Fenix52
{
    // This interface deliberately has no Write/SetBitMode/EEPROM methods.
    public interface IDeviceInfoApi
    {
        uint LibraryVersion(out uint version);
        Device[] Enumerate();
        uint Open(string serial,out IntPtr handle);
        uint DriverVersion(IntPtr handle,out uint version);
        uint ComPort(IntPtr handle,out int port);
        uint Close(IntPtr handle);
    }
    public sealed class D2xxInfoApi : IDeviceInfoApi
    {
        public uint LibraryVersion(out uint v) { return Native.FT_GetLibraryVersion(out v); }
        public Device[] Enumerate() { return FtdiLine.Enumerate(); }
        public uint Open(string s,out IntPtr h) { return Native.FT_OpenEx(s,1,out h); }
        public uint DriverVersion(IntPtr h,out uint v) { return Native.FT_GetDriverVersion(h,out v); }
        public uint ComPort(IntPtr h,out int p) { return Native.FT_GetComPortNumber(h,out p); }
        public uint Close(IntPtr h) { return Native.FT_Close(h); }
    }
    public sealed class DeviceReport
    {
        public Device[] Devices=new Device[0];
        public string Text;
        public bool Success;
        public string LastOperation="not_started", ErrorDetail="";
        public static string TypeName(uint type)
        {
            string[] names={"FT232BM","FT232AM","FT100AX","Unknown","FT2232C","FT232R","FT2232H","FT4232H","FT232H","FT-X"};
            return type<names.Length ? names[type] : "FTDI type="+type;
        }
        public static string Status(uint status)
        {
            string[] names={"FT_OK","FT_INVALID_HANDLE","FT_DEVICE_NOT_FOUND","FT_DEVICE_NOT_OPENED","FT_IO_ERROR","FT_INSUFFICIENT_RESOURCES","FT_INVALID_PARAMETER","FT_INVALID_BAUD_RATE","FT_DEVICE_NOT_OPENED_FOR_ERASE","FT_DEVICE_NOT_OPENED_FOR_WRITE","FT_FAILED_TO_WRITE_DEVICE","FT_EEPROM_READ_FAILED","FT_EEPROM_WRITE_FAILED","FT_EEPROM_ERASE_FAILED","FT_EEPROM_NOT_PRESENT","FT_EEPROM_NOT_PROGRAMMED","FT_INVALID_ARGS","FT_NOT_SUPPORTED","FT_OTHER_ERROR","FT_DEVICE_LIST_NOT_READY"};
            return (status<names.Length?names[status]:"UNKNOWN_STATUS")+" ("+status+")";
        }
        public static string Version(uint v) { return "0x"+v.ToString("X8")+" ("+((v>>16)&255).ToString("X")+"."+((v>>8)&255).ToString("X2")+"."+(v&255).ToString("X2")+")"; }
        public static void RequireUniqueSerial(Device[] devices,string serial)
        {
            int count=0; Device found=null;
            foreach(var d in devices) if(d.Serial==serial) { count++; found=d; }
            if(String.IsNullOrEmpty(serial)||count!=1) throw new InvalidOperationException("Нет единственного устройства с выбранным серийным номером. Подключите один кабель и повторите поиск.");
            if((found.Flags&1)!=0) throw new InvalidOperationException("Устройство уже открыто другой программой. Закройте её и повторите поиск.");
        }
        public static DeviceReport Capture(IDeviceInfoApi api,string openSerial)
        {
            var result=new DeviceReport(); var b=new StringBuilder();
            b.AppendLine("Fenix52 "+WorkflowReport.Version+" — отчёт FTDI");
            b.AppendLine("UTC: "+DateTime.UtcNow.ToString("o"));
            b.AppendLine("Process: "+RuntimeInfo.Architecture+"; OS64: "+Environment.Is64BitOperatingSystem+"; OS: "+Environment.OSVersion+"; CLR: "+Environment.Version);
            b.AppendLine("Режим: "+(openSerial==null?"перечисление без открытия":"проверка открытия USB; автомобиль должен быть отключён"));
            try {
                result.LastOperation="FT_GetLibraryVersion";
                uint v; uint status=api.LibraryVersion(out v);
                b.AppendLine("FT_GetLibraryVersion: "+Status(status)+(status==0?"; "+Version(v):"")); Native.Check(status);
                if(api is D2xxInfoApi) {
                    try { foreach(ProcessModule module in Process.GetCurrentProcess().Modules) if(String.Equals(module.ModuleName,"ftd2xx.dll",StringComparison.OrdinalIgnoreCase)) {
                        b.AppendLine("Loaded DLL: "+module.FileName+"; file version: "+module.FileVersionInfo.FileVersion);
                    } } catch(Exception e) { b.AppendLine("Не удалось получить путь загруженной DLL: "+e.Message); }
                }
                result.LastOperation="FT_CreateDeviceInfoList / FT_GetDeviceInfoDetail";
                result.Devices=api.Enumerate();
                b.AppendLine("Устройств D2XX: "+result.Devices.Length);
                foreach(var d in result.Devices) {
                    b.AppendLine("--- "+d.Description+" ---");
                    b.AppendLine("Serial: "+d.Serial+"; Chip: "+TypeName(d.Type)+"; type="+d.Type);
                    b.AppendLine("VID:PID="+(d.Id>>16).ToString("X4")+":"+(d.Id&65535).ToString("X4")+"; Location=0x"+d.Location.ToString("X8")+"; Flags=0x"+d.Flags.ToString("X8"));
                    b.AppendLine("Поддержка транспортом программы: "+(d.SupportsReader?"FT232R; требуется проверка KKL на стенде":"недоступна: тип, серийный номер или занятость устройства"));
                }
                if(result.Devices.Length==0) b.AppendLine("Кабель не обнаружен. Это не проверка двигателя. Если USB подключён, проверьте драйвер и определение устройства Windows.");
                if(openSerial!=null) {
                    result.LastOperation="unique_serial_check";RequireUniqueSerial(result.Devices,openSerial);
                    result.LastOperation="FT_OpenEx";
                    IntPtr h; status=api.Open(openSerial,out h);
                    b.AppendLine("FT_OpenEx: "+Status(status)); Native.Check(status);
                    if(h==IntPtr.Zero) throw new InvalidOperationException("FT_OpenEx вернул пустой дескриптор.");
                    try {
                        result.LastOperation="FT_GetDriverVersion";
                        status=api.DriverVersion(h,out v); b.AppendLine("FT_GetDriverVersion: "+Status(status)+(status==0?"; "+Version(v):"")); Native.Check(status);
                        result.LastOperation="FT_GetComPortNumber";
                        int port; status=api.ComPort(h,out port);
                        b.AppendLine("FT_GetComPortNumber: "+Status(status)+(status==0?(port<0?"; VCP не назначен (D2XX не требует COM)":"; COM"+port):"")); Native.Check(status);
                    } finally { status=api.Close(h); b.AppendLine("FT_Close: "+Status(status)); if(status!=0)result.LastOperation="FT_Close";Native.Check(status); }
                }
                result.Success=true;
            } catch(Exception e) {
                result.ErrorDetail=e.GetType().Name+": "+e.Message;
                b.AppendLine("Ошибка на этапе "+result.LastOperation+": "+e);
                if(e is DllNotFoundException) b.AppendLine("Распакуйте весь комплект с ftd2xx.dll; установите драйвер из drivers.");
                if(e is BadImageFormatException) b.AppendLine("Разрядность DLL должна совпадать с процессом: "+RuntimeInfo.Architecture);
            }
            b.AppendLine("Запись данных, настройка выводов и команды автомобилю в этом отчёте не выполняются.");
            b.AppendLine("Определение FTDI не подтверждает исправность K-line или связь с Fenix.");
            result.Text=b.ToString(); return result;
        }
        public static string Save(DeviceReport report)
        {
            string folder=EvidenceSession.Active!=null?EvidenceSession.Active.DirectoryOf("reports"):Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Logs","Reports");
            Directory.CreateDirectory(folder);
            string file=Path.Combine(folder,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+"-ftdi.txt");
            File.WriteAllText(file,report.Text,new UTF8Encoding(true));return file;
        }
    }
}
