namespace StudentJournal.Services;

/// <summary>Мелкие помощники для вывода на страницах.</summary>
public static class Ui
{
    public static string Plural(int n, string one, string few, string many)
    {
        var a = Math.Abs(n) % 100;
        var b = a % 10;
        return a is > 10 and < 20 ? many : b == 1 ? one : b is >= 2 and <= 4 ? few : many;
    }

    public static string Count(int n, string one, string few, string many) => $"{n} {Plural(n, one, few, many)}";

    public static string Initials(string name) =>
        string.Concat(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => p[0]));

    public static string Num(decimal? v, string format = "0.00") => v.HasValue ? v.Value.ToString(format) : "—";

    public static string Percent(decimal? v) => v.HasValue ? v.Value.ToString("0.0") + "%" : "—";

    public static string ControlName(Models.ControlType t) => t switch
    {
        Models.ControlType.Exam => "Экзамен",
        Models.ControlType.Credit => "Зачёт",
        _ => "Диф. зачёт"
    };

    public static string ControlTone(Models.ControlType t) => t switch
    {
        Models.ControlType.Exam => "primary",
        Models.ControlType.Credit => "neutral",
        _ => "warning"
    };

    public static string LessonName(Models.LessonType t) => t switch
    {
        Models.LessonType.Lecture => "Лекция",
        Models.LessonType.Practice => "Практика",
        Models.LessonType.Lab => "Лабораторная",
        Models.LessonType.Test => "Контрольная",
        _ => "Экзамен"
    };

    public static string GradeTone(int g) => g switch { 5 => "success", 4 => "primary", 3 => "warning", _ => "danger" };

    public static string RiskReason(StudentCard card) => card.Reason switch
    {
        "Пропуски" => $"пропуски без уважительной причины — {card.UnexcusedPercent:0}% (порог {card.Threshold:0}%)",
        "Низкий балл" => "средний балл ниже порога",
        _ => "слишком много неудовлетворительных оценок"
    };
}
