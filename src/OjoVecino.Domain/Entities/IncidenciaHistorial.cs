namespace OjoVecino.Domain.Entities;

public class IncidenciaHistorial
{
    public long IdHistorial { get; set; }
    public int IdIncidencia { get; set; }
    public byte IdTipoEvento { get; set; }
    public int? IdUsuario { get; set; }
    public int? IdComentario { get; set; }
    public byte? IdEstadoAnterior { get; set; }
    public byte? IdEstadoNuevo { get; set; }
    public byte? IdPrioridadAnterior { get; set; }
    public byte? IdPrioridadNueva { get; set; }
    public short? IdCategoriaAnterior { get; set; }
    public short? IdCategoriaNueva { get; set; }
    public string? Detalle { get; set; }
    public DateTime FechaEvento { get; set; }

    public Incidencia? Incidencia { get; set; }
    public TipoEventoHistorialCatalogo? TipoEvento { get; set; }
    public Usuario? Usuario { get; set; }
    public Comentario? Comentario { get; set; }
}
