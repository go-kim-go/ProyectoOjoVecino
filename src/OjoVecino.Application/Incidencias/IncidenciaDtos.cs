namespace OjoVecino.Application.Incidencias;

public sealed record CrearIncidenciaRequest(string Titulo, string Descripcion, short IdCategoria);
public sealed record EditarIncidenciaRequest(string Titulo, string Descripcion, short IdCategoria);
public sealed record CambiarEstadoIncidenciaRequest(byte IdEstado, int? IdComentario);

public sealed record IncidenciaListaItemResponse(
    int IdIncidencia,
    int IdPuntoInteres,
    string Titulo,
    string Descripcion,
    short IdCategoria,
    string Categoria,
    byte IdEstado,
    string Estado,
    byte IdPrioridad,
    string Prioridad,
    int VotosAFavor,
    int VotosEnContra,
    DateTime FechaRegistro,
    DateTime? FechaResolucion,
    DateTime? FechaRemocion);

public sealed record IncidenciaDetalleResponse(
    int IdIncidencia,
    int IdPuntoInteres,
    string Titulo,
    string Descripcion,
    short IdCategoria,
    string Categoria,
    byte IdEstado,
    string Estado,
    byte IdPrioridad,
    string Prioridad,
    int IdUsuarioAutor,
    AutorPublicoResponse Autor,
    int VotosAFavor,
    int VotosEnContra,
    DateTime FechaRegistro,
    DateTime? FechaResolucion,
    DateTime? FechaRemocion,
    bool? MiVoto,
    bool EsAutor);

public sealed record AutorPublicoResponse(int IdUsuario, string Nombre, string InicialApellido);

public sealed record IncidenciaHistorialItemResponse(
    long IdHistorial,
    byte IdTipoEvento,
    string TipoEvento,
    int? IdUsuario,
    int? IdComentario,
    byte? IdEstadoAnterior,
    byte? IdEstadoNuevo,
    byte? IdPrioridadAnterior,
    byte? IdPrioridadNueva,
    short? IdCategoriaAnterior,
    short? IdCategoriaNueva,
    string? Detalle,
    DateTime FechaEvento);

public sealed record IncidenciasPuntoQuery(byte? IdEstado, byte? IdPrioridad, string? Orden, int Pagina = 1, int TamanoPagina = 20);
