using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Banking.Platform.Identity.SignIn;

/// <summary>
/// Bound from <c>Authentication:LocalSignIn</c>. The bank's own email/password sign-in, issuing short-lived HS256
/// access tokens. The signing key is a secret (user secrets, environment or key vault), at least 32 bytes.
/// </summary>
public sealed class LocalSignInOptions
{
    public const string SectionName = "Authentication:LocalSignIn";

    public bool Enabled { get; set; } = true;

    public string Issuer { get; set; } = "banking-platform";

    public string Audience { get; set; } = "banking-platform-api";

    /// <summary>Base64 of at least 32 random bytes.</summary>
    public string? SigningKey { get; set; }

    internal SymmetricSecurityKey? CreateKey()
    {
        if (string.IsNullOrWhiteSpace(SigningKey))
        {
            return null;
        }

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(SigningKey);
        }
        catch (FormatException)
        {
            bytes = Encoding.UTF8.GetBytes(SigningKey);
        }

        return bytes.Length >= 32 ? new SymmetricSecurityKey(bytes) { KeyId = "local-signin" } : null;
    }
}
