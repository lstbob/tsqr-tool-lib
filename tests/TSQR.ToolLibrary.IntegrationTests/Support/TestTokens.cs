using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace TSQR.ToolLibrary.IntegrationTests.Support;

internal static class TestTokens
{
    public const string Issuer = "tsqr-autheo";
    public const string Audience = "tsqr-tool-lib";
    public const string KeyId = "tsqr-autheo-v1";

    private static readonly RSA SigningKey = RSA.Create(2048);
    private static readonly RSA UnknownKey = RSA.Create(2048);

    public static string PublicKeyBase64 { get; } =
        Convert.ToBase64String(Encoding.UTF8.GetBytes(SigningKey.ExportSubjectPublicKeyInfoPem()));

    public static string Create(
        Guid? subject,
        string[] permissions,
        string? role = null,
        bool includeCommunity = true,
        int communityId = 1) =>
        Sign(SigningKey, subject, permissions, role, includeCommunity, communityId);

    public static string CreateWithOtherKey(
        Guid? subject,
        string[] permissions,
        string? role = null,
        bool includeCommunity = true,
        int communityId = 1) =>
        Sign(UnknownKey, subject, permissions, role, includeCommunity, communityId);

    private static string Sign(
        RSA key,
        Guid? subject,
        string[] permissions,
        string? role,
        bool includeCommunity,
        int communityId)
    {
        var claims = new List<Claim>();
        if (subject is not null)
            claims.Add(new Claim("sub", subject.Value.ToString()));

        claims.AddRange(permissions.Select(permission => new Claim("permission", permission)));

        if (role is not null)
            claims.Add(new Claim("role", role));

        if (includeCommunity)
            claims.Add(new Claim("community_id", communityId.ToString()));

        var now = DateTime.UtcNow;
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = Issuer,
            Audience = Audience,
            NotBefore = now.AddMinutes(-1),
            Expires = now.AddMinutes(10),
            SigningCredentials = new SigningCredentials(
                new RsaSecurityKey(key) { KeyId = KeyId },
                SecurityAlgorithms.RsaSha256),
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
