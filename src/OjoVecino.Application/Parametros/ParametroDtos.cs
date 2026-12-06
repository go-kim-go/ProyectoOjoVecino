namespace OjoVecino.Application.Parametros;

public sealed record ParametroSistemaResponse(string Clave, string Valor, string? Descripcion);
public sealed record ActualizarParametroRequest(string Valor);
