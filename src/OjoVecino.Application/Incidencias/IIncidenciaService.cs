using OjoVecino.Application.Common;

namespace OjoVecino.Application.Incidencias;

public sealed record UsuarioActual(int IdUsuario, string Rol);

public interface IIncidenciaService
{
    Task<IncidenciaDetalleResponse> CrearEnPuntoAsync(int idPuntoInteres, int idUsuario, CrearIncidenciaRequest request, CancellationToken cancellationToken = default);
    Task<PaginacionResponse<IncidenciaListaItemResponse>> ListarPorPuntoAsync(int idPuntoInteres, IncidenciasPuntoQuery query, CancellationToken cancellationToken = default);
    Task<PaginacionResponse<IncidenciaListaItemResponse>> ListarMiasAsync(int idUsuario, int pagina, int tamanoPagina, CancellationToken cancellationToken = default);
    Task<IncidenciaDetalleResponse> ObtenerDetalleAsync(int idIncidencia, UsuarioActual? usuarioActual, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<IncidenciaHistorialItemResponse>> ObtenerHistorialAsync(int idIncidencia, UsuarioActual? usuarioActual, CancellationToken cancellationToken = default);
    Task<IncidenciaDetalleResponse> EditarAsync(int idIncidencia, int idUsuario, EditarIncidenciaRequest request, CancellationToken cancellationToken = default);
    Task<IncidenciaDetalleResponse> CambiarEstadoAsync(int idIncidencia, UsuarioActual usuarioActual, CambiarEstadoIncidenciaRequest request, CancellationToken cancellationToken = default);
}
