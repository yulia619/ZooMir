using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ZooMir.API.Models;

namespace ZooMir.API.Services;

public sealed class JwtService
{
    private readonly IConfiguration configuration;

    public JwtService(IConfiguration configuration)
    {
        this.configuration = configuration;
    }

    public object Create(UserAccount user)
    {
        string key = configuration["Jwt:Key"] ?? throw new InvalidOperationException("JWT key is missing.");
        int minutes = configuration.GetValue<int>("Jwt:ExpirationMinutes", 60);
        DateTime expires = DateTime.UtcNow.AddMinutes(minutes);

        Claim[] claims =
        {
            new(JwtRegisteredClaimNames.Sub, user.UserID.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, user.Login),
            new("role", user.RoleName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        SymmetricSecurityKey securityKey = new(Encoding.UTF8.GetBytes(key));
        SigningCredentials credentials = new(securityKey, SecurityAlgorithms.HmacSha256);

        JwtSecurityToken token = new(
            issuer: configuration["Jwt:Issuer"],
            audience: configuration["Jwt:Audience"],
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expires,
            signingCredentials: credentials);

        return new
        {
            token = new JwtSecurityTokenHandler().WriteToken(token),
            tokenType = "Bearer",
            expiresAt = expires,
            user = new
            {
                user.UserID,
                user.FullName,
                user.Login,
                user.RoleName
            }
        };
    }
}