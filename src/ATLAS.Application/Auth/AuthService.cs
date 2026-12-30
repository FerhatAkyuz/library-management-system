using ATLAS.Application.Abstractions;
using ATLAS.Application.Common;
using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Auth;

public sealed record AuthenticatedUser(int Id, string Username, string DisplayName, IReadOnlyList<string> Roles);

public sealed class AuthService(IAtlasDbContext db, IPasswordHasher hasher, IClock clock, SessionContext session, AuditWriter audit)
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private const string GenericFailure = "Invalid username or password.";

    public Task<bool> HasAnyUserAsync(CancellationToken ct = default) => db.Users.AnyAsync(ct);

    public async Task<Result<AuthenticatedUser>> LoginAsync(string username, string password, CancellationToken ct = default)
    {
        username = (username ?? "").Trim();
        var user = await db.Users.Include(u => u.UserRoles).ThenInclude(r => r.Role)
            .FirstOrDefaultAsync(u => u.Username == username, ct);
        var now = clock.UtcNow;

        if (user is null || !user.IsActive)
        {
            audit.Add("LoginFailed", "User", null, $"Unknown or inactive user '{Truncate(username)}'.", username);
            await db.SaveChangesAsync(ct);
            return Result<AuthenticatedUser>.Fail(GenericFailure);
        }

        if (user.LockoutEndUtc is { } end && end > now)
        {
            audit.Add("LoginBlocked", "User", user.Id, "Login attempt while locked out.", user.Username, user.Id);
            await db.SaveChangesAsync(ct);
            var minutes = (int)Math.Ceiling((end - now).TotalMinutes);
            return Result<AuthenticatedUser>.Fail($"Account is locked. Try again in {minutes} minute(s).");
        }

        if (!hasher.Verify(password ?? "", user.PasswordHash))
        {
            user.FailedLoginCount++;
            var locked = user.FailedLoginCount >= MaxFailedAttempts;
            if (locked) { user.LockoutEndUtc = now + LockoutDuration; user.FailedLoginCount = 0; }
            audit.Add(locked ? "AccountLocked" : "LoginFailed", "User", user.Id, "Wrong password.", user.Username, user.Id);
            await db.SaveChangesAsync(ct);
            return Result<AuthenticatedUser>.Fail(locked ? "Too many failed attempts. Account locked for 15 minutes." : GenericFailure);
        }

        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        user.LastLoginUtc = now;
        var roles = user.UserRoles.Select(r => r.Role.Name).ToList();
        session.SignIn(user.Id, user.Username, user.DisplayName, roles);
        audit.Add("Login", "User", user.Id, "Signed in.");
        await db.SaveChangesAsync(ct);
        return Result<AuthenticatedUser>.Ok(new AuthenticatedUser(user.Id, user.Username, user.DisplayName, roles));
    }

    public async Task LogoutAsync(CancellationToken ct = default)
    {
        if (session.IsAuthenticated)
        {
            audit.Add("Logout", "User", session.UserId, "Signed out.");
            await db.SaveChangesAsync(ct);
        }
        session.SignOut();
    }

    /// <summary>First-run only: creates the initial Administrator. Fails once any user exists.</summary>
    public async Task<Result> CreateInitialAdministratorAsync(string username, string displayName, string email, string password, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(ct)) return Result.Fail("Setup has already been completed.");
        return await CreateUserCoreAsync(username, displayName, email, password, [RoleNames.Administrator], ct, auditAsSystem: true);
    }

    public async Task<Result> CreateUserAsync(string username, string displayName, string email, string password, IEnumerable<string> roles, CancellationToken ct = default)
    {
        if (!session.IsInRole(RoleNames.Administrator)) return Result.Fail("Only administrators can create users.");
        return await CreateUserCoreAsync(username, displayName, email, password, roles, ct, auditAsSystem: false);
    }

    private async Task<Result> CreateUserCoreAsync(string username, string displayName, string email, string password, IEnumerable<string> roles, CancellationToken ct, bool auditAsSystem)
    {
        username = (username ?? "").Trim(); displayName = (displayName ?? "").Trim(); email = (email ?? "").Trim();
        if (username.Length < 3) return Result.Fail("Username must be at least 3 characters.");
        if (displayName.Length == 0) return Result.Fail("Display name is required.");
        if (!email.Contains('@')) return Result.Fail("A valid email is required.");
        var pwError = PasswordPolicy.Validate(password);
        if (pwError is not null) return Result.Fail(pwError);
        if (await db.Users.AnyAsync(u => u.Username == username || u.Email == email, ct)) return Result.Fail("Username or email already in use.");

        var roleNames = roles.Distinct().ToList();
        var roleEntities = await db.Roles.Where(r => roleNames.Contains(r.Name)).ToListAsync(ct);
        if (roleEntities.Count == 0 || roleEntities.Count != roleNames.Count) return Result.Fail("At least one valid role is required.");

        var user = new User { Username = username, DisplayName = displayName, Email = email, PasswordHash = hasher.Hash(password), IsActive = true };
        foreach (var r in roleEntities) user.UserRoles.Add(new UserRole { Role = r });
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        audit.Add("UserCreated", "User", user.Id, $"User '{username}' created with roles {string.Join(", ", roleNames)}.",
            auditAsSystem ? "setup" : null, auditAsSystem ? user.Id : null);
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct = default)
    {
        if (!session.IsAuthenticated) return Result.Fail("Not signed in.");
        var user = await db.Users.FirstAsync(u => u.Id == session.UserId, ct);
        if (!hasher.Verify(currentPassword ?? "", user.PasswordHash)) return Result.Fail("Current password is incorrect.");
        var pwError = PasswordPolicy.Validate(newPassword);
        if (pwError is not null) return Result.Fail(pwError);
        user.PasswordHash = hasher.Hash(newPassword);
        audit.Add("PasswordChanged", "User", user.Id, "Password changed.");
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    private static string Truncate(string s) => s.Length > 60 ? s[..60] : s;
}
