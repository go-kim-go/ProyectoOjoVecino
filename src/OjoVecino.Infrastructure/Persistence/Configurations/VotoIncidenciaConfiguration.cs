using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class VotoIncidenciaConfiguration : IEntityTypeConfiguration<VotoIncidencia>
{
    public void Configure(EntityTypeBuilder<VotoIncidencia> builder)
    {
        builder.ToTable("VotoIncidencia");
        builder.HasKey(x => x.IdVoto);

        builder.Property(x => x.EsAFavor).IsRequired();
        builder.Property(x => x.FechaVoto)
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .ValueGeneratedOnAdd();
        builder.Property(x => x.FechaModificacion);

        builder.HasIndex(x => new { x.IdIncidencia, x.IdUsuario }).IsUnique();
        builder.HasIndex(x => x.IdUsuario);

        builder.HasOne(x => x.Incidencia)
            .WithMany()
            .HasForeignKey(x => x.IdIncidencia)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.Usuario)
            .WithMany()
            .HasForeignKey(x => x.IdUsuario)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
