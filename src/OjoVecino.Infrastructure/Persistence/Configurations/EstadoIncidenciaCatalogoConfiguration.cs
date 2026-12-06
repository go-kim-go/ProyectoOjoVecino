using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class EstadoIncidenciaCatalogoConfiguration : IEntityTypeConfiguration<EstadoIncidenciaCatalogo>
{
    public void Configure(EntityTypeBuilder<EstadoIncidenciaCatalogo> builder)
    {
        builder.ToTable("EstadoIncidencia");
        builder.HasKey(x => x.IdEstado);
        builder.Property(x => x.IdEstado).ValueGeneratedNever();
        builder.Property(x => x.Nombre).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Activo).HasDefaultValue(true);
        builder.HasIndex(x => x.Nombre).IsUnique();
    }
}
