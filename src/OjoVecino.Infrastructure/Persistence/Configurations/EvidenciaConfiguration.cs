using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class EvidenciaConfiguration : IEntityTypeConfiguration<Evidencia>
{
    public void Configure(EntityTypeBuilder<Evidencia> builder)
    {
        builder.ToTable("Evidencia");
        builder.HasKey(x => x.IdEvidencia);

        builder.Property(x => x.UrlArchivo).HasMaxLength(500).IsRequired();
        builder.Property(x => x.NombreOriginal).HasMaxLength(255).IsRequired();
        builder.Property(x => x.TipoMime).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Bytes).IsRequired();
        builder.Property(x => x.HashSha256).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.Property(x => x.FechaCarga)
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .ValueGeneratedOnAdd();

        builder.HasIndex(x => x.IdComentario);

        builder.HasOne(x => x.Comentario)
            .WithMany(x => x.Evidencias)
            .HasForeignKey(x => x.IdComentario)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
