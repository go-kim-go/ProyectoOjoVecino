using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OjoVecino.Domain.Entities;

namespace OjoVecino.Infrastructure.Persistence.Configurations;

public sealed class ComentarioConfiguration : IEntityTypeConfiguration<Comentario>
{
    public void Configure(EntityTypeBuilder<Comentario> builder)
    {
        builder.ToTable("Comentario");
        builder.HasKey(x => x.IdComentario);

        builder.Property(x => x.IdTipoComentario).HasDefaultValue((byte)1);
        builder.Property(x => x.Contenido).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.Fecha)
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .ValueGeneratedOnAdd();

        builder.HasIndex(x => x.IdIncidencia);
        builder.HasIndex(x => x.IdUsuario);

        builder.HasOne(x => x.Incidencia)
            .WithMany()
            .HasForeignKey(x => x.IdIncidencia)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.Usuario)
            .WithMany()
            .HasForeignKey(x => x.IdUsuario)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.TipoComentario)
            .WithMany()
            .HasForeignKey(x => x.IdTipoComentario)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
