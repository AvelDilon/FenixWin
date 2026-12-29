using System;
using System.Collections.Generic;
using System.Text;

[assembly: System.Reflection.AssemblyVersion(Fenix52.WorkflowReport.Version + ".0")]
[assembly: System.Reflection.AssemblyFileVersion(Fenix52.WorkflowReport.Version + ".0")]
[assembly: System.Reflection.AssemblyInformationalVersion(Fenix52.WorkflowReport.Version)]

namespace Fenix52
{
    public sealed class WorkflowEvent
    {
        public string Code, State, Title, Actual, Next;
        public DateTime Utc;
        public int Attempt;
    }
    public sealed class WorkflowReport
    {
        public const string Version="2.3.0";
        public readonly string Id=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6);
        public readonly List<WorkflowEvent> Events=new List<WorkflowEvent>();
        public readonly StringBuilder Technical=new StringBuilder();
        public int Attempt { get; private set; }
        public string Mode="ожидание", Device="не выбран", CsvPath="не создан";
        public WorkflowEvent Current { get { return Events.Count==0?null:Events[Events.Count-1]; } }
        public void Begin(string mode) { Attempt++;Mode=mode;CsvPath="не создан"; }
        public WorkflowEvent Record(string code,string state,string title,string actual,string next)
        {
            var e=new WorkflowEvent { Code=code,State=state,Title=title,Actual=actual,Next=next,Utc=DateTime.UtcNow,Attempt=Attempt };
            Events.Add(e);if(EvidenceSession.Active!=null)EvidenceSession.Active.Event(code,"report="+Id+"; attempt="+Attempt+"; "+state+"; "+title+"; "+actual+"; next="+next);return e;
        }
        public string ToText()
        {
            var b=new StringBuilder();
            b.AppendLine("FENIX52 SUPPORT REPORT / schema 1");
            b.AppendLine("report_id: "+Id);b.AppendLine("app_version: "+Version+"; architecture: "+RuntimeInfo.Architecture);
            b.AppendLine("os: "+Environment.OSVersion+"; clr: "+Environment.Version);
            b.AppendLine("attempt: "+Attempt+"; mode: "+Mode);b.AppendLine("device: "+Device);
            b.AppendLine("profile: nominal/unqualified; request_low_ms="+Profile.RequestLowMs+"; request_high_ms="+Profile.RequestHighMs+"; digit_gap_ms="+Profile.DigitGapMs+"; first_pulse_timeout_ms="+Profile.FirstPulseTimeoutMs+"; max_poll_gap_ms="+Profile.MaximumPollGapMs);
            b.AppendLine("physical_line_verified_by_program: false");b.AppendLine("csv: "+CsvPath);
            if(Current!=null) { b.AppendLine("CURRENT / "+Current.Code+" / "+Current.State); b.AppendLine("title: "+Current.Title);b.AppendLine("actual: "+Current.Actual);b.AppendLine("next: "+Current.Next); }
            b.AppendLine("\nTIMELINE (UTC)");
            foreach(var e in Events) { b.AppendLine(e.Utc.ToString("o")+" | attempt "+e.Attempt+" | "+e.Code+" | "+e.State+" | "+e.Title);b.AppendLine("  actual: "+e.Actual);b.AppendLine("  next: "+e.Next); }
            b.AppendLine("\nTECHNICAL EVIDENCE / exceptions / raw values");b.Append(Technical);
            return b.ToString();
        }
    }
}
