using OjoVecino.Domain.Entities;

namespace OjoVecino.Application.Common.Interfaces;

public sealed record JwtTokenResult(string Token, DateTime ExpiraEn, string Jti);

public interface IJwtTokenService
{
    JwtTokenResult CrearAccessToken(Usuario usuario);
}
