// GENERATED from profiles/B5252S-92.json by tools/byte_profile.py. DO NOT EDIT.
using System; using System.Text; using System.IO; using System.Reflection;
namespace Fenix52 {
public static partial class LiveEngineering {
public const string Revision="B5252S-units-3";
private static readonly Field[] fields={
new Field("Обороты","об/мин","b38*32","F0",-1,p=>(p[38]*32.0+0.0)),
new Field("Задание ХХ","об/мин","b73*8","F0",-1,p=>(p[73]*8.0+0.0)),
new Field("Питание","В","8+b29/32","F2",-1,p=>(p[29]*0.03125+8.0)),
new Field("Команда впрыска","мс","(256*b48+b49)*0.004","F2",-1,p=>((256*p[48]+p[49])*0.004+0.0)),
new Field("УОЗ · расчёт ЭБУ","°","signed8(b50)","F0",-1,p=>((p[50]<128?p[50]:p[50]-256)*1.0+0.0)),
new Field("Температура ОЖ","°C","b30*0.625-40","F1",30,p=>(p[30]*0.625+-40.0)),
new Field("Температура воздуха","°C","b31*0.625-40","F1",31,p=>(p[31]*0.625+-40.0)),
new Field("Температура ЭБУ","°C","b37*0.625-40","F1",-1,p=>(p[37]*0.625+-40.0)),
new Field("Давление впуска","кПа абс.","b28*0.3625+10.3","F1",-1,p=>(p[28]*0.3625+10.3)),
new Field("Атмосферная опора","кПа абс.","b72*0.3625+10.3","F1",-1,p=>(p[72]*0.3625+10.3)),
new Field("Сигнал дросселя","В","(b32+5)*5/256","F2",32,p=>(p[32]*0.01953125+0.09765625)),
new Field("Сигнал лямбды","В","b33*5/256","F2",-1,p=>(p[33]*0.01953125+0.0)),
new Field("Скорость","км/ч","b39","F0",-1,p=>(p[39]*1.0+0.0)),
new Field("Клапан ХХ · ШИМ-команда","%","b51*1000/2562","F1",51,p=>(p[51]*0.39032006245121+0.0)),
}; }
public static partial class LiveProfile407 {
public const string Revision="407B-profile-"+LiveByteProfile.Revision;
public const string RomSha256="94d9e2899ca48e542d9d8f19f3d96a49c7156ba2945320f67c02bb6d89d982f5";
public const int LambdaThreshold=158, TpsFallback=199;
private static readonly int[] addresses={0x1F60,0x1F61,0x1F62,0x1F63,0x1F64,0x1F65,0x1F66,0x1F67,0x1F68,0x1F69,0x1F6A,0x1D02,0x1D03,0x1D04,0x8005,0x040B,0x040C,0x8000,0x8001,0x1F6F,0x1F70,0x1F71,0x1F72,0x1F73,0x8F37,0x8F37,0x8F37,0x8F37,0x0060,0x0063,0x0061,0x0062,0x0084,0x0095,0x0065,0x007C,0x007D,0x00D1,0x006D,0x0077,0x00E1,0x00E2,0x0369,0x036A,0x00E5,0x00E6,0x00E7,0x0082,0x003D,0x003E,0x007A,0x030A,0x007E,0x0312,0x0313,0x0080,0x0464,0x0465,0x0466,0x0467,0x0468,0x0469,0x046A,0x046B,0x046C,0x046D,0x046E,0x046F,0x0470,0x0471,0x0472,0x0473,0x0205,0x0070,0x0206,0x0308,0x0309,0x009D,0x009E,0x0204,0x0203,0x009F,0x0209,0x00B1,0x00A0,0x00E0,0x00BB,0x00BC,0x00BE,0x0208,0x00C6,0x00A1};
private static readonly int[,] dtc={
{112,121,122,123,513,212,113,0},
{115,125,145,155,135,243,314,143},
{433,0,0,0,235,0,442,152},
{0,0,0,0,521,0,0,0},
{0,231,0,0,0,0,225,0},
{432,131,132,221,0,0,223,0},
{0,222,343,0,342,0,514,515},
{524,323,0,0,0,144,0,0},
};
public static bool Substituted(byte[] payload,int index) { Validate(payload); switch(index) {
case 30: return (payload[56]&payload[64]&8)!=0;
case 31: return (payload[56]&payload[64]&4)!=0;
case 32: return (payload[57]&payload[65]&32)!=0;
default:return false; } }
}
public static class LiveByteProfile {
public const string Id="Volvo-B5252S-Fenix52-92", Revision="1.0.11", Sha256="f4249cf5efc39a6ee303b339f9bcfb32cf14c9f93057da4965b36be51dbcc71f", DisplayName="B5252S · параметры";
private static readonly string[] names={"Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Назначение неизвестно","Повторяемая константа ROM","Повторяемая константа ROM","Повторяемая константа ROM","Повторяемая константа ROM","Давление впуска · MAP","Напряжение питания","Температура ОЖ","Температура воздуха","Положение дросселя","Сигнал лямбды","Давление кондиционера","Контроль подогрева лямбды · ст. байт","Контроль подогрева лямбды · мл. байт","Температура ЭБУ","Обороты","Скорость","Служебные входы A","Импульсные входы A","Детонация · уровень канала 0","Детонация · уровень канала 4","Служебные входы B","Импульсные входы B / запрос УОЗ","Внешние входы двигателя","Дроссель / нагрузка","Команда впрыска · старший байт","Команда впрыска · младший байт","УОЗ · расчёт ЭБУ","Управление клапаном ХХ · ст. байт","Подогрев лямбды · команда, ст. байт","Флаги команд · вентилятор","Сводные флаги · вентилятор/MIL","Управление EGR · старший байт","Сохранённые флаги DTC · группа 0","Сохранённые флаги DTC · группа 1","Сохранённые флаги DTC · группа 2","Сохранённые флаги DTC · группа 3","Сохранённые флаги DTC · группа 4","Сохранённые флаги DTC · группа 5","Сохранённые флаги DTC · группа 6","Сохранённые флаги DTC · группа 7","Флаги условий DTC · группа 0","Флаги условий DTC · группа 1","Флаги условий DTC · группа 2","Флаги условий DTC · группа 3","Флаги условий DTC · группа 4","Флаги условий DTC · группа 5","Флаги условий DTC · группа 6","Флаги условий DTC · группа 7","Барометрическая опора","Задание ХХ","Выученный ноль TPS","Коррекция адаптации ХХ · ст. байт","Коррекция адаптации ХХ · мл. байт","Регулятор лямбды · старший байт","Регулятор лямбды · младший байт","Аддитивная адаптация смеси","Мультипликативная адаптация смеси","Состояние обучения смеси","Выбор карты / режима","Топливная стратегия","Подача топлива","Резервное служебное поле","Код внутреннего состояния","Лямбда-регулирование","Режим двигателя","Состояние стартового обогащения","Состояние вентилятора","Код внутреннего состояния"};
public static string Name(int index) { if(index<0||index>=92)throw new ArgumentOutOfRangeException("index");return names[index]; }
public static string Metadata() { return "byte_profile="+Id+"; byte_profile_revision="+Revision+"; byte_profile_sha256="+Sha256; }
public static string Json() { using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Fenix52.ByteProfile")) { if(s==null)throw new InvalidOperationException("Missing byte profile resource");using(var r=new StreamReader(s,Encoding.UTF8))return r.ReadToEnd(); } }
private sealed class Readout { public string Name,Kind,Bytes;public bool EngineState;public Func<byte[],int> Read;public Func<int,string> Label;public Readout(string name,string kind,string bytes,Func<byte[],int> read,Func<int,string> label,bool engineState) { Name=name;Kind=kind;Bytes=bytes;Read=read;Label=label;EngineState=engineState; } }
private static readonly Readout[] readouts={
new Readout("Контроль подогрева лямбды","raw16","35,36",p=>(256*p[35]+p[36]),null,false),
new Readout("Детонация · уровень канала 0","raw","42",p=>p[42],null,false),
new Readout("Детонация · уровень канала 4","raw","43",p=>p[43],null,false),
new Readout("Клапан ХХ · команда","raw · старший байт","51",p=>p[51],null,false),
new Readout("Подогрев лямбды · команда","raw · старший байт","52",p=>p[52],null,false),
new Readout("EGR · команда","raw · старший байт","55",p=>p[55],null,false),
new Readout("Регулятор лямбды","raw16","77,78",p=>(256*p[77]+p[78]),null,false),
new Readout("Аддитивная адаптация смеси","raw","79",p=>p[79],null,false),
new Readout("Мультипликативная адаптация смеси","raw","80",p=>p[80],null,false),
new Readout("Давление кондиционера","raw","34",p=>p[34],null,false),
new Readout("Выученный ноль TPS","raw","74",p=>p[74],null,false),
new Readout("Состояние обучения смеси","raw","81",p=>p[81],null,false),
new Readout("Выбор карты / режима","raw","82",p=>p[82],null,false),
new Readout("Топливная стратегия","raw","83",p=>p[83],v=>v==0?"ожидание запуска":v==1?"пусковая подача":v==2?"переход после запуска":v==3?"завершение пускового режима":v==4?"обычная работа":v==5?"отключение подачи при сбросе газа":v==6?"восстановление подачи":v==7?"восстановление после ограничения":v==8?"ограничение оборотов":"состояние не расшифровано",true),
new Readout("Подача топлива","raw","84",p=>p[84],v=>v==0?"ожидание запуска":v==1?"пусковой впрыск":v==2?"переход после запуска":v==3?"обычный впрыск":v==4?"впрыск отключён":v==5?"возобновление впрыска":v==6?"поэтапное отключение впрыска":"состояние не расшифровано",true),
new Readout("Код внутреннего состояния","raw","86",p=>p[86],null,false),
new Readout("Лямбда-регулирование","raw","87",p=>p[87],v=>v==0?"регулирование выключено":v==1?"ожидание прогрева и разрешения":v==2?"полная нагрузка до регулирования":v==3?"полная нагрузка после регулирования":v==4?"полная нагрузка из резервного режима":v==5?"регулирование по лямбде":v==6?"пауза при малой нагрузке":v==7?"пауза при отсечке топлива":v==8?"резервный режим без лямбда-коррекции":v==9?"задержка после отсечки":v==10?"пауза при высоких оборотах":"состояние не расшифровано",true),
new Readout("Режим двигателя","raw","88",p=>p[88],v=>v==0?"ожидание запуска":v==1?"запуск":v==2?"задержка перед отсечкой":v==3?"работа с открытым дросселем":v==4?"ограничение оборотов":v==5?"сброс газа / отсечка":v==6?"регулирование холостого хода":"состояние не расшифровано",true),
new Readout("Состояние стартового обогащения","raw","89",p=>p[89],null,false),
new Readout("Код внутреннего состояния","raw","91",p=>p[91],null,false),
new Readout("Вентилятор · команды","raw","53",p=>p[53],v=>((v&1)!=0?"малая ВКЛ":"малая ВЫКЛ")+" · "+((v&2)!=0?"высокая ВКЛ":"высокая ВЫКЛ"),false),
new Readout("Вентилятор · сводный запрос","raw","54",p=>p[54],v=>((v&1)!=0?"запрос ВКЛ":"запрос ВЫКЛ"),false),
new Readout("Вентилятор · состояние","raw","90",p=>p[90],v=>v==1?"ожидание":v==2?"малая скорость":v==4?"высокая скорость":"состояние не расшифровано",false),
new Readout("Дроссель / нагрузка","raw","47",p=>p[47],v=>((v&1)!=0?"дроссель закрыт":"дроссель открыт")+" · "+((v&2)!=0?"полная нагрузка":"обычная нагрузка"),true),
new Readout("Служебные входы A","raw","40",p=>p[40],null,false),
new Readout("Импульсные входы A","raw","41",p=>p[41],v=>((v&2)!=0?"скорость A: уровень 1":"скорость A: уровень 0")+" · "+((v&8)!=0?"ДПРВ A: уровень 1":"ДПРВ A: уровень 0"),false),
new Readout("Служебные входы B","raw","44",p=>p[44],v=>((v&128)!=0?"диагностический вход активен":"диагностический вход неактивен"),false),
new Readout("Импульсные входы B / запрос УОЗ","raw","45",p=>p[45],v=>((v&1)!=0?"ДПРВ B: уровень 1":"ДПРВ B: уровень 0")+" · "+((v&2)!=0?"запрос УОЗ A отсутствует":"запрос УОЗ A активен")+" · "+((v&4)!=0?"запрос УОЗ B отсутствует":"запрос УОЗ B активен")+" · "+((v&8)!=0?"скорость B: уровень 1":"скорость B: уровень 0"),false),
new Readout("Внешние входы двигателя","raw","46",p=>p[46],v=>((v&1)!=0?"Зажигание: ВКЛ":"Зажигание: ВЫКЛ")+" · "+((v&2)!=0?"Внешний вход 1: 1":"Внешний вход 1: 0")+" · "+((v&4)!=0?"Запрос кондиционера: есть":"Запрос кондиционера: нет")+" · "+((v&8)!=0?"Внешний вход 3: 1":"Внешний вход 3: 0"),false),
new Readout("Коррекция адаптации ХХ","raw16","75,76",p=>((256*p[75]+p[76])<32768?(256*p[75]+p[76]):(256*p[75]+p[76])-65536),null,false),
};
public static int ReadRaw(string id,byte[] payload) { LiveProfile407.Validate(payload);var p=payload;switch(id) {
case "rpm":return p[38];
case "idle_target_rpm":return p[73];
case "battery_v":return p[29];
case "inject_ms":return (256*p[48]+p[49]);
case "ignition_deg":return (p[50]<128?p[50]:p[50]-256);
case "coolant_c":return p[30];
case "intake_c":return p[31];
case "ecu_temp_c":return p[37];
case "map_A_kpa":return p[28];
case "baro_A_kpa":return p[72];
case "tps_signal_v":return p[32];
case "lambda_signal_v":return p[33];
case "heater_feedback":return (256*p[35]+p[36]);
case "knock_0":return p[42];
case "knock_4":return p[43];
case "iac_command":return p[51];
case "heater_command":return p[52];
case "egr_command":return p[55];
case "lambda_regulator":return (256*p[77]+p[78]);
case "additive_adaptation":return p[79];
case "multiplicative_adaptation":return p[80];
case "field_34":return p[34];
case "field_39":return p[39];
case "field_74":return p[74];
case "field_81":return p[81];
case "field_82":return p[82];
case "field_83":return p[83];
case "field_84":return p[84];
case "field_86":return p[86];
case "field_87":return p[87];
case "field_88":return p[88];
case "field_89":return p[89];
case "field_91":return p[91];
case "fan_commands":return p[53];
case "fan_summary":return p[54];
case "fan_state":return p[90];
case "throttle_load_flags":return p[47];
case "service_inputs_a":return p[40];
case "pulse_inputs_a":return p[41];
case "service_inputs_b":return p[44];
case "pulse_inputs_b":return p[45];
case "iac_pwm_percent":return p[51];
case "external_inputs":return p[46];
case "idle_adaptation":return ((256*p[75]+p[76])<32768?(256*p[75]+p[76]):(256*p[75]+p[76])-65536);
default:throw new ArgumentException("Unknown parameter", "id"); } }
public static string Describe(byte[] payload) { LiveProfile407.Validate(payload);var b=new StringBuilder(); b.AppendLine("УПРАВЛЕНИЕ И СОСТОЯНИЯ");b.AppendLine();
foreach(var f in readouts) { if(f.EngineState)continue;int v=f.Read(payload);b.AppendLine(f.Name.PadRight(38)+"  "+(f.Label==null?"":f.Label(v)+" · ")+f.Kind+" "+v+"  ["+f.Bytes+"]"); } return b.ToString(); }
public static string DescribeStates(byte[] payload) { LiveProfile407.Validate(payload);var b=new StringBuilder("СОСТОЯНИЕ ДВИГАТЕЛЯ\r\n\r\n");foreach(var f in readouts) { if(!f.EngineState)continue;int v=f.Read(payload);b.AppendLine(f.Name.PadRight(22)+"   "+f.Label(v)+" ["+v+"]"); } return b.ToString(); }
public static int[] RawValues(byte[] payload) { LiveProfile407.Validate(payload);var result=new int[readouts.Length];for(int i=0;i<result.Length;i++)result[i]=readouts[i].Read(payload);return result; }
public static double ReadValue(string id,byte[] payload) { LiveProfile407.Validate(payload);var p=payload;switch(id) {
case "rpm":return (p[38]*32.0+0.0);
case "idle_target_rpm":return (p[73]*8.0+0.0);
case "battery_v":return (p[29]*0.03125+8.0);
case "inject_ms":return ((256*p[48]+p[49])*0.004+0.0);
case "ignition_deg":return ((p[50]<128?p[50]:p[50]-256)*1.0+0.0);
case "coolant_c":return (p[30]*0.625+-40.0);
case "intake_c":return (p[31]*0.625+-40.0);
case "ecu_temp_c":return (p[37]*0.625+-40.0);
case "map_A_kpa":return (p[28]*0.3625+10.3);
case "baro_A_kpa":return (p[72]*0.3625+10.3);
case "tps_signal_v":return (p[32]*0.01953125+0.09765625);
case "lambda_signal_v":return (p[33]*0.01953125+0.0);
case "heater_feedback":return (256*p[35]+p[36]);
case "knock_0":return p[42];
case "knock_4":return p[43];
case "iac_command":return p[51];
case "heater_command":return p[52];
case "egr_command":return p[55];
case "lambda_regulator":return (256*p[77]+p[78]);
case "additive_adaptation":return p[79];
case "multiplicative_adaptation":return p[80];
case "field_34":return p[34];
case "field_39":return (p[39]*1.0+0.0);
case "field_74":return p[74];
case "field_81":return p[81];
case "field_82":return p[82];
case "field_83":return p[83];
case "field_84":return p[84];
case "field_86":return p[86];
case "field_87":return p[87];
case "field_88":return p[88];
case "field_89":return p[89];
case "field_91":return p[91];
case "fan_commands":return p[53];
case "fan_summary":return p[54];
case "fan_state":return p[90];
case "throttle_load_flags":return p[47];
case "service_inputs_a":return p[40];
case "pulse_inputs_a":return p[41];
case "service_inputs_b":return p[44];
case "pulse_inputs_b":return p[45];
case "iac_pwm_percent":return (p[51]*0.39032006245121+0.0);
case "external_inputs":return p[46];
case "idle_adaptation":return ((256*p[75]+p[76])<32768?(256*p[75]+p[76]):(256*p[75]+p[76])-65536);
default:throw new ArgumentException("Unknown parameter", "id"); } }
public static bool IsSubstituted(string id,byte[] p) { LiveProfile407.Validate(p);switch(id) {
case "coolant_c":return LiveProfile407.Substituted(p,30);
case "intake_c":return LiveProfile407.Substituted(p,31);
case "tps_signal_v":return LiveProfile407.Substituted(p,32);
case "iac_pwm_percent":return LiveProfile407.Substituted(p,51);
default:return false; } }
public static string Display(string id,byte[] p) { LiveProfile407.Validate(p);int v=ReadRaw(id,p);switch(id) {
case "rpm":return ReadValue(id,p).ToString("F0",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" об/мин";
case "idle_target_rpm":return ReadValue(id,p).ToString("F0",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" об/мин";
case "battery_v":return ReadValue(id,p).ToString("F2",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" В";
case "inject_ms":return ReadValue(id,p).ToString("F2",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" мс";
case "ignition_deg":return ReadValue(id,p).ToString("F0",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" °";
case "coolant_c":return ReadValue(id,p).ToString("F1",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" °C";
case "intake_c":return ReadValue(id,p).ToString("F1",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" °C";
case "ecu_temp_c":return ReadValue(id,p).ToString("F1",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" °C";
case "map_A_kpa":return ReadValue(id,p).ToString("F1",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" кПа абс.";
case "baro_A_kpa":return ReadValue(id,p).ToString("F1",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" кПа абс.";
case "tps_signal_v":return ReadValue(id,p).ToString("F2",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" В";
case "lambda_signal_v":return ReadValue(id,p).ToString("F2",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" В";
case "heater_feedback":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "knock_0":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "knock_4":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "iac_command":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "heater_command":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "egr_command":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "lambda_regulator":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "additive_adaptation":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "multiplicative_adaptation":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "field_34":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "field_39":return ReadValue(id,p).ToString("F0",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" км/ч";
case "field_74":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "field_81":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "field_82":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "field_83":return v==0?"ожидание запуска":v==1?"пусковая подача":v==2?"переход после запуска":v==3?"завершение пускового режима":v==4?"обычная работа":v==5?"отключение подачи при сбросе газа":v==6?"восстановление подачи":v==7?"восстановление после ограничения":v==8?"ограничение оборотов":"Неизвестное состояние · "+v;
case "field_84":return v==0?"ожидание запуска":v==1?"пусковой впрыск":v==2?"переход после запуска":v==3?"обычный впрыск":v==4?"впрыск отключён":v==5?"возобновление впрыска":v==6?"поэтапное отключение впрыска":"Неизвестное состояние · "+v;
case "field_86":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "field_87":return v==0?"регулирование выключено":v==1?"ожидание прогрева и разрешения":v==2?"полная нагрузка до регулирования":v==3?"полная нагрузка после регулирования":v==4?"полная нагрузка из резервного режима":v==5?"регулирование по лямбде":v==6?"пауза при малой нагрузке":v==7?"пауза при отсечке топлива":v==8?"резервный режим без лямбда-коррекции":v==9?"задержка после отсечки":v==10?"пауза при высоких оборотах":"Неизвестное состояние · "+v;
case "field_88":return v==0?"ожидание запуска":v==1?"запуск":v==2?"задержка перед отсечкой":v==3?"работа с открытым дросселем":v==4?"ограничение оборотов":v==5?"сброс газа / отсечка":v==6?"регулирование холостого хода":"Неизвестное состояние · "+v;
case "field_89":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "field_91":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "fan_commands":return ((v&1)!=0?"малая ВКЛ":"малая ВЫКЛ")+" · "+((v&2)!=0?"высокая ВКЛ":"высокая ВЫКЛ");
case "fan_summary":return ((v&1)!=0?"запрос ВКЛ":"запрос ВЫКЛ");
case "fan_state":return v==1?"ожидание":v==2?"малая скорость":v==4?"высокая скорость":"Неизвестное состояние · "+v;
case "throttle_load_flags":return ((v&1)!=0?"дроссель закрыт":"дроссель открыт")+" · "+((v&2)!=0?"полная нагрузка":"обычная нагрузка");
case "service_inputs_a":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
case "pulse_inputs_a":return ((v&2)!=0?"скорость A: уровень 1":"скорость A: уровень 0")+" · "+((v&8)!=0?"ДПРВ A: уровень 1":"ДПРВ A: уровень 0");
case "service_inputs_b":return ((v&128)!=0?"диагностический вход активен":"диагностический вход неактивен");
case "pulse_inputs_b":return ((v&1)!=0?"ДПРВ B: уровень 1":"ДПРВ B: уровень 0")+" · "+((v&2)!=0?"запрос УОЗ A отсутствует":"запрос УОЗ A активен")+" · "+((v&4)!=0?"запрос УОЗ B отсутствует":"запрос УОЗ B активен")+" · "+((v&8)!=0?"скорость B: уровень 1":"скорость B: уровень 0");
case "iac_pwm_percent":return ReadValue(id,p).ToString("F1",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))+" %";
case "external_inputs":return ((v&1)!=0?"Зажигание: ВКЛ":"Зажигание: ВЫКЛ")+" · "+((v&2)!=0?"Внешний вход 1: 1":"Внешний вход 1: 0")+" · "+((v&4)!=0?"Запрос кондиционера: есть":"Запрос кондиционера: нет")+" · "+((v&8)!=0?"Внешний вход 3: 1":"Внешний вход 3: 0");
case "idle_adaptation":return v.ToString(System.Globalization.CultureInfo.InvariantCulture)+" · RAW";
default:throw new ArgumentException("Unknown parameter", "id"); } }
public static string DisplayBit(string id,int mask,byte[] p) { LiveProfile407.Validate(p);int v=ReadRaw(id,p);switch(id) {
case "fan_commands":switch(mask) {
case 1:return (v&1)!=0?"малая ВКЛ":"малая ВЫКЛ";
case 2:return (v&2)!=0?"высокая ВКЛ":"высокая ВЫКЛ";
default:throw new ArgumentException("Unknown bit", "mask");}
case "fan_summary":switch(mask) {
case 1:return (v&1)!=0?"запрос ВКЛ":"запрос ВЫКЛ";
default:throw new ArgumentException("Unknown bit", "mask");}
case "throttle_load_flags":switch(mask) {
case 1:return (v&1)!=0?"дроссель закрыт":"дроссель открыт";
case 2:return (v&2)!=0?"полная нагрузка":"обычная нагрузка";
default:throw new ArgumentException("Unknown bit", "mask");}
case "pulse_inputs_a":switch(mask) {
case 2:return (v&2)!=0?"скорость A: уровень 1":"скорость A: уровень 0";
case 8:return (v&8)!=0?"ДПРВ A: уровень 1":"ДПРВ A: уровень 0";
default:throw new ArgumentException("Unknown bit", "mask");}
case "service_inputs_b":switch(mask) {
case 128:return (v&128)!=0?"диагностический вход активен":"диагностический вход неактивен";
default:throw new ArgumentException("Unknown bit", "mask");}
case "pulse_inputs_b":switch(mask) {
case 1:return (v&1)!=0?"ДПРВ B: уровень 1":"ДПРВ B: уровень 0";
case 2:return (v&2)!=0?"запрос УОЗ A отсутствует":"запрос УОЗ A активен";
case 4:return (v&4)!=0?"запрос УОЗ B отсутствует":"запрос УОЗ B активен";
case 8:return (v&8)!=0?"скорость B: уровень 1":"скорость B: уровень 0";
default:throw new ArgumentException("Unknown bit", "mask");}
case "external_inputs":switch(mask) {
case 1:return (v&1)!=0?"Зажигание: ВКЛ":"Зажигание: ВЫКЛ";
case 2:return (v&2)!=0?"Внешний вход 1: 1":"Внешний вход 1: 0";
case 4:return (v&4)!=0?"Запрос кондиционера: есть":"Запрос кондиционера: нет";
case 8:return (v&8)!=0?"Внешний вход 3: 1":"Внешний вход 3: 0";
default:throw new ArgumentException("Unknown bit", "mask");}
default:throw new ArgumentException("Unknown bit field", "id"); } }
} }
