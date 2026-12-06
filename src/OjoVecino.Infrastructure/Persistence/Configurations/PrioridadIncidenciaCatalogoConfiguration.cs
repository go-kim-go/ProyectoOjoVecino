using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class PrioridadIncidenciaCatalogoConfiguration : IEntityTypeConfiguration<PrioridadIncidenciaCatalogo>
{
    public void Configure(EntityTypeBuilder<PrioridadIncidenciaCatalogo> builder)
    {
        builder.ToTable("PrioridadIncidencia");
        builder.HasKey(x => x.IdPrioridad);
        builder.Property(x => x.IdPrioridad).ValueGeneratedNever();
        builder.Property(x => x.Nombre).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Activo).HasDefaultValue(true);
        builder.HasIndex(x => x.Nombre).IsUnique();
    }
}
