namespace OjoVecino.Domain.Entities;

public class Incidencia
{
    public int IdIncidencia { get; set; }
    public int IdPuntoInteres { get; set; }
    public short IdCategoria { get; set; }
    public byte IdEstado { get; set; }
    public byte IdPrioridad { get; set; }
    public int IdUsuarioAutor { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public int VotosAFavor { get; set; }
    public int VotosEnContra { get; set; }
    public DateTime FechaRegistro { get; set; }
    public DateTime? FechaResolucion { get; set; }
    public DateTime? FechaRemocion { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public PuntoInteres? PuntoInteres { get; set; }
    public CategoriaIncidencia? Categoria { get; set; }
    public EstadoIncidenciaCatalogo? Estado { get; set; }
    public PrioridadIncidenciaCatalogo? Prioridad { get; set; }
    public Usuario? UsuarioAutor { get; set; }
}
