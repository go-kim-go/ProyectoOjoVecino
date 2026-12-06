namespace OjoVecino.Domain.Entities;

public class EstadoIncidenciaCatalogo
{
    public byte IdEstado { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public bool Activo { get; set; }
}
