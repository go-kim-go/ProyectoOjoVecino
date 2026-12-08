namespace OjoVecino.Application.PuntosInteres;

public sealed record BuscarPuntosRequest(
    double Latitud,
    double Longitud,
    int? RadioMetros,
    bool? SoloAbiertos,
    int Pagina = 1,
    int TamanoPagina = 20);

public sealed record DuplicadosPuntoRequest(double Latitud, double Longitud);

public sealed record CrearIncidenciaInicialRequest(string Titulo, string Descripcion, short IdCategoria);

public sealed record CrearPuntoInteresRequest(
    string Nombre,
    string Descripcion,
    string? Direccion,
    double Latitud,
    double Longitud,
    CrearIncidenciaInicialRequest Incidencia);

public sealed record ActualizarPuntoInteresRequest(string Nombre, string Descripcion, string? Direccion);

public sealed record PuntoInteresDetalleResponse(
    int IdPuntoInteres,
    string Nombre,
    string Descripcion,
    string? Direccion,
    double Latitud,
    double Longitud,
    int IncidenciasVigentes,
    int IncidenciasAbiertas,
    int IncidenciasUrgentes,
    int VotosAFavor,
    int VotosEnContra,
    string EstadoDerivado);

public sealed record PuntoInteresBusquedaItemResponse(
    int IdPuntoInteres,
    string Nombre,
    string Descripcion,
    string? Direccion,
    double Latitud,
    double Longitud,
    double DistanciaMetros,
    int IncidenciasVigentes,
    int IncidenciasAbiertas,
    int IncidenciasUrgentes,
    int VotosAFavor,
    int VotosEnContra,
    string EstadoDerivado);

public sealed record PuntoInteresDuplicadoResponse(
    int IdPuntoInteres,
    string Nombre,
    string Descripcion,
    string? Direccion,
    double DistanciaMetros);
