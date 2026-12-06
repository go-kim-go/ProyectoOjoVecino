namespace OjoVecino.Domain.Entities;

public class PrioridadIncidenciaCatalogo
{
    public byte IdPrioridad { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public bool Activo { get; set; }
}
