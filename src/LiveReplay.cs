using System;
using System.IO;
using System.Globalization;
namespace Fenix52
{
    public static class LiveReplay
    {
        public static LiveSnapshot Read(string path)
        {
            var parser=new LiveFrameParser();long bytes=0;byte[] last=null;
            if(Path.GetExtension(path).Equals(".bin",StringComparison.OrdinalIgnoreCase)) {
                using(var f=File.OpenRead(path)) { var buffer=new byte[4096];int n;while((n=f.Read(buffer,0,buffer.Length))>0) {bytes+=n;var frames=parser.Feed(buffer,n);if(frames.Count>0)last=frames[frames.Count-1];} }
            }else {
                int row=0;double previous=-1;bool header=false;
                foreach(string line in File.ReadLines(path)) {
                    row++;if(line.StartsWith("# LINE_ERROR")) { parser.ResetContinuity();continue; }
                    if(line.StartsWith("#")||String.IsNullOrWhiteSpace(line))continue;
                    if(line=="time_ms,direction,hex") { header=true;continue; }
                    string[] fields=line.Split(',');double time;
                    if(!header||fields.Length!=3||!Double.TryParse(fields[0],NumberStyles.Float,CultureInfo.InvariantCulture,out time)||Double.IsNaN(time)||Double.IsInfinity(time)||time<0||time<previous)throw new FormatException("UART CSV: неверная строка "+row);
                    if(previous>=0&&time-previous>=3000)parser.ResetContinuity();previous=time;
                    if(fields[1]=="TX_ATTEMPT"||fields[1]=="TX_OK")continue;
                    if(fields[1]!="RX"&&fields[1]!="RX_UNTRUSTED")throw new FormatException("UART CSV: неизвестное направление в строке "+row);
                    string[] hex=fields[2].Split(new char[]{' '},StringSplitOptions.RemoveEmptyEntries);if(hex.Length==0)throw new FormatException("Пустой RX в строке "+row);
                    byte[] data=new byte[hex.Length];for(int i=0;i<data.Length;i++)if(hex[i].Length!=2||!Byte.TryParse(hex[i],NumberStyles.HexNumber,CultureInfo.InvariantCulture,out data[i]))throw new FormatException("Неверный HEX в строке "+row);
                    bytes+=data.Length;if(fields[1]=="RX_UNTRUSTED"){parser.ResetContinuity();continue;}var frames=parser.Feed(data,data.Length);if(frames.Count>0)last=frames[frames.Count-1];
                }
            }
            if(parser.Frames==0)throw new FormatException("Полных 92-байтовых кадров между FF00 не найдено.");
            return new LiveSnapshot { Stage="FILE-LIVE",Payload=last,Bytes=bytes,Frames=parser.Frames,Rejected=parser.Rejected,Noise=parser.DiscardedBytes,Consecutive=parser.Consecutive,Current=false,AgeMs=-1 };
        }
    }
}
