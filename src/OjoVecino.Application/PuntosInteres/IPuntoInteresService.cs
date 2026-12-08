using OjoVecino.Application.Common;

namespace OjoVecino.Application.PuntosInteres;

public interface IPuntoInteresService
{
    Task<PaginacionResponse<PuntoInteresBusquedaItemResponse>> BuscarAsync(BuscarPuntosRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PuntoInteresDuplicadoResponse>> BuscarDuplicadosAsync(DuplicadosPuntoRequest request, CancellationToken cancellationToken = default);
    Task<PuntoInteresDetalleResponse> CrearAsync(int idUsuario, CrearPuntoInteresRequest request, CancellationToken cancellationToken = default);
    Task<PuntoInteresDetalleResponse> ObtenerDetalleAsync(int idPuntoInteres, CancellationToken cancellationToken = default);
    Task<PuntoInteresDetalleResponse> ActualizarAsync(int idPuntoInteres, int idUsuario, ActualizarPuntoInteresRequest request, CancellationToken cancellationToken = default);
}
