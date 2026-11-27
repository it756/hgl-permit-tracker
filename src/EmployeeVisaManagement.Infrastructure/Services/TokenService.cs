using System.Security.Claims;
using System.Text;
using EmployeeVisaManagement.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using System.IdentityModel.Tokens.Jwt;
using System.Globalization;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace EmployeeVisaManagement.Infrastructure.Services;

public class TokenService : ITokenService
{
    private readonly IConfiguration _config;

    public TokenService(IConfiguration config)
    {
        _config = config;

        if (!int.TryParse(
                _config["Jwt:ExpiryMinutes"],
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var expiryMinutes) ||
            expiryMinutes <= 0 ||
            expiryMinutes > int.MaxValue / 60)
        {
            throw new InvalidOperationException(
                "Configuration value 'Jwt:ExpiryMinutes' must be a positive number of minutes that can be represented as seconds.");
        }

        AccessTokenLifetimeSeconds = checked(expiryMinutes * 60);
    }

    public int AccessTokenLifetimeSeconds { get; }

    public string GenerateAccessToken(
        string userId,
        string name,
        string email,
        IEnumerable<string> roles,
        string securityStamp)
    {
        //get jwt settings from appsettings.development.json
        var secret = _config["Jwt:Secret"];
        var issuer = _config["Jwt:Issuer"];
        var Audience = _config["Jwt:Audience"];

        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId),
            new Claim(JwtRegisteredClaimNames.Name, name),
            new Claim(JwtRegisteredClaimNames.Email, email),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        claims.Add(new Claim("security_stamp", securityStamp));

        //get key and signingCredentials
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(secret!));

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        //build token
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddSeconds(AccessTokenLifetimeSeconds),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        var randomBytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);
        return Convert.ToBase64String(randomBytes);
    }

    public string HashRefreshToken(string refreshToken)
    {
        var tokenBytes = Encoding.UTF8.GetBytes(refreshToken);
        var hashBytes = SHA256.HashData(tokenBytes);

        return Convert.ToBase64String(hashBytes);
    }

}
