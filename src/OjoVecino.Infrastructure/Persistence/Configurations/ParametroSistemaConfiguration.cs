using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class ParametroSistemaConfiguration : IEntityTypeConfiguration<ParametroSistema>
{
    public void Configure(EntityTypeBuilder<ParametroSistema> builder)
    {
        builder.ToTable("ParametroSistema");
        builder.HasKey(x => x.IdParametro);
        builder.Property(x => x.Clave).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Valor).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Descripcion).HasMaxLength(500);
        builder.HasIndex(x => x.Clave).IsUnique();
    }
}
