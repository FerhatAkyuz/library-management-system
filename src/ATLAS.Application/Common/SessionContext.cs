using ATLAS.Application.Abstractions;

namespace ATLAS.Application.Common;

/// <summary>Holds the signed-in user for the desktop session.</summary>
public sealed class SessionContext : ICurrentUser
{
    private HashSet<string> _roles = new(StringComparer.OrdinalIgnoreCase);
    public int? UserId { get; private set; }
    public string Username { get; private set; } = "";
    public string DisplayName { get; private set; } = "";
    public bool IsAuthenticated => UserId.HasValue;
    public IReadOnlyCollection<string> Roles => _roles;
    public bool IsInRole(string role) => _roles.Contains(role);

    public void SignIn(int userId, string username, string displayName, IEnumerable<string> roles)
    {
        UserId = userId; Username = username; DisplayName = displayName;
        _roles = new HashSet<string>(roles, StringComparer.OrdinalIgnoreCase);
    }

    public void SignOut()
    {
        UserId = null; Username = ""; DisplayName = "";
        _roles = new(StringComparer.OrdinalIgnoreCase);
    }
}
