using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class TipoEventoHistorialCatalogoConfiguration : IEntityTypeConfiguration<TipoEventoHistorialCatalogo>
{
    public void Configure(EntityTypeBuilder<TipoEventoHistorialCatalogo> builder)
    {
        builder.ToTable("TipoEventoHistorial");
        builder.HasKey(x => x.IdTipoEvento);
        builder.Property(x => x.IdTipoEvento).ValueGeneratedNever();
        builder.Property(x => x.Nombre).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Activo).HasDefaultValue(true);
        builder.HasIndex(x => x.Nombre).IsUnique();
    }
}
