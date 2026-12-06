using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class PuntoInteresConfiguration : IEntityTypeConfiguration<PuntoInteres>
{
    public void Configure(EntityTypeBuilder<PuntoInteres> builder)
    {
        builder.ToTable("PuntoInteres", tb => tb.IsTemporal(ttb =>
        {
            ttb.UseHistoryTable("PuntoInteresHistorial", "dbo");
            ttb.HasPeriodStart("ValidoDesde");
            ttb.HasPeriodEnd("ValidoHasta");
        }));

        builder.HasKey(x => x.IdPuntoInteres);

        builder.Property(x => x.Nombre).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Descripcion).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Direccion).HasMaxLength(250);
        builder.Property(x => x.Ubicacion).HasColumnType("geography").IsRequired();
        builder.Property(x => x.FechaRegistro)
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .ValueGeneratedOnAdd();
        builder.Property(x => x.Activo).HasDefaultValue(true);

        builder.HasIndex(x => x.IdUsuarioAutor);

        builder.HasOne(x => x.UsuarioAutor)
            .WithMany()
            .HasForeignKey(x => x.IdUsuarioAutor)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
