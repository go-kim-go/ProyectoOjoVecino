namespace OjoVecino.Domain.Entities;

public class ParametroSistema
{
    public short IdParametro { get; set; }
    public string Clave { get; set; } = string.Empty;
    public string Valor { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
}
