using System;
using Fenix52;

internal static class LiveProfileTests
{
    public static void Run(Action<bool,string> check)
    {
        int[] words={0,0x1800,0x7fff,0x8000,0xf000,0xffff},signed={0,6144,32767,-32768,-4096,-1};
        for(int i=0;i<words.Length;i++){
            var sample=new byte[92];sample[75]=(byte)(words[i]>>8);sample[76]=(byte)(words[i]&255);
            check(LiveByteProfile.ReadRaw("idle_adaptation",sample)==signed[i],"signed idle adaptation vector "+words[i].ToString("X4"));
        }
        var p=new byte[92];p[56]=2;p[64]=8;
        check(LiveProfile407.Codes(p,false).Length==1&&LiveProfile407.Codes(p,false)[0]==121&&
              LiveProfile407.Codes(p,true).Length==1&&LiveProfile407.Codes(p,true)[0]==123,
              "live DTC: latched and condition banks decoded separately");
        p[57]=0x94;p[58]=0x81;
        check(String.Join(",",Array.ConvertAll(LiveProfile407.Codes(p,false),x=>x.ToString()))=="121,135,143,145,152,433",
              "live DTC: multiple bits, nonsequential codes and numerical ordering");
        p=new byte[92];p[56]=0x80;p[67]=0x01;
        check(LiveProfile407.Codes(p,false).Length==0&&LiveProfile407.UnknownFlags(p).Contains("байт 56 = 0x80")&&
              LiveProfile407.UnknownFlags(p).Contains("байт 67 = 0x01"),"live DTC: unknown bits preserved in both banks");
        check(!LiveProfile407.StateText(new byte[92]).Contains("Ошибки не обнаружены"),"zero live flags are not diagnosed as a healthy ECU");
        foreach(int index in new int[]{30,31,32}) {
            int row=index==32?1:0,mask=index==30?8:index==31?4:32;
            for(int combination=0;combination<4;combination++) {
                p=new byte[92];p[56+row]=(byte)((combination&1)!=0?mask:0);p[64+row]=(byte)((combination&2)!=0?mask:0);
                if(LiveProfile407.Substituted(p,index)!=(combination==3))throw new Exception("fallback bank condition "+index);
            }
        }
        check(true,"ECT/IAT/TPS substitution needs both bits, not just a stored fault");
        p=new byte[92];p[57]=p[65]=32;
        check(LiveProfile407.StateText(p).Contains("raw199")&&!LiveProfile407.Substituted(p,30)&&!LiveProfile407.Substituted(p,31),
              "TPS fallback retains ROM constant and does not mark temperatures substituted");
        p=new byte[92];p[77]=0x12;p[78]=0x34;p[87]=5;
        check(LiveProfile407.LambdaRegulatorWord(p)==0x1234&&LiveFields.Describe(p,true).Contains("raw16 4660"),
              "lambda regulator is big-endian 16-bit raw; no invented percentage");
        p[47]=8;
        check(LiveProfile407.StateText(p).Contains("ниже порога")&&!LiveProfile407.StateText(p).Contains("не ниже порога"),
              "lambda comparator uses reported flag, not a same-frame ADC recomputation");
        p[56]=p[64]=32;
        check(LiveProfile407.StateText(p).Contains("парные флаги 212"),"lambda comparator carries sensor-fault qualification");
        string text=LiveFields.Describe(p,true,true);
        check(text.Contains("407B-profile-"+LiveByteProfile.Revision)&&text.Contains("77 / 009D / 018 / 12")&&text.Contains("91 / 00A1")&&
              text.Contains("engineering_units_verified=false"),"support report includes source revision, all addresses and unit confidence");
        text=LiveFields.Describe(p,false,true);
        check(!text.Contains("raw16")&&!text.Contains("DTC")&&!text.Contains("009D")&&!text.Contains("Температура"),
              "unknown profile never applies 407B meanings, including detailed reports");
        check(LiveFields.Describe(p,true).Contains("Температура ЭБУ")&&!LiveFields.Describe(p,true).Contains("FULL PAYLOAD MAP"),
              "screen has ECU temperature raw; full address table stays in report");
        bool bad=false;try{LiveProfile407.Codes(new byte[91],false);}catch(FormatException){bad=true;}check(bad,"partial frame rejected by DTC decoder");
        bad=false;try{LiveProfile407.LambdaRegulatorWord(null);}catch(FormatException){bad=true;}check(bad,"null frame rejected by word decoder");
        bad=false;try{LiveProfile407.Address(92);}catch(ArgumentOutOfRangeException){bad=true;}check(bad,"payload index outside frame rejected");
        p=new byte[92];p[38]=47;p[73]=106;p[29]=180;p[48]=3;p[49]=231;p[50]=15;
        p[30]=133;p[31]=123;p[37]=133;p[28]=58;p[72]=243;p[32]=32;p[33]=255;
        byte[] original=(byte[])p.Clone();double[] values=LiveEngineering.Values(p);
        double[] expected={1504,848,13.625,3.996,15,43.125,36.875,43.125,31.325,98.3875,0.72265625,4.98046875};
        for(int i=0;i<expected.Length;i++)if(Math.Abs(values[i]-expected[i])>0.000001)throw new Exception("units reference vector "+i);
        check(true,"physical units: independent real-session plateau reference vector");
        p[39]=52;check(LiveEngineering.Values(p).Length==14&&LiveEngineering.Values(p)[12]==52&&LiveEngineering.Describe(p).Contains("52 км/ч"),"road speed: byte39 displayed in km/h, confirmed session maximum52");
        p[39]=0;
        string raw=BitConverter.ToString(original).Replace('-',' ');text=LiveFields.Describe(p,true,true);
        check(text.Contains(raw)&&BitConverter.ToString(p)==BitConverter.ToString(original),"physical display preserves all original 92 payload bytes");
        check(!text.Contains("≈")&&!text.Contains("предваритель")&&text.Contains(LiveEngineering.Revision)&&text.Contains("(256*b48+b49)*0.004")&&text.Contains("8+b29/32"),"display is uncluttered; support report retains revision, uncertainty and exact formulas");
        check(text.Contains("1504 об/мин")&&text.Contains("3,996")==false&&text.Contains("4,00 мс"),"screen uses readable physical units and rounded Russian formatting");
        foreach(int x in new int[]{0,127,128,240,255}) {p[50]=(byte)x;check(LiveEngineering.Values(p)[4]==(x<128?x:x-256),"signed angle boundary "+x);}
        p[48]=255;p[49]=255;check(Math.Abs(LiveEngineering.Values(p)[3]-262.14)<0.000001,"full 16-bit pulse range does not overflow or swap bytes");
        p[56]=p[64]=12;p[57]=p[65]=32;
        check(LiveEngineering.Describe(p).Split(new string[]{"[подмена ЭБУ]"},StringSplitOptions.None).Length==4,"converted coolant, air and TPS retain ECU substitution warnings");
        check(!LiveFields.Describe(p,false,true).Contains("об/мин")&&!LiveFields.Describe(p,false,true).Contains(LiveEngineering.Revision),"raw-only view does not silently apply conversions");
        bad=false;try{LiveEngineering.Values(new byte[91]);}catch(FormatException){bad=true;}check(bad,"engineering conversion rejects incomplete payload");
        p=new byte[92];p[35]=0x12;p[36]=0x34;p[48]=0x56;p[49]=0x78;p[77]=0x9A;p[78]=0xBC;
        p[51]=17;p[52]=34;p[53]=255;p[54]=254;p[55]=51;p[56]=253;
        int[] rawValues=LiveByteProfile.RawValues(p);
        check(rawValues[0]==4660&&rawValues[6]==39612&&Math.Abs(LiveEngineering.Values(p)[3]-88.544)<0.000001,
              "independent high/low vectors: feedback35:36, injection48:49, lambda77:78, big endian");
        check(rawValues[3]==17&&rawValues[4]==34&&rawValues[5]==51,
              "incomplete IAC/heater/EGR words keep high byte only, unrelated neighbours ignored");
        check(Math.Abs(LiveEngineering.Values(p)[13]-17000.0/2562)<0.000001&&LiveByteProfile.ReadRaw("iac_command",p)==17,
              "IAC percent uses transmitted high byte and preserves independent raw command");
        p[51]=143;check(Math.Abs(LiveEngineering.Values(p)[13]-55.8157689305)<0.000001,"IAC stable-idle reference:143 maps to55.8percent");
        p[51]=255;check(Math.Abs(LiveEngineering.Values(p)[13]-99.5316159251)<0.000001,"IAC full byte does not invent low byte or exceed100percent");
        p[40]=7;p[41]=10;p[44]=128;p[45]=15;
        string inputs=LiveByteProfile.Describe(p);
        check(inputs.Contains("скорость A: уровень 1")&&inputs.Contains("ДПРВ A: уровень 1")&&inputs.Contains("диагностический вход активен")&&inputs.Contains("запрос УОЗ A отсутствует"),"input profile: independent pulse levels and active-low requests");
        p[45]=0;check(LiveByteProfile.Describe(p).Contains("запрос УОЗ A активен")&&LiveByteProfile.Describe(p).Contains("запрос УОЗ B активен"),"external ignition request polarity is active low");
        text=LiveFields.Describe(p,true,true);
        check(text.Contains("Клапан ХХ · команда")&&text.Contains("Подогрев лямбды · команда")&&text.Contains("EGR · команда")&&
              text.Contains("Аддитивная адаптация")&&text.Contains("Мультипликативная адаптация")&&text.Contains("[35,36]"),
              "new decoded groups and compound-byte indices appear in live display");
        check(text.Contains(LiveByteProfile.Sha256)&&LiveByteProfile.Json().Contains("u16_high_only")&&
              LiveByteProfile.Json().Contains("missing_low_byte"),"profile identity and incomplete-word evidence retained");
        check(!LiveFields.Describe(p,false,true).Contains("УПРАВЛЕНИЕ")&&!LiveFields.Describe(p,false,true).Contains("Клапан ХХ"),
              "raw-only view does not apply new control-field meanings");
        p=new byte[92];p[53]=41;p[54]=5;p[90]=2;
        text=LiveByteProfile.Describe(p);
        check(text.Contains("малая ВКЛ · высокая ВЫКЛ · raw 41  [53]")&&
              text.Contains("запрос ВКЛ · raw 5  [54]")&&text.Contains("малая скорость · raw 2  [90]"),
              "road fan tuple 41/5/2 decodes commands, summary and vehicle state independently");
        p[53]=42;p[54]=4;p[90]=3;
        text=LiveByteProfile.Describe(p);
        check(text.Contains("малая ВЫКЛ · высокая ВКЛ · raw 42  [53]")&&
              text.Contains("запрос ВЫКЛ · raw 4  [54]")&&text.Contains("состояние не расшифровано · raw 3  [90]"),
              "other output bits do not activate low fan; summary is not synthesized; 407B state3 not mislabeled");
        p[90]=4;
        check(LiveByteProfile.Describe(p).Contains("высокая скорость · raw 4  [90]"),
              "ROM high-speed state is retained without inventing a measured fan RPM");
        // Independent samples: road 121.85s before zero injection, then122.62s.
        p=new byte[92];p[47]=1;p[83]=5;p[84]=6;p[88]=5;p[38]=65;p[48]=2;p[49]=156;
        text=LiveFields.Describe(p,true);
        check(text.Contains("дроссель закрыт")&&text.Contains("поэтапное отключение впрыска")&&
              text.Contains("сброс газа / отсечка")&&!text.Contains("впрыск отключён"),
              "decel mode does not falsely assert zero injection during progressive cut");
        check(text.IndexOf("СОСТОЯНИЕ ДВИГАТЕЛЯ")<text.IndexOf("ПАРАМЕТРЫ")&&
              text.Split(new string[]{"Топливная стратегия"},StringSplitOptions.None).Length==2,
              "engine states appear first without a duplicate raw-state section");
        p[48]=p[49]=0;
        check(LiveByteProfile.DescribeStates(p).Contains("поэтапное отключение впрыска")&&LiveEngineering.Values(p)[3]==0,
              "progressive mode survives its zero-pulse phase; duration remains an independent measurement");
        p[83]=6;p[84]=5;p[88]=6;
        text=LiveByteProfile.DescribeStates(p);
        check(text.Contains("восстановление подачи")&&text.Contains("возобновление впрыска")&&text.Contains("регулирование холостого хода"),
              "fuel resume and idle supervisor are separately decoded");
        p[47]=2;p[83]=4;p[84]=3;p[88]=3;
        text=LiveByteProfile.DescribeStates(p);
        check(text.Contains("дроссель открыт · полная нагрузка")&&text.Contains("обычный впрыск"),
              "full-load flag is independent of normal fuel-strategy state");
        p[47]=128;p[83]=200;p[84]=201;p[88]=202;
        text=LiveByteProfile.DescribeStates(p);
        check(text.Contains("состояние не расшифровано [200]")&&text.Contains("состояние не расшифровано [201]")&&
              text.Contains("состояние не расшифровано [202]")&&LiveByteProfile.ReadRaw("throttle_load_flags",p)==128,
              "unknown state values and flag bits remain recoverable without invented meanings");
        p[84]=4;
        check(LiveByteProfile.DescribeStates(p).Contains("впрыск отключён [4]"),"ROM direct-cut mode4 is separate from progressive mode6");
        check(!LiveFields.Describe(p,false).Contains("СОСТОЯНИЕ ДВИГАТЕЛЯ"),"unknown ECU view never applies state labels");
        p=new byte[92];p[87]=8;p[77]=128;p[52]=255;p[35]=14;p[36]=176;p[56]=32;p[59]=16;
        text=LiveByteProfile.DescribeStates(p);
        check(text.Contains("резервный режим без лямбда-коррекции [8]")&&!text.Contains("521"),
              "lambda state8 names fallback, not a unique heater-fault cause");
        check(LiveByteProfile.ReadRaw("heater_feedback",p)==3760&&LiveByteProfile.ReadRaw("heater_command",p)==255&&
              LiveProfile407.LambdaRegulatorWord(p)==32768,
              "road fallback preserves feedback word, high-only heater command and neutral regulator independently");
        p[87]=5;p[77]=255;p[78]=255;
        check(LiveByteProfile.DescribeStates(p).Contains("регулирование по лямбде [5]")&&
              LiveProfile407.Codes(p,true).Length==0&&LiveProfile407.Codes(p,false).Length==2,
              "stored212/521 do not override observed closed-loop state or fabricate current faults");
        p[64]=32;p[87]=0;p[77]=128;p[78]=0;
        check(LiveByteProfile.DescribeStates(p).Contains("регулирование выключено [0]")&&
              LiveProfile407.Codes(p,true)[0]==212&&LiveProfile407.LambdaRegulatorWord(p)==32768,
              "first-record212 transition retains disabled state and reset regulator");
        p[87]=4;p[52]=0;
        check(LiveByteProfile.DescribeStates(p).Contains("полная нагрузка из резервного режима [4]"),
              "road full-load excursion is not interpreted as closed-loop regulation");
        p[87]=255;
        check(LiveByteProfile.DescribeStates(p).Contains("состояние не расшифровано [255]"),
              "unseen lambda state does not inherit an invented diagnosis");
        // Road startup sample and moving peak: level is not an ignition correction.
        p=new byte[92];p[38]=12;p[42]=38;p[43]=0;p[50]=8;
        check(LiveEngineering.Values(p)[4]==8&&LiveByteProfile.ReadRaw("knock_0",p)==38,
              "startup level38 does not get subtracted from calculated angle8");
        p[38]=88;p[39]=45;p[42]=19;p[43]=15;p[50]=19;
        byte[] knockOriginal=(byte[])p.Clone();
        text=LiveFields.Describe(p,true,true);
        check(LiveEngineering.Values(p)[4]==19&&LiveByteProfile.ReadRaw("knock_4",p)==15&&
              text.Contains("УОЗ · расчёт ЭБУ")&&text.Contains("Детонация · уровень канала 0")&&
              text.Contains("Детонация · уровень канала 4")&&!text.Contains("Базовый угол"),
              "moving peak shows separate normalized levels and selected corrected ECU angle");
        check(BitConverter.ToString(p)==BitConverter.ToString(knockOriginal),"knock interpretation preserves all raw bytes");
        p[50]=252;
        check(LiveEngineering.Values(p)[4]==-4&&LiveByteProfile.ReadRaw("knock_0",p)==19,
              "negative road angle remains signed independently of knock channels");
        check(LiveEngineering.Metadata().Contains("isolated_knock_retard_not_identified_in_payload=true")&&
              !LiveEngineering.Metadata().Contains("angle_is_base_command"),
              "support metadata corrects old base-angle claim without inventing retard telemetry");
    }
}
