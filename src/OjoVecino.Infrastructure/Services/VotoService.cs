using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OjoVecino.Application.Common;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Application.Votos;
using OjoVecino.Domain.Entities;
using OjoVecino.Domain.Enums;
using OjoVecino.Infrastructure.Persistence;

namespace OjoVecino.Infrastructure.Services;

public sealed class VotoService : IVotoService
{
    private readonly OjoVecinoDbContext _db;
    private readonly IParametroSistemaProvider _parametros;

    public VotoService(OjoVecinoDbContext db, IParametroSistemaProvider parametros)
    {
        _db = db;
        _parametros = parametros;
    }

    public async Task<VotoResponse> VotarAsync(int idIncidencia, int idUsuario, bool esAFavor, CancellationToken cancellationToken = default)
    {
        var umbral = await _parametros.ObtenerEnteroAsync("UmbralVotosUrgente", cancellationToken);

        for (var intento = 0; intento < 2; intento++)
        {
            var incidencia = await ObtenerIncidenciaAsync(idIncidencia, cancellationToken);
            ValidarVotable(incidencia, idUsuario);

            var votoExistente = await _db.VotosIncidencia.AsNoTracking()
                .SingleOrDefaultAsync(x => x.IdIncidencia == idIncidencia && x.IdUsuario == idUsuario, cancellationToken);

            if (votoExistente is null)
            {
                try
                {
                    await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);
                    _db.VotosIncidencia.Add(new VotoIncidencia
                    {
                        IdIncidencia = idIncidencia,
                        IdUsuario = idUsuario,
                        EsAFavor = esAFavor
                    });
                    await _db.SaveChangesAsync(cancellationToken);

                    var deltaFavor = esAFavor ? 1 : 0;
                    var deltaContra = esAFavor ? 0 : 1;
                    var afectados = await _db.Incidencias
                        .Where(x => x.IdIncidencia == idIncidencia && (x.IdEstado == (byte)EstadoIncidencia.Pendiente || x.IdEstado == (byte)EstadoIncidencia.EnProceso))
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(x => x.VotosAFavor, x => x.VotosAFavor + deltaFavor)
                            .SetProperty(x => x.VotosEnContra, x => x.VotosEnContra + deltaContra), cancellationToken);

                    if (afectados == 0)
                    {
                        throw ApiException.Conflict(ErrorCodes.ConflictoEstado, "La incidencia no está en un estado que permita votar.");
                    }

                    await PromoverSiCorrespondeAsync(idIncidencia, umbral, cancellationToken);
                    await tx.CommitAsync(cancellationToken);
                    return await ObtenerRespuestaAsync(idIncidencia, idUsuario, cancellationToken);
                }
                catch (DbUpdateException ex) when (EsConflictoUnicidad(ex) && intento == 0)
                {
                    // Doble envío concurrente: reintentar una vez como actualización.
                    _db.ChangeTracker.Clear();
                    continue;
                }
            }

            if (votoExistente.EsAFavor == esAFavor)
            {
                return await ObtenerRespuestaAsync(idIncidencia, idUsuario, cancellationToken);
            }

            await using (var tx = await _db.Database.BeginTransactionAsync(cancellationToken))
            {
                var cambiados = await _db.VotosIncidencia
                    .Where(x => x.IdVoto == votoExistente.IdVoto && x.EsAFavor == votoExistente.EsAFavor)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(x => x.EsAFavor, esAFavor)
                        .SetProperty(x => x.FechaModificacion, DateTime.UtcNow), cancellationToken);

                if (cambiados == 0)
                {
                    // Otro hilo lo cambió; reintentar.
                    _db.ChangeTracker.Clear();
                    continue;
                }

