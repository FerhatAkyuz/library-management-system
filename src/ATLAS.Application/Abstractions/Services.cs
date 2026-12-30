namespace ATLAS.Application.Abstractions;

public interface IClock { DateTime UtcNow { get; } }

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

/// <summary>The signed-in user of the current desktop session.</summary>
public interface ICurrentUser
{
    int? UserId { get; }
    string Username { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(string role);
}
