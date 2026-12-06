using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class CategoriaIncidenciaConfiguration : IEntityTypeConfiguration<CategoriaIncidencia>
{
    public void Configure(EntityTypeBuilder<CategoriaIncidencia> builder)
    {
        builder.ToTable("CategoriaIncidencia");
        builder.HasKey(x => x.IdCategoria);
        builder.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Activo).HasDefaultValue(true);
        builder.HasIndex(x => x.Nombre).IsUnique();
    }
}
