using ATLAS.Application.Auth;
using ATLAS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ATLAS.UnitTests;

public class AuthServiceTests
{
    private static async Task<TestHost> HostWithUserAsync()
    {
        var h = new TestHost();
        h.Db.Users.RemoveRange(h.Db.Users); await h.Db.SaveChangesAsync();
        h.Session.SignOut();
        var r = await h.Auth.CreateInitialAdministratorAsync("admin", "Admin", "admin@example.com", "Passw0rd!x");
        Assert.True(r.Success, r.Error);
        return h;
    }

    [Fact]
    public async Task Login_Succeeds_WithCorrectPassword()
    {
        using var h = await HostWithUserAsync();
        var r = await h.Auth.LoginAsync("admin", "Passw0rd!x");
        Assert.True(r.Success);
        Assert.Contains(RoleNames.Administrator, r.Value!.Roles);
        Assert.True(h.Session.IsAuthenticated);
    }

    [Fact]
    public async Task Login_WrongPassword_GivesGenericMessage()
    {
        using var h = await HostWithUserAsync();
        var wrong = await h.Auth.LoginAsync("admin", "nope");
        var unknown = await h.Auth.LoginAsync("ghost", "nope");
        Assert.False(wrong.Success);
        Assert.Equal(wrong.Error, unknown.Error);
    }

    [Fact]
    public async Task Login_LocksAccount_AfterFiveFailures_ThenUnlocksAfterTimeout()
    {
        using var h = await HostWithUserAsync();
        for (var i = 0; i < AuthService.MaxFailedAttempts; i++) await h.Auth.LoginAsync("admin", "bad");
        var blocked = await h.Auth.LoginAsync("admin", "Passw0rd!x");
        Assert.False(blocked.Success);
        Assert.Contains("locked", blocked.Error!, StringComparison.OrdinalIgnoreCase);

        h.Clock.Advance(AuthService.LockoutDuration + TimeSpan.FromMinutes(1));
        Assert.True((await h.Auth.LoginAsync("admin", "Passw0rd!x")).Success);
    }

    [Fact]
    public async Task InitialAdministrator_CanOnlyBeCreatedOnce()
    {
        using var h = await HostWithUserAsync();
        var again = await h.Auth.CreateInitialAdministratorAsync("second", "Second", "s@example.com", "Passw0rd!x");
        Assert.False(again.Success);
    }

    [Theory]
    [InlineData("short1")]
    [InlineData("alllettersnodigit")]
    [InlineData("12345678")]
    public void PasswordPolicy_RejectsWeakPasswords(string pw) => Assert.NotNull(PasswordPolicy.Validate(pw));

    [Fact]
    public async Task PasswordHash_IsNotStoredInPlainText_AndNotInAudit()
    {
        using var h = await HostWithUserAsync();
        var user = await h.Db.Users.FirstAsync();
        Assert.DoesNotContain("Passw0rd", user.PasswordHash);
        Assert.StartsWith("$2", user.PasswordHash);
        Assert.DoesNotContain(await h.Db.AuditLogs.ToListAsync(), a => a.Details.Contains("Passw0rd") || a.Details.Contains(user.PasswordHash));
    }

    [Fact]
    public async Task NonAdmin_CannotCreateUsers()
    {
        using var h = new TestHost();
        var r = await h.Auth.CreateUserAsync("bob", "Bob", "bob@example.com", "Passw0rd!x", [RoleNames.Staff]);
        Assert.False(r.Success);
    }
}
