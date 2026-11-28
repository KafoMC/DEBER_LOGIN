using System.Security.Claims;
using System.Text;
using Auth.Api.Dtos;
using Auth.Api.Models;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Auth.Api.Services;

/// <summary>Emite el JWT propio de la aplicación (HS256) con vigencia limitada.</summary>
public class TokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _o = options.Value;

    public TokenResponse Crear(ApplicationUser user, IEnumerable<string> roles)
    {
        var rolesList = roles.ToList();
        var expira = DateTime.UtcNow.AddMinutes(_o.ExpireMinutes);

        var claims = new List<Claim>
        {
            new("sub", user.Id),
            new("email", user.Email ?? ""),
            new("name", user.Nombre),
            new("jti", Guid.NewGuid().ToString())
        };
        claims.AddRange(rolesList.Select(r => new Claim("role", r)));

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _o.Issuer,
            Audience = _o.Audience,
            Expires = expira,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_o.Key)),
                SecurityAlgorithms.HmacSha256)
        };

        return new TokenResponse
        {
            AccessToken = new JsonWebTokenHandler().CreateToken(descriptor),
            ExpiraUtc = expira,
            Roles = rolesList
        };
    }
}
