namespace OjoVecino.Domain.Entities;

public class VotoIncidencia
{
    public long IdVoto { get; set; }
    public int IdIncidencia { get; set; }
    public int IdUsuario { get; set; }
    public bool EsAFavor { get; set; }
    public DateTime FechaVoto { get; set; }
    public DateTime? FechaModificacion { get; set; }

    public Incidencia? Incidencia { get; set; }
    public Usuario? Usuario { get; set; }
}
