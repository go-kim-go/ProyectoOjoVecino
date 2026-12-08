using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Infrastructure.Persistence;

namespace OjoVecino.Infrastructure.Services;

public sealed partial class RemocionIncidenciasService : IRemocionIncidenciasService
{
    private readonly OjoVecinoDbContext _db;
    private readonly IParametroSistemaProvider _parametros;
    private readonly ILogger<RemocionIncidenciasService> _logger;

    public RemocionIncidenciasService(
        OjoVecinoDbContext db,
        IParametroSistemaProvider parametros,
        ILogger<RemocionIncidenciasService> logger)
    {
        _db = db;
        _parametros = parametros;
        _logger = logger;
    }

    public async Task<int> EjecutarAsync(CancellationToken cancellationToken = default)
    {
        var dias = await _parametros.ObtenerEnteroAsync("DiasSinVotosRemocion", cancellationToken);
        if (dias < 1)
        {
            throw new InvalidOperationException("El parámetro 'DiasSinVotosRemocion' debe ser >= 1.");
        }

        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        // Idempotente y atómico. Coincide con predicado del índice filtrado IX_Incidencia_Remocion.
        var sql = @"
DECLARE @ahora DATETIME2(0) = SYSUTCDATETIME();
DECLARE @removidas TABLE (IdIncidencia INT);

UPDATE dbo.Incidencia
SET    IdEstado = 4, FechaRemocion = @ahora
OUTPUT inserted.IdIncidencia INTO @removidas
WHERE  IdEstado = 1 AND VotosAFavor = 0
  AND  FechaRegistro <= DATEADD(DAY, -@Dias, @ahora);

INSERT INTO dbo.IncidenciaHistorial
       (IdIncidencia, IdTipoEvento, IdUsuario, IdEstadoAnterior, IdEstadoNuevo, Detalle, FechaEvento)
SELECT IdIncidencia, 6, NULL, 1, 4, N'Remoción automática por inactividad', @ahora
FROM   @removidas;

SELECT COUNT(1) FROM @removidas;";

        var conn = _db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
        {
            await _db.Database.OpenConnectionAsync(cancellationToken);
        }

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = _db.Database.CurrentTransaction!.GetDbTransaction();
        cmd.CommandText = sql;
        var p = cmd.CreateParameter();
        p.ParameterName = "@Dias";
        p.Value = dias;
        cmd.Parameters.Add(p);

        var result = await cmd.ExecuteScalarAsync(cancellationToken);
        var removidas = Convert.ToInt32(result, System.Globalization.CultureInfo.InvariantCulture);

        await tx.CommitAsync(cancellationToken);

        LogRemocion(_logger, removidas);
        return removidas;
    }

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Remoción automática ejecutada. Incidencias removidas: {Cantidad}")]
    private static partial void LogRemocion(ILogger logger, int cantidad);
}
