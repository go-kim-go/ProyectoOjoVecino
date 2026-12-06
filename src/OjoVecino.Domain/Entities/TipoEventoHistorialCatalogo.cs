namespace OjoVecino.Domain.Entities;

public class TipoEventoHistorialCatalogo
{
    public byte IdTipoEvento { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public bool Activo { get; set; }
}
