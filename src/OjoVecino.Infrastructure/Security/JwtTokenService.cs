using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Domain.Entities;
using OjoVecino.Domain.Enums;

namespace OjoVecino.Infrastructure.Security;

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly string _issuer;
    private readonly string _audience;
    private readonly string _key;
    private readonly int _accessTokenMinutes;

    public JwtTokenService(IConfiguration configuration)
    {
        _issuer = configuration["Jwt:Issuer"] ?? "OjoVecino";
        _audience = configuration["Jwt:Audience"] ?? "OjoVecino.Clientes";
        _key = configuration["Jwt:Key"] ?? string.Empty;
        _accessTokenMinutes = int.TryParse(configuration["Jwt:AccessTokenMinutes"], out var minutes) ? minutes : 15;
        if (_accessTokenMinutes < 1)
        {
            _accessTokenMinutes = 15;
        }
    }

    public JwtTokenResult CrearAccessToken(Usuario usuario)
    {
        if (string.IsNullOrWhiteSpace(_key) || Encoding.UTF8.GetByteCount(_key) < 32)
        {
            throw new InvalidOperationException("La clave JWT no está configurada o es demasiado corta.");
        }

        var ahora = DateTime.UtcNow;
        var expiraEn = ahora.AddMinutes(_accessTokenMinutes);
        var jti = Guid.NewGuid().ToString("N");
        var rolNombre = ((Rol)usuario.IdRol).ToString();

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, usuario.IdUsuario.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.NameIdentifier, usuario.IdUsuario.ToString(CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.Jti, jti),
            new("role", rolNombre),
            new(ClaimTypes.Role, rolNombre)
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            notBefore: ahora,
            expires: expiraEn,
            signingCredentials: credentials);

        return new JwtTokenResult(new JwtSecurityTokenHandler().WriteToken(token), expiraEn, jti);
    }
}
