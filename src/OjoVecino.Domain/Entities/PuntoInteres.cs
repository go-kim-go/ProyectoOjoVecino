using NetTopologySuite.Geometries;

namespace OjoVecino.Domain.Entities;

public class PuntoInteres
{
    public int IdPuntoInteres { get; set; }
    public int IdUsuarioAutor { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string? Direccion { get; set; }
    public Point Ubicacion { get; set; } = default!;
    public DateTime FechaRegistro { get; set; }
    public bool Activo { get; set; }

    public Usuario? UsuarioAutor { get; set; }
    public ICollection<Incidencia> Incidencias { get; set; } = new List<Incidencia>();
}
