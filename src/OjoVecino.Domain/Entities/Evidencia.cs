namespace OjoVecino.Domain.Entities;

public class Evidencia
{
    public int IdEvidencia { get; set; }
    public int IdComentario { get; set; }
    public string UrlArchivo { get; set; } = string.Empty;
    public string NombreOriginal { get; set; } = string.Empty;
    public string TipoMime { get; set; } = string.Empty;
    public int Bytes { get; set; }
    public string HashSha256 { get; set; } = string.Empty;
    public DateTime FechaCarga { get; set; }

    public Comentario? Comentario { get; set; }
}
