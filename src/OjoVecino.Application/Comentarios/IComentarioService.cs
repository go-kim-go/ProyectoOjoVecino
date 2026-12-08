using OjoVecino.Application.Common;

namespace OjoVecino.Application.Comentarios;

public sealed record ArchivoSubido(string NombreOriginal, string? ContentType, long Longitud, Func<Stream> AbrirLectura);

public sealed record UsuarioActualComentario(int IdUsuario, string Rol);

public interface IComentarioService
{
    Task<PaginacionResponse<ComentarioResponse>> ListarPorIncidenciaAsync(int idIncidencia, int pagina, int tamanoPagina, UsuarioActualComentario? usuarioActual, CancellationToken cancellationToken = default);
    Task<ComentarioResponse> CrearAsync(int idIncidencia, UsuarioActualComentario usuario, byte idTipoComentario, string contenido, IReadOnlyList<ArchivoSubido> archivos, CancellationToken cancellationToken = default);
}
