using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Banking.Testing;

/// <summary>Issues signed test tokens that the API validates with its normal JWT bearer handler.</summary>
public static class TestJwt
{
    public const string Issuer = "banking-tests";
    public const string Audience = "banking-platform-api";

    // Test-only key, generated per test run; never used outside the test process.
    public static readonly SymmetricSecurityKey SigningKey = new(Encoding.UTF8.GetBytes(Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + Convert.ToBase64String(Guid.NewGuid().ToByteArray())));

    public static string Create(string subject, params string[] roles)
    {
        var claims = new List<Claim> { new("sub", subject) };
        claims.AddRange(roles.Select(r => new Claim("role", r)));
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
        });
    }
}
