using System;using System.Collections.Generic;using System.Globalization;
namespace Fenix52 {
// Offline only. No USB/serial dependency. Mapping: Autocom 2010R3 ACP.
public static class D3Offline {
 public static int? Code(byte ecu,byte value) { if(ecu!=1&&ecu!=0x58)throw new ArgumentException("Неизвестный блок");int code;return (ecu==1?abs:srs).TryGetValue(value,out code)?(int?)code:null; }
 private static readonly Dictionary<int,int> abs=new Dictionary<int,int>{{16,311},{17,321},{19,211},{20,221},{32,312},{33,322},{35,212},{36,222},{48,313},{49,323},{51,213},{52,223},{64,314},{65,324},{67,214},{68,224},{80,411},{81,413},{82,421},{84,412},{85,414},{86,422},{96,423},{100,141},{101,142},{102,144},{103,143},{112,443},{114,431},{117,432},{119,433},{128,441},{129,444},{130,442},{131,445}};
 private static readonly Dictionary<int,int> srs=new Dictionary<int,int>{{1,112},{2,211},{3,212},{4,213},{5,214},{6,221},{7,222},{8,223},{9,224},{10,231},{11,232},{12,233},{13,234},{14,241},{15,242},{16,243},{17,244},{82,127},{83,128}};
 public static byte[] ParseHex(string text) {
  string[] parts=text.Trim().Split(new char[]{' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries);
  if(parts.Length<5 || parts.Length>66)throw new FormatException("Нужен один полный кадр: заголовок, адреса, данные, контрольная сумма.");
  var bytes=new byte[parts.Length];
  for(int i=0;i<parts.Length;i++)if(parts[i].Length!=2 || !Byte.TryParse(parts[i],NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out bytes[i]))throw new FormatException("Ожидаются пары HEX, разделённые пробелами.");
  return bytes;
 }
 public static string Decode(string text) {
  byte[] f=ParseHex(text);
  if((f[0]&0xC0)!=0x80 || (f[0]&0x3F)<2 || (f[0]&0x3F)+3!=f.Length)throw new FormatException("Неверная длина или формат заголовка D3.");
  int sum=0;for(int i=0;i<f.Length-1;i++)sum+=f[i];
  if((sum&255)!=f[f.Length-1])throw new FormatException("Контрольная сумма D3 не совпадает.");
  if(f[1]!=0x13 || (f[2]!=0x01 && f[2]!=0x58))throw new FormatException("Ожидается ответ ABS (01) или SRS (58) тестеру 13. Эхо запроса не является ответом.");
  string system=f[2]==1?"ABS":"SRS AB6.2";
  if(f[3]==0x7F || f[3]==0x7E) return system+": отрицательный/промежуточный ответ; не список ошибок. HEX: "+BitConverter.ToString(f);
  if(f[3]!=0xEE || f.Length<6 || (f[4]!=1 && !(f[2]==1 && f[4]==3))) return system+": кадр проверен, сервис не EE 01 / ABS EE 03; расшифровка не реализована. HEX: "+BitConverter.ToString(f);
  var map=f[2]==1?abs:srs;var codes=new List<string>();
  for(int i=5;i<f.Length-1;i++){int code;codes.Add(map.TryGetValue(f[i],out code)?f[i].ToString("X2")+" → "+code:f[i].ToString("X2")+" → неизвестное/служебное значение");}
  return system+": "+(codes.Count==0?"в кадре нет кодов":String.Join(", ",codes))+". Это один кадр EE"+f[4].ToString("X2")+", не подтверждение полного опроса или исправности. Применимость таблицы к установленному блоку требует проверки.";
 }
}
}
