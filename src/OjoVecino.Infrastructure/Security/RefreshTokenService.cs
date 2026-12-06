using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using OjoVecino.Application.Common.Interfaces;

namespace OjoVecino.Infrastructure.Security;

public sealed class RefreshTokenService : IRefreshTokenService
{
    private readonly int _diasVigencia;

    public RefreshTokenService(IConfiguration configuration)
    {
        _diasVigencia = int.TryParse(configuration["Jwt:RefreshTokenDays"], out var dias) ? dias : 14;
        if (_diasVigencia < 1)
        {
            _diasVigencia = 14;
        }
    }

    public RefreshTokenCreado Crear()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        var tokenPlano = Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        return new RefreshTokenCreado(
            tokenPlano,
            Hash(tokenPlano),
            DateTime.UtcNow.AddDays(_diasVigencia));
    }

    public string Hash(string refreshToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
