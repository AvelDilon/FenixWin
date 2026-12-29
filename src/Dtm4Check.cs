using System;
using System.Collections.ObjectModel;

namespace Fenix52
{
    // VCC-018237 pp. 2–3. This list is the entire transmission allowlist.
    // No raw user input, speed commands, DTM3 sequence or automatic cycling.
    internal sealed class Dtm4Check
    {
        internal readonly string Code, Name, Observe, Caution;
        private Dtm4Check(string code,string name,string observe,string caution)
        {
            if(code.Length!=3||code.Trim('1','2','3','4','5').Length!=0)
                throw new ArgumentException("Недопустимый код DTM4.");
            Code=code;Name=name;Observe=observe;Caution=caution;
        }
        internal string DisplayCode { get {return Code.Insert(2,"-").Insert(1,"-");} }
        internal string Tag { get {return "DTM4="+Code+"; component="+Name;} }
        public override string ToString(){return Name+"   ·   "+DisplayCode;}

        private const string Fuel="При течи или запахе бензина выключите зажигание. Исключите огонь и искры.";
        private const string Fan="Перед запуском уберите инструмент от вентилятора.";
        private static Dtm4Check Injector(string code,string cylinder)
        {
            return new Dtm4Check(code,"Форсунка цилиндра "+cylinder,
                "Слушайте щелчки форсунки № "+cylinder+". Возможна подача топлива в цилиндр.",
                "Не повторяйте впрыск подряд. "+Fuel);
        }
        // V70 MY1998 B5252S with A/C. No secondary air, EGR or ECM fan tests without fitment evidence.
        internal static readonly ReadOnlyCollection<Dtm4Check> All=Array.AsReadOnly(new[]{
            new Dtm4Check("223","Клапан холостого хода","Слушайте клапан ХХ возле дросселя.","Щелчок не подтверждает полный ход клапана."),
            new Dtm4Check("514","Вентилятор радиатора · малая скорость","С расстояния проверьте запуск вентилятора на малой скорости.",Fan),
            new Dtm4Check("515","Вентилятор радиатора · высокая скорость","С расстояния проверьте запуск вентилятора на высокой скорости.",Fan),
            new Dtm4Check("342","Реле кондиционера","Слушайте щелчок реле кондиционера.","Держитесь в стороне от муфты компрессора и ремней."),
            new Dtm4Check("222","Главное реле","Слушайте щелчок главного реле.","Дождитесь завершения проверки перед следующим включением зажигания."),
            new Dtm4Check("343","Реле бензонасоса","Слушайте реле и гул насоса со стороны бака.",Fuel),
            Injector("115","1"),Injector("125","2"),Injector("135","3"),Injector("145","4"),Injector("155","5"),
        });
    }
}
