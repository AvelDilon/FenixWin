using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Fenix52
{
    // Explicitly provisional conversions approved for display. Raw RX is never replaced.
    public static partial class LiveEngineering
    {
        private sealed class Field
        {
            public string Name,Unit,Formula,Format; public int SubstituteIndex;
            public Func<byte[],double> Read;
            public Field(string name,string unit,string formula,string format,int index,Func<byte[],double> read)
            { Name=name;Unit=unit;Formula=formula;Format=format;SubstituteIndex=index;Read=read; }
        }
        public static double[] Values(byte[] payload)
        {
            LiveProfile407.Validate(payload);var result=new double[fields.Length];
            for(int i=0;i<fields.Length;i++)result[i]=fields[i].Read(payload);
            return result;
        }
        public static string Describe(byte[] payload)
        {
            double[] values=Values(payload);var b=new StringBuilder();
            b.AppendLine("ПАРАМЕТРЫ");b.AppendLine();
            for(int i=0;i<fields.Length;i++) {
                Field f=fields[i];b.Append(f.Name.PadRight(22));
                b.Append("   "+values[i].ToString(f.Format,CultureInfo.GetCultureInfo("ru-RU")).PadLeft(7)+" "+f.Unit);
                if(f.SubstituteIndex>=0&&LiveProfile407.Substituted(payload,f.SubstituteIndex))b.Append(" [подмена ЭБУ]");
                b.AppendLine();
            }

            return b.ToString();
        }
        public static string Metadata()
        {
            var b=new StringBuilder("working_units_profile="+Revision+"; accepted_for_use=true; review_on_new_evidence=true; engineering_units_verified=false; ecu_match_verified=false; indexing=zero_based_payload; raw_rx_preserved=true");
            foreach(Field f in fields)b.Append("; "+f.Name+" ["+f.Unit+"]="+f.Formula);
            b.Append("; pressure_alternative_not_applied=raw*0.4; idle_target_temperature_table_verified=true; idle_target_intermediate_RR_RL_are_circular_not_logical_shifts=true; iac_percent_from_transmitted_high_byte=true; iac_missing_low_quantization_bound_percentage_points=0.391; angle_is_selected_ecu_command_with_mode_dependent_corrections=true; angle_not_measured_spark=true; isolated_knock_retard_not_identified_in_payload=true");
            b.Append("; "+LiveByteProfile.Metadata());
            return b.ToString();
        }
    }

    // Static data-flow findings from S103955407B, not a universal Fenix map.
    // Reproducible source: ROM-search-2026-12-08/extract_parameter_paths.py.
    public static partial class LiveProfile407
    {
        public static void Validate(byte[] payload)
        {
            if(payload==null||payload.Length!=92)throw new FormatException("Нужен полный кадр из 92 байтов.");
        }
        public static int Address(int index)
        {
            if(index<0||index>=92)throw new ArgumentOutOfRangeException("index");
            return addresses[index];
        }
        public static int DtcCode(int row,int bit)
        {
            if(row<0||row>=8||bit<0||bit>=8)throw new ArgumentOutOfRangeException();
            return dtc[row,bit];
        }
        public static int[] Codes(byte[] payload,bool conditions)
        {
            Validate(payload);var codes=new List<int>();int start=conditions?64:56;
            for(int row=0;row<8;row++)for(int bit=0;bit<8;bit++)
                if(dtc[row,bit]!=0&&(payload[start+row]&(1<<bit))!=0)codes.Add(dtc[row,bit]);
            codes.Sort();return codes.ToArray();
        }
        public static int LambdaRegulatorWord(byte[] payload)
        {
            return LiveByteProfile.ReadRaw("lambda_regulator",payload);
        }
        private static string CodeList(int[] codes)
        {
            if(codes.Length==0)return "известные флаги не выставлены";
            var names=new List<string>();foreach(int code in codes)names.Add(code.ToString());
            return String.Join(", ",names.ToArray());
        }
        public static string UnknownFlags(byte[] payload)
        {
            Validate(payload);var items=new List<string>();
            for(int bank=0;bank<2;bank++)for(int row=0;row<8;row++) {
                int known=0;for(int bit=0;bit<8;bit++)if(dtc[row,bit]!=0)known|=1<<bit;
                int index=56+8*bank+row,value=payload[index]&(~known&255);
                if(value!=0)items.Add("байт "+index+" = 0x"+value.ToString("X2"));
            }
            return String.Join("; ",items.ToArray());
        }
        public static string StateText(byte[] payload)
        {
            Validate(payload);var b=new StringBuilder();
            b.AppendLine("ПОДМЕНА ПОКАЗАНИЙ · по флагам прошивки");
            b.AppendLine("ОЖ: "+(Substituted(payload,30)?"ПОДСТАВНОЕ значение: расчёт от воздуха или raw185":"признак подмены не выставлен"));
            b.AppendLine("Воздух: "+(Substituted(payload,31)?"ПОДСТАВНОЕ значение: расчёт от ОЖ или raw96":"признак подмены не выставлен"));
            b.AppendLine("Дроссель: "+(Substituted(payload,32)?"ПОДСТАВНОЕ значение: raw"+TpsFallback:"признак подмены не выставлен"));
            b.AppendLine("Лямбда, признак ЭБУ: "+((payload[47]&8)!=0?"ниже порога":"не ниже порога")+" (байт 47, маска 08)");
            if((payload[56]&payload[64]&32)!=0)b.AppendLine("Лямбда: выставлены парные флаги 212; признак смеси ненадёжен.");
            b.AppendLine();
            b.AppendLine("DTC · сохранённые флаги*: "+CodeList(Codes(payload,false)));
            b.AppendLine("DTC · флаги условий*: "+CodeList(Codes(payload,true)));
            string unknown=UnknownFlags(payload);if(unknown.Length>0)b.AppendLine("Нерасшифрованные биты: "+unknown);
            b.AppendLine("* Статический разбор ROM. Это не отдельный ответ диагностики; нули не доказывают исправность.");
            return b.ToString();
        }
        public static string EvidenceText(byte[] payload)
        {
            Validate(payload);var b=new StringBuilder();
            b.AppendLine("decoder_revision="+Revision+"; rom_sha256="+RomSha256);
            b.AppendLine(LiveEngineering.Metadata());
            b.AppendLine("profile_selection=ui_default_or_user; ecu_match_verified=false; engineering_units_verified=false; frame_atomicity_unknown=true");
            b.AppendLine("lambda_compare_threshold_raw="+LambdaThreshold+"; threshold_source=ROM805C; comparator_source=R130.mask08");
            b.AppendLine("Fallback flags are a snapshot of branch conditions, not proof of sensor validity or atomic updates.");
            b.AppendLine("DTC lifecycle: first bank retained by condition-clear path; second bank cleared. Persistence/debounce not hardware verified.");
            foreach(bool conditions in new bool[]{false,true})foreach(int code in Codes(payload,conditions))
                b.AppendLine((conditions?"condition: ":"latched: ")+FaultCatalog.Describe(code));
            b.AppendLine("FULL PAYLOAD MAP / zero-based index / RAM-or-ROM address / raw decimal / raw hex");
            for(int i=0;i<92;i++)b.AppendLine(i.ToString("D2")+" / "+addresses[i].ToString("X4")+" / "+payload[i].ToString("D3")+" / "+payload[i].ToString("X2")+" / "+LiveByteProfile.Name(i));
            return b.ToString();
        }
    }
}
