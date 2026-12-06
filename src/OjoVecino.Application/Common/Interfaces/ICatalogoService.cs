using OjoVecino.Application.Catalogos;

namespace OjoVecino.Application.Common.Interfaces;

public interface ICatalogoService
{
    Task<CatalogosResponse> ObtenerAsync(CancellationToken cancellationToken = default);
}
