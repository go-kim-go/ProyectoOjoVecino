using NetTopologySuite.Geometries;

namespace OjoVecino.Domain.Entities;

public class PuntoInteresResumen
{
    public int IdPuntoInteres { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string? Direccion { get; set; }
    public Point Ubicacion { get; set; } = default!;
    public int IncidenciasVigentes { get; set; }
    public int IncidenciasAbiertas { get; set; }
    public int IncidenciasUrgentes { get; set; }
    public int VotosAFavor { get; set; }
    public int VotosEnContra { get; set; }
    public string EstadoDerivado { get; set; } = string.Empty;
}
