using Microsoft.EntityFrameworkCore;
using OjoVecino.Domain.Common;
using OjoVecino.Domain.Entities;
using OjoVecino.Domain.Enums;
using OjoVecino.Infrastructure.Persistence;
using OjoVecino.IntegrationTests.Infrastructure;

namespace OjoVecino.IntegrationTests.Persistence;

[Collection(DatabaseCollection.Name)]
public sealed class PersistenceTests
{
    private readonly SqlServerFixture _fixture;

    public PersistenceTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task PuntoInteresSeGuardaConUbicacionYVersionaHistorial()
    {
        await using var db = CreateDbContext();

        var usuario = new Usuario
        {
            IdRol = (byte)Rol.Ciudadano,
            Nombre = "Ana",
            Apellido = "Perez",
            Email = "ana.perez@ejemplo.com",
            Telefono = "8095550001",
            PasswordHash = "hash_de_prueba",
            Activo = true
        };

        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();

        var punto = new PuntoInteres
        {
            IdUsuarioAutor = usuario.IdUsuario,
            Nombre = "Parque Central",
            Descripcion = "Parque del sector",
            Direccion = "Calle Principal #1",
            Ubicacion = GeoFactory.CrearPunto(latitud: 18.4861, longitud: -69.9312),
            Activo = true
        };

        db.PuntosInteres.Add(punto);
        await db.SaveChangesAsync();

        var puntoGuardado = await db.PuntosInteres
            .AsNoTracking()
            .SingleAsync(x => x.IdPuntoInteres == punto.IdPuntoInteres);

        Assert.Equal(18.4861, puntoGuardado.Ubicacion.Y, precision: 6);
        Assert.Equal(-69.9312, puntoGuardado.Ubicacion.X, precision: 6);
        Assert.Equal(4326, puntoGuardado.Ubicacion.SRID);
        Assert.Equal(DateTimeKind.Utc, puntoGuardado.FechaRegistro.Kind);

        var puntoParaActualizar = await db.PuntosInteres.SingleAsync(x => x.IdPuntoInteres == punto.IdPuntoInteres);
        puntoParaActualizar.Nombre = "Parque Central Renovado";
        puntoParaActualizar.Descripcion = "Parque del sector renovado";
        await db.SaveChangesAsync();

        var historial = await db.Database.SqlQueryRaw<HistorialPuntoRow>(
            """
            SELECT Nombre
            FROM dbo.PuntoInteresHistorial
            WHERE IdPuntoInteres = {0}
            ORDER BY ValidoHasta DESC
            """,
            punto.IdPuntoInteres).ToListAsync();

        Assert.NotEmpty(historial);
        Assert.Contains(historial, h => h.Nombre == "Parque Central");

        db.Incidencias.Add(new Incidencia
        {
            IdPuntoInteres = punto.IdPuntoInteres,
            IdCategoria = 1,
            IdEstado = (byte)EstadoIncidencia.Pendiente,
            IdPrioridad = (byte)PrioridadIncidencia.Normal,
            IdUsuarioAutor = usuario.IdUsuario,
            Titulo = "Luminaria apagada",
            Descripcion = "No enciende de noche.",
            VotosAFavor = 0,
            VotosEnContra = 0
        });
        await db.SaveChangesAsync();

        var resumen = await db.PuntosInteresResumen
            .AsNoTracking()
            .SingleAsync(x => x.IdPuntoInteres == punto.IdPuntoInteres);

        Assert.Equal("Parque Central Renovado", resumen.Nombre);
        Assert.Equal(1, resumen.IncidenciasVigentes);
        Assert.Equal(1, resumen.IncidenciasAbiertas);
        Assert.Equal(0, resumen.IncidenciasUrgentes);
        Assert.Equal(0, resumen.VotosAFavor);
        Assert.Equal(0, resumen.VotosEnContra);
        Assert.Equal("Con incidencias abiertas", resumen.EstadoDerivado);
        Assert.Equal(4326, resumen.Ubicacion.SRID);
        Assert.Equal(18.4861, resumen.Ubicacion.Y, precision: 6);
        Assert.Equal(-69.9312, resumen.Ubicacion.X, precision: 6);
    }

    private OjoVecinoDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<OjoVecinoDbContext>()
            .UseSqlServer(_fixture.ConnectionString, sql => sql.UseNetTopologySuite())
            .Options;

        return new OjoVecinoDbContext(options);
    }

    private sealed class HistorialPuntoRow
    {
        public string Nombre { get; set; } = string.Empty;
    }
}
