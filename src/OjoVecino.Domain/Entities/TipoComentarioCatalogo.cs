namespace OjoVecino.Domain.Entities;

public class TipoComentarioCatalogo
{
    public byte IdTipoComentario { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public bool Activo { get; set; }
}
