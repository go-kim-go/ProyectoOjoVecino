using Microsoft.EntityFrameworkCore;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence;

public class OjoVecinoDbContext : DbContext
{
    public OjoVecinoDbContext(DbContextOptions<OjoVecinoDbContext> options)
        : base(options)
    {
    }

    public DbSet<RolCatalogo> Roles => Set<RolCatalogo>();
    public DbSet<EstadoIncidenciaCatalogo> EstadosIncidencia => Set<EstadoIncidenciaCatalogo>();
    public DbSet<PrioridadIncidenciaCatalogo> PrioridadesIncidencia => Set<PrioridadIncidenciaCatalogo>();
    public DbSet<TipoComentarioCatalogo> TiposComentario => Set<TipoComentarioCatalogo>();
    public DbSet<TipoEventoHistorialCatalogo> TiposEventoHistorial => Set<TipoEventoHistorialCatalogo>();
    public DbSet<CategoriaIncidencia> CategoriasIncidencia => Set<CategoriaIncidencia>();
    public DbSet<ParametroSistema> ParametrosSistema => Set<ParametroSistema>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<TokenRefresco> TokensRefresco => Set<TokenRefresco>();
    public DbSet<PuntoInteres> PuntosInteres => Set<PuntoInteres>();
    public DbSet<Incidencia> Incidencias => Set<Incidencia>();
    public DbSet<VotoIncidencia> VotosIncidencia => Set<VotoIncidencia>();
    public DbSet<Comentario> Comentarios => Set<Comentario>();
    public DbSet<Evidencia> Evidencias => Set<Evidencia>();
    public DbSet<IncidenciaHistorial> IncidenciasHistorial => Set<IncidenciaHistorial>();
    public DbSet<PuntoInteresResumen> PuntosInteresResumen => Set<PuntoInteresResumen>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>()
            .HaveConversion<UtcDateTimeValueConverter>();
        configurationBuilder.Properties<DateTime?>()
            .HaveConversion<NullableUtcDateTimeValueConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OjoVecinoDbContext).Assembly);
    }
}
