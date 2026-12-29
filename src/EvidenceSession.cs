using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Fenix52
{
    // One application run = one recoverable directory and one portable ZIP.
    // Never searches the user's other folders or uploads anything.
    public sealed class EvidenceSession
    {
        public static EvidenceSession Active;
        public readonly string Id, Root, ArchivePath;
        private readonly BackgroundLog disk=new BackgroundLog();
        private readonly Stopwatch elapsed=Stopwatch.StartNew();
        public EvidenceSession(string parent)
        {
            Id=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
            Root=Path.Combine(parent,Id);disk.Post(delegate{Directory.CreateDirectory(Root);},0);
            ArchivePath=Path.Combine(parent,"Fenix52-session-"+Id+".zip");
            Write("session.txt","FENIX52 EVIDENCE / schema=1\r\nsession_id="+Id+"\r\napp="+WorkflowReport.Version+
                "\r\nstarted_utc="+DateTime.UtcNow.ToString("o")+"\r\nlocal_utc_offset="+TimeZoneInfo.Local.GetUtcOffset(DateTime.Now)+
                "\r\nos="+Environment.OSVersion+"\r\nclr="+Environment.Version+"\r\narchitecture="+RuntimeInfo.Architecture+
                "\r\nvehicle=Volvo V70 B5252S Fenix5.2; exact ECU unidentified\r\n"+
                "Timestamps are host clocks, NOT ECU timestamps. User marks are manual, not sensor measurements.\r\n"+
                "UART CSV = D2XX bytes at fixed 10400 8N1; setting validated in vehicle session 52388b5a.\r\n"+
                "Physical baud was not measured; no CRC in 92-byte frames; engineering-unit scaling remains unverified.\r\n"+
                "events.tsv + reports + logs describe this application session only.\r\n");
            Write("byte-profile.json",LiveByteProfile.Json());
            Write("events.tsv","utc\telapsed_ms\tcode\tdetail\r\n");Event("SESSION-OPEN","Recording started; "+LiveByteProfile.Metadata());
        }
        public string DirectoryOf(string name) { string p=Path.Combine(Root,name);disk.Post(delegate{Directory.CreateDirectory(p);},0);return p; }
        public void Write(string name,string text) { WritePath(Path.Combine(Root,name),text); }
        public void WritePath(string path,string text) { disk.Post(delegate{Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,text,new UTF8Encoding(false));},text.Length*2); }
        public TextWriter OpenLog(string path,Encoding encoding) { return disk.Open(path,encoding); }
        public void Flush() { disk.Drain(); }
        public void Import(string source,string destination) { disk.Post(delegate{Directory.CreateDirectory(Path.GetDirectoryName(destination));File.Copy(source,destination);},0); }
        private static string Clean(string s) { return (s??"").Replace("\r","\\r").Replace("\n","\\n").Replace("\t","\\t"); }
        public void Event(string code,string detail)
        {
            string record=DateTime.UtcNow.ToString("o")+"\t"+elapsed.Elapsed.TotalMilliseconds.ToString("F3",CultureInfo.InvariantCulture)+"\t"+Clean(code)+"\t"+Clean(detail)+"\r\n";
            disk.Post(delegate{File.AppendAllText(Path.Combine(Root,"events.tsv"),record,new UTF8Encoding(false));},record.Length*2);
        }
        public void Fingerprint(string path,string label)
        {
            if(File.Exists(path))Event("COMPONENT",label+" sha256="+Hash(path));else Event("COMPONENT-MISSING",label);
        }
        public static string Hash(string path) { using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant(); }
        public string Export()
        {
            // Snapshot queued records on the disk thread; later records await the next export.
            Event("SESSION-EXPORT","Creating portable evidence archive; originals retained");
            disk.Invoke(delegate {
                disk.FlushStreams();
                var files=new List<string>(Directory.GetFiles(Root,"*",SearchOption.AllDirectories));files.Sort(StringComparer.Ordinal);
                var manifest=new StringBuilder("SHA256  bytes  relative_path\r\n");
                foreach(string f in files)if(Path.GetFileName(f)!="manifest.sha256")manifest.AppendLine(Hash(f)+"  "+new FileInfo(f).Length+"  "+f.Substring(Root.Length+1).Replace('\\','/'));
                File.WriteAllText(Path.Combine(Root,"manifest.sha256"),manifest.ToString(),new UTF8Encoding(false));
                files=new List<string>(Directory.GetFiles(Root,"*",SearchOption.AllDirectories));files.Sort(StringComparer.Ordinal);
                string temp=ArchivePath+".partial";
                PortableZip.Create(temp,Root,files);
                if(File.Exists(ArchivePath))File.Replace(temp,ArchivePath,null);else File.Move(temp,ArchivePath);
            });
            return ArchivePath;
        }
    }

    // ZIP/DEFLATE without external dependencies, compatible with .NET Framework 4.0.
    public static class PortableZip
    {
        private sealed class Entry { public byte[] Name;public uint Crc,Size,Packed,Offset; }
        private static readonly uint[] Table=MakeTable();
        private static uint[] MakeTable() { var t=new uint[256];for(uint n=0;n<256;n++){uint c=n;for(int i=0;i<8;i++)c=(c&1)!=0?0xedb88320U^(c>>1):c>>1;t[n]=c;}return t; }
        public static uint Crc(byte[] bytes) { uint c=0xffffffff;foreach(byte x in bytes)c=Table[(c^x)&255]^(c>>8);return c^0xffffffff; }
        public static void Create(string path,string root,IList<string> files)
        {
            if(files.Count>65535)throw new IOException("Too many session files");
            using(var output=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None))using(var w=new BinaryWriter(output,Encoding.UTF8)) {
                var entries=new List<Entry>();var buffer=new byte[65536];
                foreach(string file in files) {
                    var e=new Entry { Name=Encoding.UTF8.GetBytes(file.Substring(root.Length+1).Replace('\\','/')),Offset=checked((uint)output.Position) };
                    w.Write(0x04034b50U);w.Write((ushort)20);w.Write((ushort)0x0808);w.Write((ushort)8);w.Write((ushort)0);w.Write((ushort)0x21);
                    w.Write(0U);w.Write(0U);w.Write(0U);w.Write((ushort)e.Name.Length);w.Write((ushort)0);w.Write(e.Name);w.Flush();
                    long start=output.Position;uint crc=0xffffffff;
                    using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var zip=new DeflateStream(output,CompressionMode.Compress,true)) {
                        int n;while((n=f.Read(buffer,0,buffer.Length))>0) { for(int i=0;i<n;i++)crc=Table[(crc^buffer[i])&255]^(crc>>8);zip.Write(buffer,0,n);e.Size=checked(e.Size+(uint)n); }
                    }
                    e.Packed=checked((uint)(output.Position-start));e.Crc=crc^0xffffffff;
                    w.Write(0x08074b50U);w.Write(e.Crc);w.Write(e.Packed);w.Write(e.Size);entries.Add(e);
                }
                uint central=checked((uint)output.Position);
                foreach(var e in entries) {
                    w.Write(0x02014b50U);w.Write((ushort)20);w.Write((ushort)20);w.Write((ushort)0x0808);w.Write((ushort)8);w.Write((ushort)0);w.Write((ushort)0x21);
                    w.Write(e.Crc);w.Write(e.Packed);w.Write(e.Size);w.Write((ushort)e.Name.Length);w.Write((ushort)0);w.Write((ushort)0);w.Write((ushort)0);w.Write((ushort)0);w.Write(0U);w.Write(e.Offset);w.Write(e.Name);
                }
                uint length=checked((uint)(output.Position-central));w.Write(0x06054b50U);w.Write((ushort)0);w.Write((ushort)0);w.Write((ushort)entries.Count);w.Write((ushort)entries.Count);w.Write(length);w.Write(central);w.Write((ushort)0);
            }
        }
    }
}
