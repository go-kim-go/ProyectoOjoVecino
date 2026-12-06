using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class IncidenciaConfiguration : IEntityTypeConfiguration<Incidencia>
{
    public void Configure(EntityTypeBuilder<Incidencia> builder)
    {
        builder.ToTable("Incidencia");
        builder.HasKey(x => x.IdIncidencia);

        builder.Property(x => x.IdEstado).HasDefaultValue((byte)1);
        builder.Property(x => x.IdPrioridad).HasDefaultValue((byte)1);
        builder.Property(x => x.Titulo).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Descripcion).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.VotosAFavor).HasDefaultValue(0);
        builder.Property(x => x.VotosEnContra).HasDefaultValue(0);
        builder.Property(x => x.FechaRegistro)
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .ValueGeneratedOnAdd();
        builder.Property(x => x.FechaResolucion);
        builder.Property(x => x.FechaRemocion);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.IdPuntoInteres);
        builder.HasIndex(x => x.IdUsuarioAutor);

        builder.HasOne(x => x.PuntoInteres)
            .WithMany(x => x.Incidencias)
            .HasForeignKey(x => x.IdPuntoInteres)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.Categoria)
            .WithMany()
            .HasForeignKey(x => x.IdCategoria)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.Estado)
            .WithMany()
            .HasForeignKey(x => x.IdEstado)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.Prioridad)
            .WithMany()
            .HasForeignKey(x => x.IdPrioridad)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.UsuarioAutor)
            .WithMany()
            .HasForeignKey(x => x.IdUsuarioAutor)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
