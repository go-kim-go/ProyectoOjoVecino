namespace OjoVecino.Domain.Entities;

public class Comentario
{
    public int IdComentario { get; set; }
    public int IdIncidencia { get; set; }
    public int IdUsuario { get; set; }
    public byte IdTipoComentario { get; set; }
    public string Contenido { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }

    public Incidencia? Incidencia { get; set; }
    public Usuario? Usuario { get; set; }
    public TipoComentarioCatalogo? TipoComentario { get; set; }
    public ICollection<Evidencia> Evidencias { get; set; } = new List<Evidencia>();
}
