using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class IncidenciaHistorialConfiguration : IEntityTypeConfiguration<IncidenciaHistorial>
{
    public void Configure(EntityTypeBuilder<IncidenciaHistorial> builder)
    {
        builder.ToTable("IncidenciaHistorial");
        builder.HasKey(x => x.IdHistorial);

        builder.Property(x => x.Detalle).HasMaxLength(500);
        builder.Property(x => x.FechaEvento)
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .ValueGeneratedOnAdd();

        builder.HasIndex(x => x.IdIncidencia);

        builder.HasOne(x => x.Incidencia)
            .WithMany()
            .HasForeignKey(x => x.IdIncidencia)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.TipoEvento)
            .WithMany()
            .HasForeignKey(x => x.IdTipoEvento)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.Usuario)
            .WithMany()
            .HasForeignKey(x => x.IdUsuario)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.Comentario)
            .WithMany()
            .HasForeignKey(x => x.IdComentario)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<EstadoIncidenciaCatalogo>()
            .WithMany()
            .HasForeignKey(x => x.IdEstadoAnterior)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<EstadoIncidenciaCatalogo>()
            .WithMany()
            .HasForeignKey(x => x.IdEstadoNuevo)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<PrioridadIncidenciaCatalogo>()
            .WithMany()
            .HasForeignKey(x => x.IdPrioridadAnterior)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<PrioridadIncidenciaCatalogo>()
            .WithMany()
            .HasForeignKey(x => x.IdPrioridadNueva)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<CategoriaIncidencia>()
            .WithMany()
            .HasForeignKey(x => x.IdCategoriaAnterior)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<CategoriaIncidencia>()
            .WithMany()
            .HasForeignKey(x => x.IdCategoriaNueva)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
