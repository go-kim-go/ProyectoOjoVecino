using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class TokenRefrescoConfiguration : IEntityTypeConfiguration<TokenRefresco>
{
    public void Configure(EntityTypeBuilder<TokenRefresco> builder)
    {
        builder.ToTable("TokenRefresco");
        builder.HasKey(x => x.IdTokenRefresco);

        builder.Property(x => x.TokenHash).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(x => x.FechaExpiracion).IsRequired();
        builder.Property(x => x.FechaRevocacion);

        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => x.IdUsuario);

        builder.HasOne(x => x.Usuario)
            .WithMany()
            .HasForeignKey(x => x.IdUsuario)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
