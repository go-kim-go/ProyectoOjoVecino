using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class TipoComentarioCatalogoConfiguration : IEntityTypeConfiguration<TipoComentarioCatalogo>
{
    public void Configure(EntityTypeBuilder<TipoComentarioCatalogo> builder)
    {
        builder.ToTable("TipoComentario");
        builder.HasKey(x => x.IdTipoComentario);
        builder.Property(x => x.IdTipoComentario).ValueGeneratedNever();
        builder.Property(x => x.Nombre).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Activo).HasDefaultValue(true);
        builder.HasIndex(x => x.Nombre).IsUnique();
    }
}
