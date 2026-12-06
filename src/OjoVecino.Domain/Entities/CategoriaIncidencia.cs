namespace OjoVecino.Domain.Entities;

public class CategoriaIncidencia
{
    public short IdCategoria { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public bool Activo { get; set; }
}
