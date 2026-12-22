using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Steampower;

/// <summary>Нормализованный период отчёта для БД, кэша и пользовательского интерфейса.</summary>
public record ReportPeriod(DateTime Date, ArchivePeriod Choice)
{
    public string Label => Choice.GetDescription();

    private static readonly TimeSpan ReadingTime = new(23, 56, 0);

    public (DateTime Start, DateTime End, DateTime Power) GetInputDates()
    {
        var first = new DateTime(Date.Year, Date.Month, 1);
        var offset = Choice switch
        {
            ArchivePeriod.FirstDecade => 0,
            ArchivePeriod.SecondDecade => 10,
            _ => 20
        };
        return (first.AddDays(-1) + ReadingTime, Date.Date + ReadingTime, first.AddDays(offset));
    }

    internal static bool IsEnergyInputDate(DateTime date)
    {
        var offset = HistoricalOffset(date.Date);
        return date.TimeOfDay == ReadingTime && (date.Day == 10 - offset || date.Day == 20 - offset
            || date.Day == DateTime.DaysInMonth(date.Year, date.Month));
    }

    private static int HistoricalOffset(DateTime date) => date <= new DateTime(2020, 2, 1) ? 1 : 0;

    public bool IsCompleted(DateTime today) =>
        Date != default && Date < today.Date && Enum.IsDefined(Choice)
        && Resolve(Date, Choice, today) == this;

    public static ReportPeriod Current(DateTime today) => today.Day switch
    {
        < 11 => new(new DateTime(today.Year, today.Month, 1).AddDays(-1), ArchivePeriod.Monthly),
        < 21 => new(new DateTime(today.Year, today.Month, 10), ArchivePeriod.FirstDecade),
        _ => new(new DateTime(today.Year, today.Month, 20), ArchivePeriod.SecondDecade)
    };

    public static DateTime ResolveDate(DateTime selectedDate, ArchivePeriod choice, DateTime today) =>
        Resolve(selectedDate, choice, today).Date;

    public static ReportPeriod Resolve(DateTime selectedDate, ArchivePeriod choice, DateTime today)
    {
        var experiment = HistoricalOffset(selectedDate);
        if (selectedDate.Month == today.Month && selectedDate.Year == today.Year)
        {
            if (today.Day < 11) choice = ArchivePeriod.Monthly;
            else if (today.Day < 21 && choice is ArchivePeriod.Monthly or ArchivePeriod.SecondDecade) choice = ArchivePeriod.FirstDecade;
            else if (today.Day >= 21 && choice == ArchivePeriod.Monthly) choice = ArchivePeriod.SecondDecade;
        }
        else if (selectedDate.Month is 7 or 8) choice = ArchivePeriod.Monthly;

        var date = choice switch
        {
            ArchivePeriod.FirstDecade => new DateTime(selectedDate.Year, selectedDate.Month, 10 - experiment),
            ArchivePeriod.SecondDecade => new DateTime(selectedDate.Year, selectedDate.Month, 20 - experiment),
            _ => selectedDate.Month == today.Month && selectedDate.Year == today.Year
                ? new DateTime(selectedDate.Year, selectedDate.Month, 1).AddDays(-1)
                : new DateTime(selectedDate.Year, selectedDate.Month, DateTime.DaysInMonth(selectedDate.Year, selectedDate.Month))
        };
        return new ReportPeriod(date, choice);
    }
}
