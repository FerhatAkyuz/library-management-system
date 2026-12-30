using System.Globalization;
using ATLAS.Application.Abstractions;
using ATLAS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Settings;

public static class SettingKeys
{
    public const string LoanPeriodDays = "LoanPeriodDays";
    public const string MaxActiveLoans = "MaxActiveLoansPerMember";
    public const string MaxRenewals = "MaxRenewals";
    public const string FineDailyRate = "FineDailyRate";
    public const string FineGraceDays = "FineGraceDays";
    public const string FineMaxAmount = "FineMaxAmount";
    public const string BlockLoansAboveUnpaidFines = "BlockLoansAboveUnpaidFines";
    public const string ReservationHoldDays = "ReservationHoldDays";
}

public sealed class SettingsService(IAtlasDbContext db, IClock clock)
{
    public static readonly IReadOnlyDictionary<string, string> Defaults = new Dictionary<string, string>
    {
        [SettingKeys.LoanPeriodDays] = "14",
        [SettingKeys.MaxActiveLoans] = "5",
        [SettingKeys.MaxRenewals] = "2",
        [SettingKeys.FineDailyRate] = "0.50",
        [SettingKeys.FineGraceDays] = "0",
        [SettingKeys.FineMaxAmount] = "50.00",
        [SettingKeys.BlockLoansAboveUnpaidFines] = "20.00",
        [SettingKeys.ReservationHoldDays] = "3",
    };

    public async Task<string> GetAsync(string key, CancellationToken ct = default)
    {
        var row = await db.ApplicationSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key, ct);
        return row?.Value ?? Defaults[key];
    }

    public async Task<int> GetIntAsync(string key, CancellationToken ct = default) =>
        int.Parse(await GetAsync(key, ct), CultureInfo.InvariantCulture);

    public async Task<decimal> GetDecimalAsync(string key, CancellationToken ct = default) =>
        decimal.Parse(await GetAsync(key, ct), CultureInfo.InvariantCulture);

    public async Task<Dictionary<string, string>> GetAllAsync(CancellationToken ct = default)
    {
        var stored = await db.ApplicationSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        return Defaults.ToDictionary(d => d.Key, d => stored.TryGetValue(d.Key, out var v) ? v : d.Value);
    }

    /// <summary>Validates and stores a setting. Numeric settings must be non-negative.</summary>
    public async Task<Common.Result> SetAsync(string key, string value, CancellationToken ct = default)
    {
        if (!Defaults.ContainsKey(key)) return Common.Result.Fail("Unknown setting.");
        if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number) || number < 0)
            return Common.Result.Fail("Value must be a non-negative number (use '.' as decimal separator).");

        var row = await db.ApplicationSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (row is null) db.ApplicationSettings.Add(new ApplicationSetting { Key = key, Value = number.ToString(CultureInfo.InvariantCulture), UpdatedAtUtc = clock.UtcNow });
        else { row.Value = number.ToString(CultureInfo.InvariantCulture); row.UpdatedAtUtc = clock.UtcNow; }
        await db.SaveChangesAsync(ct);
        return Common.Result.Ok();
    }
}
