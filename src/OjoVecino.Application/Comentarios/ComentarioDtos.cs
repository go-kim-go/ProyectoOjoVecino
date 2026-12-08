namespace OjoVecino.Application.Comentarios;

public sealed record EvidenciaResponse(int IdEvidencia, string Url, string NombreOriginal, string TipoMime, int Bytes);

public sealed record ComentarioResponse(
    int IdComentario,
    int IdIncidencia,
    int IdUsuario,
    string AutorNombre,
    string AutorInicialApellido,
    byte IdTipoComentario,
    string TipoComentario,
    string Contenido,
    DateTime Fecha,
    IReadOnlyList<EvidenciaResponse> Evidencias);

public sealed record CrearComentarioRequest(byte IdTipoComentario, string Contenido);
