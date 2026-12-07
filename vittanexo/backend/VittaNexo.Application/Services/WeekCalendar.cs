namespace VittaNexo.Application.Services;

/// <summary>
/// Semana de segunda a domingo no fuso America/Sao_Paulo (regra aprovada do MVP).
/// </summary>
public static class WeekCalendar
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    /// <summary>Segunda-feira 00:00 da semana que contém a data informada.</summary>
    public static DateTime StartOfWeek(DateTime date)
    {
        var daysSinceMonday = ((int)date.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        return date.Date.AddDays(-daysSinceMonday);
    }

    /// <summary>Data e hora atuais no fuso de São Paulo.</summary>
    public static DateTime Now(DateTime utcNow) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), SaoPaulo);

    /// <summary>Data de hoje no fuso de São Paulo.</summary>
    public static DateTime Today(DateTime utcNow) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), SaoPaulo).Date;
}
