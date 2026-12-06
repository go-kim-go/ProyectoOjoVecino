using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class RolCatalogoConfiguration : IEntityTypeConfiguration<RolCatalogo>
{
    public void Configure(EntityTypeBuilder<RolCatalogo> builder)
    {
        builder.ToTable("Rol");
        builder.HasKey(x => x.IdRol);
        builder.Property(x => x.IdRol).ValueGeneratedNever();
        builder.Property(x => x.Nombre).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Activo).HasDefaultValue(true);
        builder.HasIndex(x => x.Nombre).IsUnique();
    }
}
