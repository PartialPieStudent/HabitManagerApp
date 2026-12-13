using Habits.Shared;

namespace Habits.Web.Services;

public static class ScheduleText
{
    public static IReadOnlyList<DayOfWeek> Week { get; } = new[]
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    };

    public static string Format(HabitDto habit) => habit.Frequency switch
    {
        RecurrenceFrequencyDto.Daily => "Katru dienu",
        RecurrenceFrequencyDto.Weekly =>
            "Nedēļā: " + string.Join(", ", habit.DaysOfWeek.OrderBy(SortKey).Select(ShortName)),
        _ => "—"
    };

    public static string ShortName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Pr",
        DayOfWeek.Tuesday => "Ot",
        DayOfWeek.Wednesday => "Tr",
        DayOfWeek.Thursday => "Ce",
        DayOfWeek.Friday => "Pk",
        DayOfWeek.Saturday => "Se",
        DayOfWeek.Sunday => "Sv",
        _ => day.ToString()
    };

    private static int SortKey(DayOfWeek day) => day == DayOfWeek.Sunday ? 7 : (int)day;
}
