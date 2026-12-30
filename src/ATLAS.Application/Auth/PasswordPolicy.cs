namespace ATLAS.Application.Auth;

public static class PasswordPolicy
{
    public const int MinLength = 8;

    /// <summary>Returns null when valid, otherwise a user-facing message.</summary>
    public static string? Validate(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinLength)
            return $"Password must be at least {MinLength} characters.";
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            return "Password must contain at least one letter and one digit.";
        return null;
    }
}
