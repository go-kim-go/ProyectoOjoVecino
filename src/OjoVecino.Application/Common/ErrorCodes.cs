namespace OjoVecino.Application.Common;

public static class ErrorCodes
{
    public const string Validacion = "VALIDACION";
    public const string SolicitudInvalida = "SOLICITUD_INVALIDA";
    public const string NoAutenticado = "NO_AUTENTICADO";
    public const string NoAutorizado = "NO_AUTORIZADO";
    public const string NoEncontrado = "NO_ENCONTRADO";
    public const string Conflicto = "CONFLICTO";
    public const string AutorNoPuedeVotar = "AUTOR_NO_PUEDE_VOTAR";
    public const string ConflictoEstado = "CONFLICTO_ESTADO";
    public const string ConflictoConcurrencia = "CONFLICTO_CONCURRENCIA";
    public const string TransicionInvalida = "TRANSICION_INVALIDA";
    public const string ComentarioSinEvidencia = "COMENTARIO_SIN_EVIDENCIA";
    public const string ErrorInterno = "ERROR_INTERNO";
}
