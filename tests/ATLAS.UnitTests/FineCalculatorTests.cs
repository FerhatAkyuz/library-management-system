using ATLAS.Domain.Services;
using Xunit;

namespace ATLAS.UnitTests;

public class FineCalculatorTests
{
    private static readonly DateTime Due = new(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ReturnedOnTime_NoFine() =>
        Assert.Equal(0m, FineCalculator.Calculate(Due, Due.AddHours(-1), 1.5m));

    [Fact]
    public void OneDayLate_ChargesOneDay() =>
        Assert.Equal(1.5m, FineCalculator.Calculate(Due, Due.AddDays(1), 1.5m));

    [Fact]
    public void PartialDay_CountsAsWholeDay() =>
        Assert.Equal(3.0m, FineCalculator.Calculate(Due, Due.AddHours(30), 1.5m));

    [Fact]
    public void GracePeriod_IsSubtracted() =>
        Assert.Equal(1.5m, FineCalculator.Calculate(Due, Due.AddDays(3), 1.5m, graceDays: 2));

    [Fact]
    public void InsideGrace_NoFine() =>
        Assert.Equal(0m, FineCalculator.Calculate(Due, Due.AddDays(2), 1.5m, graceDays: 2));

    [Fact]
    public void Cap_IsApplied() =>
        Assert.Equal(10m, FineCalculator.Calculate(Due, Due.AddDays(100), 1m, maxFine: 10m));

    [Fact]
    public void NegativeRate_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => FineCalculator.Calculate(Due, Due.AddDays(1), -1m));
}
