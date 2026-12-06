using OjoVecino.Application.Common;

namespace OjoVecino.Application.Usuarios;

public interface IUsuarioService
{
    Task<UsuarioMeResponse> ObtenerMeAsync(int idUsuario, CancellationToken cancellationToken);
    Task<PaginacionResponse<UsuarioAdminResponse>> ListarAsync(string? email, int pagina, int tamanoPagina, CancellationToken cancellationToken);
    Task CambiarRolAsync(int idUsuarioActual, int idUsuarioObjetivo, byte idRol, CancellationToken cancellationToken);
    Task CambiarActivoAsync(int idUsuarioActual, int idUsuarioObjetivo, bool activo, CancellationToken cancellationToken);
}
