using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Domain.Entities;
using OjoVecino.Domain.Enums;
using OjoVecino.Infrastructure.Persistence;
using OjoVecino.IntegrationTests.Infrastructure;
using Xunit;

namespace OjoVecino.IntegrationTests.Remocion;

[Collection(DatabaseCollection.Name)]
public sealed class RemocionIncidenciasTests
{
    private readonly SqlServerFixture _fixture;

    public RemocionIncidenciasTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Paso9_RemocionAutomatica_FuncionaYEsIdempotente()
    {
        await using var factory = new ApiFactory(_fixture.ConnectionString);
        using var _ = factory.CreateClient();

        int idPendienteVieja;
        int idPendienteReciente;
        int idConVotos;
        int idEnProcesoVieja;

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
            var usuario = new Usuario { IdRol = (byte)Rol.Ciudadano, Nombre = "Autor", Apellido = "Remocion", Email = $"remocion_{Guid.NewGuid():N}@test.local", PasswordHash = "hash", Activo = true };
            db.Usuarios.Add(usuario);
            await db.SaveChangesAsync();

            var punto = new PuntoInteres { IdUsuarioAutor = usuario.IdUsuario, Nombre = "Punto remocion", Descripcion = "Desc", Direccion = "Dir", Ubicacion = OjoVecino.Domain.Common.GeoFactory.CrearPunto(20.70, -103.40), Activo = true };
            db.PuntosInteres.Add(punto);
            await db.SaveChangesAsync();

            db.Incidencias.AddRange(
                new Incidencia { IdPuntoInteres = punto.IdPuntoInteres, IdCategoria = 1, IdEstado = (byte)EstadoIncidencia.Pendiente, IdPrioridad = (byte)PrioridadIncidencia.Normal, IdUsuarioAutor = usuario.IdUsuario, Titulo = "Vieja sin votos", Descripcion = "Debe removerse", VotosAFavor = 0, VotosEnContra = 0, FechaRegistro = DateTime.UtcNow.AddDays(-40) },
                new Incidencia { IdPuntoInteres = punto.IdPuntoInteres, IdCategoria = 1, IdEstado = (byte)EstadoIncidencia.Pendiente, IdPrioridad = (byte)PrioridadIncidencia.Normal, IdUsuarioAutor = usuario.IdUsuario, Titulo = "Reciente", Descripcion = "No remover", VotosAFavor = 0, VotosEnContra = 0, FechaRegistro = DateTime.UtcNow.AddDays(-2) },
                new Incidencia { IdPuntoInteres = punto.IdPuntoInteres, IdCategoria = 1, IdEstado = (byte)EstadoIncidencia.Pendiente, IdPrioridad = (byte)PrioridadIncidencia.Normal, IdUsuarioAutor = usuario.IdUsuario, Titulo = "Con votos", Descripcion = "No remover", VotosAFavor = 3, VotosEnContra = 0, FechaRegistro = DateTime.UtcNow.AddDays(-40) },
                new Incidencia { IdPuntoInteres = punto.IdPuntoInteres, IdCategoria = 1, IdEstado = (byte)EstadoIncidencia.EnProceso, IdPrioridad = (byte)PrioridadIncidencia.Normal, IdUsuarioAutor = usuario.IdUsuario, Titulo = "En proceso vieja", Descripcion = "No remover", VotosAFavor = 0, VotosEnContra = 0, FechaRegistro = DateTime.UtcNow.AddDays(-40) });
            await db.SaveChangesAsync();

            var ids = await db.Incidencias.Where(x => x.IdPuntoInteres == punto.IdPuntoInteres).OrderBy(x => x.IdIncidencia).Select(x => new { x.IdIncidencia, x.Titulo }).ToListAsync();
            idPendienteVieja = ids.Single(x => x.Titulo == "Vieja sin votos").IdIncidencia;
            idPendienteReciente = ids.Single(x => x.Titulo == "Reciente").IdIncidencia;
            idConVotos = ids.Single(x => x.Titulo == "Con votos").IdIncidencia;
            idEnProcesoVieja = ids.Single(x => x.Titulo == "En proceso vieja").IdIncidencia;
        }

        using (var scope = factory.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IRemocionIncidenciasService>();
            var removidas = await service.EjecutarAsync();
            Assert.True(removidas >= 1);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
            var vieja = await db.Incidencias.SingleAsync(x => x.IdIncidencia == idPendienteVieja);
            Assert.Equal((byte)EstadoIncidencia.Removida, vieja.IdEstado);
            Assert.NotNull(vieja.FechaRemocion);

            Assert.Equal((byte)EstadoIncidencia.Pendiente, (await db.Incidencias.SingleAsync(x => x.IdIncidencia == idPendienteReciente)).IdEstado);
            Assert.Equal((byte)EstadoIncidencia.Pendiente, (await db.Incidencias.SingleAsync(x => x.IdIncidencia == idConVotos)).IdEstado);
            Assert.Equal((byte)EstadoIncidencia.EnProceso, (await db.Incidencias.SingleAsync(x => x.IdIncidencia == idEnProcesoVieja)).IdEstado);

            var historial = await db.IncidenciasHistorial.Where(x => x.IdIncidencia == idPendienteVieja && x.IdTipoEvento == (byte)TipoEventoHistorial.Remocion).ToListAsync();
            Assert.Single(historial);
            Assert.Null(historial[0].IdUsuario);
            Assert.Equal((byte)EstadoIncidencia.Pendiente, historial[0].IdEstadoAnterior);
            Assert.Equal((byte)EstadoIncidencia.Removida, historial[0].IdEstadoNuevo);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IRemocionIncidenciasService>();
            var removidas2 = await service.EjecutarAsync();
            var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
            var historialCount = await db.IncidenciasHistorial.CountAsync(x => x.IdIncidencia == idPendienteVieja && x.IdTipoEvento == (byte)TipoEventoHistorial.Remocion);
            Assert.Equal(1, historialCount);
            Assert.True(removidas2 >= 0);
        }
    }
}