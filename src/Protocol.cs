using System;
using System.Collections.Generic;

namespace Fenix52
{
    public static class RuntimeInfo
    {
        public static string Architecture { get { return IntPtr.Size == 8 ? "x64" : "x86"; } }
    }
    // Nominal timing profile inferred from Autocom FIRMCDP.H86, handler 0x3B450.
    // NOT a hardware-qualified profile. See Firmware-analysis.txt.
    public static class Profile
    {
        // Volvo Fenix DTM1: complete read cycle, >5 s, ECU active indication, >5 s.
        // Limits below bound a failed exchange; they are not measured ECU specifications.
        public const int EraseHoldMs = 5500;
        public const int EraseResponseTimeoutMs = 10000;
        public const int RequestLowMs = 500;
        public const int RequestHighMs = 500;
        public const int FirstExtraWaitMs = 500;
        public const int BetweenRequestsMs = 700;
        public const int DigitGapMs = 2000;
        public const int FirstPulseTimeoutMs = 5000;
        // Additional integrity checks of our decoder; not factory tolerances.
        public const int MinimumPulseMs = 200;
        public const int MaximumPulseMs = 1500;
        public const int MaximumPollGapMs = 100;
        public const int MaximumRequests = 16;
        public static readonly HashSet<int> KnownCodes = new HashSet<int>(new int[] {
            111,112,113,115,121,122,123,125,131,132,135,143,144,145,152,155,
            212,221,222,223,225,231,235,243,311,314,323,342,343,432,433,442,
            512,513,514,515,521,523,524 });
    }

    public sealed class DtcEraseResult
    {
        public string Module;
        public bool BeforeRead,Attempted,CommandCompleted,Rejected,AfterRead,NoCodesAfter;
        public readonly List<string> Before=new List<string>(),After=new List<string>();
        public string StatusCode { get {
            if(!Attempted)return "CLEAR-NOT-SENT";
            if(Rejected)return "CLEAR-REJECTED";
            if(!CommandCompleted||!AfterRead)return "CLEAR-UNKNOWN";
            return NoCodesAfter?"CLEAR-VERIFIED":"CLEAR-REMAIN";
        } }
        public string Summary { get {
            switch(StatusCode){
                case "CLEAR-NOT-SENT":return "Стирание не отправлено.";
                case "CLEAR-REJECTED":return "Блок отклонил стирание.";
                case "CLEAR-VERIFIED":
                        if(Module=="ABS")return "Память ABS пуста. После поездки проверьте коды снова.";
                        if(Module=="Двигатель Fenix 5.2")return "Память двигателя пуста. Повторите чтение после работы двигателя.";
                        return "После стирания ошибки не обнаружены.";
                case "CLEAR-REMAIN":return "После стирания ошибки остаются или появились снова.";
                default:return "Результат стирания не подтверждён. Повторная команда автоматически не отправлялась.";
            }
        } }
        public string Text() { return Module+" · "+StatusCode+"\r\n"+Summary+
            "\r\nДо: "+(BeforeRead?(Before.Count==0?"нет кодов":String.Join(", ",Before)):"полный список не получен")+
            "\r\nПосле: "+(AfterRead?(After.Count==0?"нет кодов":String.Join(", ",After)):"полный список не получен")+
            "\r\nattempted="+Attempted+"; command_completed="+CommandCompleted+"; rejected="+Rejected+"; reread_completed="+AfterRead; }
    }

    // Input: monotonic millisecond samples; high=true means released diagnostic line.
    // Requires the final quiet interval in the input. EOF is never interpreted as a digit.
    public sealed class PulseDecoder
    {
        private double lastTime = -1, lowStart, highStart, digitStart;
        private bool previousHigh = true, started;
        private int count;
        private readonly List<int> digits = new List<int>();
        public int? Code { get; private set; }
        public string Error { get; private set; }
        public int DigitCount { get { return digits.Count; } }
        public void Feed(double ms, bool high)
        {
            if (Double.IsNaN(ms) || Double.IsInfinity(ms) || ms < 0 || ms < lastTime)
                throw new ArgumentException("Время отсчётов должно возрастать.");
            if (Error != null || Code.HasValue) return;
            if (!started) {
                started = true; digitStart = ms; highStart = ms;
                if (!high) { Error = "Приём начат внутри импульса: неполная запись."; return; }
            }
            // Close a group BEFORE handling a falling edge after a long quiet interval.
            if (previousHigh && count > 0 && ms - highStart >= Profile.DigitGapMs) {
                digits.Add(count); count = 0; digitStart = highStart + Profile.DigitGapMs;
                if (digits.Count == 3) {
                    Code = digits[0] * 100 + digits[1] * 10 + digits[2];
                    return;
                }
            }
            if (previousHigh && count == 0 && ms - digitStart > Profile.FirstPulseTimeoutMs) {
                Error = "Нет следующего импульса в пределах тайм-аута."; return;
            }
            if (!high && previousHigh) lowStart = ms;
            if (high && !previousHigh) {
                double width = ms - lowStart;
                if (width < Profile.MinimumPulseMs || width > Profile.MaximumPulseMs) {
                    Error = "Недопустимая длительность импульса: " + width.ToString("F1") + " мс.";
                    return;
                }
                count++; highStart = ms;
                if (count > 9) { Error = "Больше девяти импульсов в одной цифре."; return; }
            }
            if (!high && ms - lowStart > Profile.MaximumPulseMs) {
                Error = "Диагностическая линия слишком долго удерживается в нуле."; return;
            }
            previousHigh = high; lastTime = ms;
        }
    }

    public sealed class CodeCycle
    {
        private readonly List<int> codes = new List<int>();
        public IList<int> Codes { get { return codes.AsReadOnly(); } }
        public bool Complete { get; private set; }
        public void Accept(int code)
        {
            if (Complete) throw new InvalidOperationException("Цикл уже завершён.");
            if (!Profile.KnownCodes.Contains(code))
                throw new InvalidOperationException("Код " + code + " отсутствует в таблице Fenix ACP. Сохраните запись для проверки.");
            if(codes.Count>0 && (code==111 || codes.Contains(111)) && code!=codes[0])
                throw new InvalidOperationException("Ответ 111 противоречит кодам неисправностей в том же цикле. Сохраните запись; результат не подтверждён.");
            if (codes.Count > 0 && code == codes[0]) { Complete = true; return; }
            if (codes.Contains(code)) throw new InvalidOperationException("Повтор кода до возврата к первому: неполный цикл.");
            codes.Add(code);
        }
    }
}
