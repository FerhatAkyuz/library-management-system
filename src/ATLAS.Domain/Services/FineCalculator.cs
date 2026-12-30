namespace ATLAS.Domain.Services;

/// <summary>Pure fine calculation. Money is always <see cref="decimal"/>.</summary>
public static class FineCalculator
{
    /// <summary>
    /// Fine = whole overdue days after the grace period, multiplied by the daily rate.
    /// Returns 0 when returned on time or inside the grace period.
    /// </summary>
    public static decimal Calculate(DateTime dueAtUtc, DateTime returnedAtUtc, decimal dailyRate, int graceDays = 0, decimal? maxFine = null)
    {
        if (dailyRate < 0) throw new ArgumentOutOfRangeException(nameof(dailyRate));
        if (graceDays < 0) throw new ArgumentOutOfRangeException(nameof(graceDays));

        var overdue = returnedAtUtc - dueAtUtc;
        if (overdue <= TimeSpan.Zero) return 0m;

        var days = (int)Math.Ceiling(overdue.TotalDays) - graceDays;
        if (days <= 0) return 0m;

        var fine = Math.Round(days * dailyRate, 2, MidpointRounding.AwayFromZero);
        return maxFine is { } cap && fine > cap ? cap : fine;
    }
}
