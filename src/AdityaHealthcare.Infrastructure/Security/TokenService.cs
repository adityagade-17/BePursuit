using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using AdityaHealthcare.Application.Common;
using AdityaHealthcare.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AdityaHealthcare.Infrastructure.Security;

public class JwtOptions
{
    /// <summary>Signing secret, at least 32 characters. Keep it out of source control in production.</summary>
    [Required, MinLength(32, ErrorMessage = "Jwt:Key must have at least 32 characters.")] public string Key { get; set; } = "";
    [Required] public string Issuer { get; set; } = "aditya-healthcare";
    [Required] public string Audience { get; set; } = "aditya-healthcare-web";
    [Range(1, 60)] public int AccessTokenMinutes { get; set; } = 15;
    [Range(1, 90)] public int RefreshTokenDays { get; set; } = 14;

    public SymmetricSecurityKey GetSigningKey() => new(Encoding.UTF8.GetBytes(Key));
}

public class TokenService(IOptions<JwtOptions> options, TimeProvider clock) : ITokenService
{
    private readonly JwtOptions _options = options.Value;

    public TimeSpan RefreshTokenLifetime => TimeSpan.FromDays(_options.RefreshTokenDays);

    public AccessToken CreateAccessToken(User user)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(_options.AccessTokenMinutes);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", user.Id.ToString()),
                new Claim("name", user.FullName),
                new Claim("role", user.Role.ToString())
            ]),
            SigningCredentials = new SigningCredentials(_options.GetSigningKey(), SecurityAlgorithms.HmacSha256)
        });
        return new AccessToken(token, expires);
    }
}
