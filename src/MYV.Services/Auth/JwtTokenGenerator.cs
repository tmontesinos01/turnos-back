using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using MYV.Entities.Users;

namespace MYV.Services.Auth;

public class JwtTokenGenerator
{
    private readonly IConfiguration _configuration;

    public JwtTokenGenerator(IConfiguration configuration) => _configuration = configuration;

    public static byte[] GetKeyBytes(IConfiguration configuration)
    {
        var key = configuration["Jwt:Key"];
        if (string.IsNullOrEmpty(key))
            throw new InvalidOperationException("Falta la configuración Jwt:Key (user-secrets o variable de entorno).");
        var bytes = Encoding.UTF8.GetBytes(key);
        if (bytes.Length < 32)
            throw new InvalidOperationException("Jwt:Key debe tener al menos 32 bytes.");
        return bytes;
    }

    /// <summary>Usa DateTime.UtcNow (no TimeProvider) para que los tokens sigan válidos con relojes falsos en tests.</summary>
    public AuthTokenResult Generate(ApplicationUser user, IEnumerable<string> roles)
    {
        var keyBytes = GetKeyBytes(_configuration);
        var expirationMinutes = _configuration.GetValue("Jwt:ExpirationMinutes", 60);
        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(expirationMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            notBefore: now,
            expires: expires,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(keyBytes), SecurityAlgorithms.HmacSha256));

        return new AuthTokenResult(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}

public record AuthTokenResult(string Token, DateTime ExpiresAt);