                var deltaFavor = esAFavor ? 1 : -1;
                var deltaContra = esAFavor ? -1 : 1;
                var afectados = await _db.Incidencias
                    .Where(x => x.IdIncidencia == idIncidencia && (x.IdEstado == (byte)EstadoIncidencia.Pendiente || x.IdEstado == (byte)EstadoIncidencia.EnProceso))
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(x => x.VotosAFavor, x => x.VotosAFavor + deltaFavor)
                        .SetProperty(x => x.VotosEnContra, x => x.VotosEnContra + deltaContra), cancellationToken);

                if (afectados == 0)
                {
                    throw ApiException.Conflict(ErrorCodes.ConflictoEstado, "La incidencia no está en un estado que permita votar.");
                }

                await PromoverSiCorrespondeAsync(idIncidencia, umbral, cancellationToken);
                await tx.CommitAsync(cancellationToken);
            }

            return await ObtenerRespuestaAsync(idIncidencia, idUsuario, cancellationToken);
        }

        // Reintento agotado por carrera extrema: leer estado actual.
        return await ObtenerRespuestaAsync(idIncidencia, idUsuario, cancellationToken);
    }

    public async Task<VotoResponse?> RetirarVotoAsync(int idIncidencia, int idUsuario, CancellationToken cancellationToken = default)
    {
        var incidencia = await ObtenerIncidenciaAsync(idIncidencia, cancellationToken);
        if (incidencia.IdEstado != (byte)EstadoIncidencia.Pendiente && incidencia.IdEstado != (byte)EstadoIncidencia.EnProceso)
        {
            throw ApiException.Conflict(ErrorCodes.ConflictoEstado, "La incidencia no está en un estado que permita votar.");
        }

        var voto = await _db.VotosIncidencia
            .SingleOrDefaultAsync(x => x.IdIncidencia == idIncidencia && x.IdUsuario == idUsuario, cancellationToken);
        if (voto is null)
        {
            return null;
        }

        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        var eliminado = await _db.VotosIncidencia
            .Where(x => x.IdVoto == voto.IdVoto)
            .ExecuteDeleteAsync(cancellationToken);

        if (eliminado > 0)
        {
            var deltaFavor = voto.EsAFavor ? -1 : 0;
            var deltaContra = voto.EsAFavor ? 0 : -1;
            var afectados = await _db.Incidencias
                .Where(x => x.IdIncidencia == idIncidencia && (x.IdEstado == (byte)EstadoIncidencia.Pendiente || x.IdEstado == (byte)EstadoIncidencia.EnProceso))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.VotosAFavor, x => x.VotosAFavor + deltaFavor)
                    .SetProperty(x => x.VotosEnContra, x => x.VotosEnContra + deltaContra), cancellationToken);

            if (afectados == 0)
            {
                throw ApiException.Conflict(ErrorCodes.ConflictoEstado, "La incidencia no está en un estado que permita votar.");
            }
        }

        await tx.CommitAsync(cancellationToken);
        return null;
    }

    private async Task PromoverSiCorrespondeAsync(int idIncidencia, int umbral, CancellationToken cancellationToken)
    {
        var promovidos = await _db.Incidencias
            .Where(x => x.IdIncidencia == idIncidencia
                && x.IdPrioridad == (byte)PrioridadIncidencia.Normal
                && x.VotosAFavor > umbral)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.IdPrioridad, (byte)PrioridadIncidencia.Urgente), cancellationToken);

        if (promovidos == 1)
        {
            _db.IncidenciasHistorial.Add(new IncidenciaHistorial
            {
                IdIncidencia = idIncidencia,
                IdTipoEvento = (byte)TipoEventoHistorial.CambioPrioridad,
                IdUsuario = null,
                IdPrioridadAnterior = (byte)PrioridadIncidencia.Normal,
                IdPrioridadNueva = (byte)PrioridadIncidencia.Urgente,
                Detalle = "Promoción automática por votos"
            });
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<Incidencia> ObtenerIncidenciaAsync(int idIncidencia, CancellationToken cancellationToken)
    {
        var incidencia = await _db.Incidencias.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdIncidencia == idIncidencia, cancellationToken);
        if (incidencia is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "La incidencia no existe.");
        }

        return incidencia;
    }

    private static void ValidarVotable(Incidencia incidencia, int idUsuario)
    {
        if (incidencia.IdUsuarioAutor == idUsuario)
        {
            throw ApiException.Forbidden(ErrorCodes.AutorNoPuedeVotar, "El autor no puede votar su propia incidencia.");
        }

        if (incidencia.IdEstado != (byte)EstadoIncidencia.Pendiente && incidencia.IdEstado != (byte)EstadoIncidencia.EnProceso)
        {
            throw ApiException.Conflict(ErrorCodes.ConflictoEstado, "La incidencia no está en un estado que permita votar.");
        }
    }

    private async Task<VotoResponse> ObtenerRespuestaAsync(int idIncidencia, int idUsuario, CancellationToken cancellationToken)
    {
        var incidencia = await _db.Incidencias.AsNoTracking()
            .Where(x => x.IdIncidencia == idIncidencia)
            .Select(x => new { x.IdIncidencia, x.VotosAFavor, x.VotosEnContra, x.IdPrioridad })
            .SingleAsync(cancellationToken);

        var miVoto = await _db.VotosIncidencia.AsNoTracking()
            .Where(x => x.IdIncidencia == idIncidencia && x.IdUsuario == idUsuario)
            .Select(x => (bool?)x.EsAFavor)
            .SingleOrDefaultAsync(cancellationToken);

        return new VotoResponse(
            incidencia.IdIncidencia,
            incidencia.VotosAFavor,
            incidencia.VotosEnContra,
            incidencia.IdPrioridad,
            ((PrioridadIncidencia)incidencia.IdPrioridad).ToString(),
            miVoto);
    }

    private static bool EsConflictoUnicidad(DbUpdateException ex)
    {
        if (ex.InnerException is SqlException sqlEx)
        {
            return sqlEx.Number == 2601 || sqlEx.Number == 2627;
        }

        return false;
    }
}
