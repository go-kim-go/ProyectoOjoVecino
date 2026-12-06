using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class PuntoInteresResumenConfiguration : IEntityTypeConfiguration<PuntoInteresResumen>
{
    public void Configure(EntityTypeBuilder<PuntoInteresResumen> builder)
    {
        builder.HasNoKey();
        builder.ToView("vw_PuntoInteresResumen");

        builder.Property(x => x.Nombre).HasMaxLength(150);
        builder.Property(x => x.Descripcion).HasMaxLength(500);
        builder.Property(x => x.Direccion).HasMaxLength(250);
        builder.Property(x => x.Ubicacion).HasColumnType("geography");
        builder.Property(x => x.EstadoDerivado).HasMaxLength(100);
    }
}
