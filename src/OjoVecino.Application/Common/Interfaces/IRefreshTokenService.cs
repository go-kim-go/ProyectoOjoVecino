using OjoVecino.Domain.Entities;

namespace OjoVecino.Application.Common.Interfaces;

public sealed record RefreshTokenCreado(string TokenPlano, string TokenHash, DateTime ExpiraEn);

public interface IRefreshTokenService
{
    RefreshTokenCreado Crear();
    string Hash(string refreshToken);
}
