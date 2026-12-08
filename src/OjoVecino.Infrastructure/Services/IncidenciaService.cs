using Microsoft.EntityFrameworkCore;
using OjoVecino.Application.Common;
using OjoVecino.Application.Incidencias;
using OjoVecino.Domain.Entities;
using OjoVecino.Domain.Enums;
using OjoVecino.Infrastructure.Persistence;

namespace OjoVecino.Infrastructure.Services;

public sealed class IncidenciaService : IIncidenciaService
{
    private readonly OjoVecinoDbContext _db;

    public IncidenciaService(OjoVecinoDbContext db)
    {
        _db = db;
    }

    public async Task<IncidenciaDetalleResponse> CrearEnPuntoAsync(int idPuntoInteres, int idUsuario, CrearIncidenciaRequest request, CancellationToken cancellationToken = default)
    {
        var punto = await _db.PuntosInteres.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdPuntoInteres == idPuntoInteres, cancellationToken);
        if (punto is null || !punto.Activo)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "El punto de interés no existe.");
        }

        var categoria = await _db.CategoriasIncidencia.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdCategoria == request.IdCategoria, cancellationToken);
        if (categoria is null || !categoria.Activo)
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "La categoría indicada no existe o no está activa.");
        }

        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        var incidencia = new Incidencia
        {
            IdPuntoInteres = idPuntoInteres,
            IdCategoria = request.IdCategoria,
            IdEstado = (byte)EstadoIncidencia.Pendiente,
            IdPrioridad = (byte)PrioridadIncidencia.Normal,
            IdUsuarioAutor = idUsuario,
            Titulo = request.Titulo.Trim(),
            Descripcion = request.Descripcion.Trim(),
            VotosAFavor = 0,
            VotosEnContra = 0
        };
        _db.Incidencias.Add(incidencia);
        await _db.SaveChangesAsync(cancellationToken);

        _db.IncidenciasHistorial.Add(new IncidenciaHistorial
        {
            IdIncidencia = incidencia.IdIncidencia,
            IdTipoEvento = (byte)TipoEventoHistorial.Creacion,
            IdUsuario = idUsuario,
            IdEstadoNuevo = (byte)EstadoIncidencia.Pendiente,
            IdPrioridadNueva = (byte)PrioridadIncidencia.Normal,
            IdCategoriaNueva = request.IdCategoria
        });
        await _db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return await ObtenerDetalleAsync(incidencia.IdIncidencia, new UsuarioActual(idUsuario, Rol.Ciudadano.ToString()), cancellationToken);
    }

    public async Task<PaginacionResponse<IncidenciaListaItemResponse>> ListarPorPuntoAsync(int idPuntoInteres, IncidenciasPuntoQuery query, CancellationToken cancellationToken = default)
    {
        var puntoExiste = await _db.PuntosInteres.AsNoTracking().AnyAsync(x => x.IdPuntoInteres == idPuntoInteres && x.Activo, cancellationToken);
        if (!puntoExiste)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "El punto de interés no existe.");
        }

        var pag = new PaginacionRequest(query.Pagina, query.TamanoPagina);
        var q = _db.Incidencias.AsNoTracking()
            .Where(x => x.IdPuntoInteres == idPuntoInteres && x.IdEstado != (byte)EstadoIncidencia.Removida);

        if (query.IdEstado.HasValue)
        {
            q = q.Where(x => x.IdEstado == query.IdEstado.Value);
        }

        if (query.IdPrioridad.HasValue)
        {
            q = q.Where(x => x.IdPrioridad == query.IdPrioridad.Value);
        }

        q = query.Orden?.Trim().ToLowerInvariant() switch
        {
            "votos" => q.OrderByDescending(x => x.VotosAFavor).ThenByDescending(x => x.FechaRegistro).ThenByDescending(x => x.IdIncidencia),
            _ => q.OrderByDescending(x => x.FechaRegistro).ThenByDescending(x => x.IdIncidencia)
        };

        var total = await q.CountAsync(cancellationToken);
        var items = await q
            .Skip((pag.PaginaNormalizada - 1) * pag.TamanoPaginaNormalizado)
            .Take(pag.TamanoPaginaNormalizado)
            .Select(x => new IncidenciaListaItemResponse(
                x.IdIncidencia, x.IdPuntoInteres, x.Titulo, x.Descripcion,
                x.IdCategoria, x.Categoria!.Nombre,
                x.IdEstado, ((EstadoIncidencia)x.IdEstado).ToString(),
                x.IdPrioridad, ((PrioridadIncidencia)x.IdPrioridad).ToString(),
                x.VotosAFavor, x.VotosEnContra, x.FechaRegistro, x.FechaResolucion, x.FechaRemocion))
            .ToListAsync(cancellationToken);

        return new PaginacionResponse<IncidenciaListaItemResponse>(items, pag.PaginaNormalizada, pag.TamanoPaginaNormalizado, total, (int)Math.Ceiling(total / (double)pag.TamanoPaginaNormalizado));
    }

    public async Task<PaginacionResponse<IncidenciaListaItemResponse>> ListarMiasAsync(int idUsuario, int pagina, int tamanoPagina, CancellationToken cancellationToken = default)
    {
        var pag = new PaginacionRequest(pagina, tamanoPagina);
        var q = _db.Incidencias.AsNoTracking()
            .Where(x => x.IdUsuarioAutor == idUsuario)
            .OrderByDescending(x => x.FechaRegistro).ThenByDescending(x => x.IdIncidencia);

        var total = await q.CountAsync(cancellationToken);
        var items = await q
            .Skip((pag.PaginaNormalizada - 1) * pag.TamanoPaginaNormalizado)
            .Take(pag.TamanoPaginaNormalizado)
            .Select(x => new IncidenciaListaItemResponse(
                x.IdIncidencia, x.IdPuntoInteres, x.Titulo, x.Descripcion,
                x.IdCategoria, x.Categoria!.Nombre,
                x.IdEstado, ((EstadoIncidencia)x.IdEstado).ToString(),
                x.IdPrioridad, ((PrioridadIncidencia)x.IdPrioridad).ToString(),
                x.VotosAFavor, x.VotosEnContra, x.FechaRegistro, x.FechaResolucion, x.FechaRemocion))
            .ToListAsync(cancellationToken);

        return new PaginacionResponse<IncidenciaListaItemResponse>(items, pag.PaginaNormalizada, pag.TamanoPaginaNormalizado, total, (int)Math.Ceiling(total / (double)pag.TamanoPaginaNormalizado));
    }

    public async Task<IncidenciaDetalleResponse> ObtenerDetalleAsync(int idIncidencia, UsuarioActual? usuarioActual, CancellationToken cancellationToken = default)
    {
        var x = await _db.Incidencias.AsNoTracking()
            .Include(i => i.Categoria)
            .Include(i => i.UsuarioAutor)
            .SingleOrDefaultAsync(i => i.IdIncidencia == idIncidencia, cancellationToken);

        if (x is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "La incidencia no existe.");
        }

        AsegurarVisible(x, usuarioActual);

        bool? miVoto = null;
        var esAutor = usuarioActual is not null && usuarioActual.IdUsuario == x.IdUsuarioAutor;
        if (usuarioActual is not null)
        {
            var voto = await _db.VotosIncidencia.AsNoTracking()
                .Where(v => v.IdIncidencia == idIncidencia && v.IdUsuario == usuarioActual.IdUsuario)
                .Select(v => (bool?)v.EsAFavor)
                .SingleOrDefaultAsync(cancellationToken);
            miVoto = voto;
        }

        return MapDetalle(x, miVoto, esAutor);
    }

    public async Task<IReadOnlyList<IncidenciaHistorialItemResponse>> ObtenerHistorialAsync(int idIncidencia, UsuarioActual? usuarioActual, CancellationToken cancellationToken = default)
    {
        var incidencia = await _db.Incidencias.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdIncidencia == idIncidencia, cancellationToken);
        if (incidencia is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "La incidencia no existe.");
        }

        AsegurarVisible(incidencia, usuarioActual);

        return await _db.IncidenciasHistorial.AsNoTracking()
            .Where(x => x.IdIncidencia == idIncidencia)
            .OrderBy(x => x.FechaEvento).ThenBy(x => x.IdHistorial)
            .Select(x => new IncidenciaHistorialItemResponse(
                x.IdHistorial,
                x.IdTipoEvento,
                ((TipoEventoHistorial)x.IdTipoEvento).ToString(),
                x.IdUsuario,
                x.IdComentario,
                x.IdEstadoAnterior,
                x.IdEstadoNuevo,
                x.IdPrioridadAnterior,
                x.IdPrioridadNueva,
                x.IdCategoriaAnterior,
                x.IdCategoriaNueva,
                x.Detalle,
                x.FechaEvento))
            .ToListAsync(cancellationToken);
    }

    public async Task<IncidenciaDetalleResponse> EditarAsync(int idIncidencia, int idUsuario, EditarIncidenciaRequest request, CancellationToken cancellationToken = default)
    {
        var incidencia = await _db.Incidencias.Include(x => x.Categoria).Include(x => x.UsuarioAutor)
            .SingleOrDefaultAsync(x => x.IdIncidencia == idIncidencia, cancellationToken);
        if (incidencia is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "La incidencia no existe.");
        }

        if (incidencia.IdUsuarioAutor != idUsuario)
        {
            throw ApiException.Forbidden(ErrorCodes.NoAutorizado, "Solo el autor puede editar la incidencia.");
        }

        if (incidencia.IdEstado != (byte)EstadoIncidencia.Pendiente)
        {
            throw ApiException.Conflict(ErrorCodes.ConflictoEstado, "Solo se puede editar una incidencia en estado Pendiente.");
        }

        var categoria = await _db.CategoriasIncidencia.AsNoTracking().SingleOrDefaultAsync(x => x.IdCategoria == request.IdCategoria, cancellationToken);
        if (categoria is null || !categoria.Activo)
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "La categoría indicada no existe o no está activa.");
        }

        var tituloNuevo = request.Titulo.Trim();
        var descNueva = request.Descripcion.Trim();
        var cambiosTexto = new List<string>();

        if (!string.Equals(incidencia.Titulo, tituloNuevo, StringComparison.Ordinal))
        {
            cambiosTexto.Add($"Título: {incidencia.Titulo} -> {tituloNuevo}");
        }

        if (!string.Equals(incidencia.Descripcion, descNueva, StringComparison.Ordinal))
        {
            cambiosTexto.Add("Descripción modificada");
        }

        var cambioCategoria = incidencia.IdCategoria != request.IdCategoria;
        var sinCambios = cambiosTexto.Count == 0 && !cambioCategoria;
        if (sinCambios)
        {
            return await ObtenerDetalleAsync(idIncidencia, new UsuarioActual(idUsuario, Rol.Ciudadano.ToString()), cancellationToken);
        }

        var afectados = await _db.Incidencias
            .Where(x => x.IdIncidencia == idIncidencia && x.IdEstado == (byte)EstadoIncidencia.Pendiente && x.IdUsuarioAutor == idUsuario)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Titulo, tituloNuevo)
                .SetProperty(x => x.Descripcion, descNueva)
                .SetProperty(x => x.IdCategoria, request.IdCategoria), cancellationToken);
        if (afectados == 0)
        {
            throw ApiException.Conflict(ErrorCodes.ConflictoConcurrencia, "La incidencia cambió de estado o no pudo editarse.");
        }

        if (cambiosTexto.Count > 0)
        {
            var detalleEdicion = string.Join("; ", cambiosTexto);
            if (detalleEdicion.Length > 500)
            {
                detalleEdicion = detalleEdicion[..500];
            }

            _db.IncidenciasHistorial.Add(new IncidenciaHistorial
            {
                IdIncidencia = idIncidencia,
                IdTipoEvento = (byte)TipoEventoHistorial.Edicion,
                IdUsuario = idUsuario,
                Detalle = detalleEdicion
            });
        }

        if (cambioCategoria)
        {
            _db.IncidenciasHistorial.Add(new IncidenciaHistorial
            {
                IdIncidencia = idIncidencia,
                IdTipoEvento = (byte)TipoEventoHistorial.CambioCategoria,
                IdUsuario = idUsuario,
                IdCategoriaAnterior = incidencia.IdCategoria,
                IdCategoriaNueva = request.IdCategoria
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await ObtenerDetalleAsync(idIncidencia, new UsuarioActual(idUsuario, Rol.Ciudadano.ToString()), cancellationToken);
    }

    public async Task<IncidenciaDetalleResponse> CambiarEstadoAsync(int idIncidencia, UsuarioActual usuarioActual, CambiarEstadoIncidenciaRequest request, CancellationToken cancellationToken = default)
    {
        var incidencia = await _db.Incidencias.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdIncidencia == idIncidencia, cancellationToken);
        if (incidencia is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "La incidencia no existe.");
        }

        var esAutor = incidencia.IdUsuarioAutor == usuarioActual.IdUsuario;
        var esAdmin = string.Equals(usuarioActual.Rol, Rol.Administrador.ToString(), StringComparison.Ordinal);

        if (!esAutor)
        {
            if (esAdmin)
            {
                var autor = await _db.Usuarios.AsNoTracking()
                    .Where(x => x.IdUsuario == incidencia.IdUsuarioAutor)
                    .Select(x => new { x.Activo })
                    .SingleAsync(cancellationToken);
                if (autor.Activo)
                {
                    throw ApiException.Forbidden(ErrorCodes.NoAutorizado, "Solo el autor puede cambiar el estado de la incidencia.");
                }
                // admin respaldando autor inactivo: permitido
            }
            else
            {
                throw ApiException.Forbidden(ErrorCodes.NoAutorizado, "Solo el autor puede cambiar el estado de la incidencia.");
            }
        }

        if (request.IdEstado == incidencia.IdEstado)
        {
            throw ApiException.Conflict(ErrorCodes.TransicionInvalida, "La transición de estado no es válida.");
        }

        var desde = (EstadoIncidencia)incidencia.IdEstado;
        var hacia = (EstadoIncidencia)request.IdEstado;

        var esT1 = desde == EstadoIncidencia.Pendiente && hacia == EstadoIncidencia.EnProceso;
        var esT2 = desde == EstadoIncidencia.EnProceso && hacia == EstadoIncidencia.Resuelta;
        var esT3 = desde == EstadoIncidencia.Pendiente && hacia == EstadoIncidencia.Resuelta;
        var esT4 = desde == EstadoIncidencia.Resuelta && hacia == EstadoIncidencia.EnProceso;

        if (!(esT1 || esT2 || esT3 || esT4))
        {
            throw ApiException.Conflict(ErrorCodes.TransicionInvalida, "La transición de estado no es válida.");
        }

        int? idComentario = request.IdComentario;
        if (esT2 || esT3)
        {
            if (!idComentario.HasValue)
            {
                throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "Se requiere un comentario con evidencia para resolver la incidencia.");
            }

            var comentarioValido = await _db.Comentarios.AsNoTracking()
                .Where(c => c.IdComentario == idComentario.Value && c.IdIncidencia == idIncidencia)
                .Select(c => new { c.IdComentario, TieneEvidencia = _db.Evidencias.Any(e => e.IdComentario == c.IdComentario) })
                .SingleOrDefaultAsync(cancellationToken);

            if (comentarioValido is null)
            {
                throw ApiException.Conflict(ErrorCodes.ComentarioSinEvidencia, "El comentario indicado no pertenece a la incidencia o no tiene evidencia.");
            }

            if (!comentarioValido.TieneEvidencia)
            {
                throw ApiException.Conflict(ErrorCodes.ComentarioSinEvidencia, "El comentario indicado no tiene evidencia.");
            }
        }

        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        int afectados;
        var ahora = DateTime.UtcNow;
        if (esT2 || esT3)
        {
            afectados = await _db.Incidencias
                .Where(x => x.IdIncidencia == idIncidencia && x.IdEstado == incidencia.IdEstado)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.IdEstado, request.IdEstado)
                    .SetProperty(x => x.FechaResolucion, (DateTime?)ahora), cancellationToken);
        }
        else if (esT4)
        {
            afectados = await _db.Incidencias
                .Where(x => x.IdIncidencia == idIncidencia && x.IdEstado == incidencia.IdEstado)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.IdEstado, request.IdEstado)
                    .SetProperty(x => x.FechaResolucion, (DateTime?)null), cancellationToken);
        }
        else
        {
            afectados = await _db.Incidencias
                .Where(x => x.IdIncidencia == idIncidencia && x.IdEstado == incidencia.IdEstado)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.IdEstado, request.IdEstado), cancellationToken);
        }

        if (afectados == 0)
        {
            throw ApiException.Conflict(ErrorCodes.ConflictoConcurrencia, "La incidencia cambió de estado. Recarga e intenta de nuevo.");
        }

        _db.IncidenciasHistorial.Add(new IncidenciaHistorial
        {
            IdIncidencia = idIncidencia,
            IdTipoEvento = (byte)TipoEventoHistorial.CambioEstado,
            IdUsuario = usuarioActual.IdUsuario,
            IdComentario = (esT2 || esT3) ? idComentario : null,
            IdEstadoAnterior = incidencia.IdEstado,
            IdEstadoNuevo = request.IdEstado
        });
        await _db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return await ObtenerDetalleAsync(idIncidencia, usuarioActual, cancellationToken);
    }

    private static void AsegurarVisible(Incidencia incidencia, UsuarioActual? usuarioActual)
    {
        if (incidencia.IdEstado != (byte)EstadoIncidencia.Removida)
        {
            return;
        }

        var esAutor = usuarioActual is not null && usuarioActual.IdUsuario == incidencia.IdUsuarioAutor;
        var esAdmin = usuarioActual is not null && string.Equals(usuarioActual.Rol, Rol.Administrador.ToString(), StringComparison.Ordinal);
        if (esAutor || esAdmin)
        {
            return;
        }

        throw ApiException.NotFound(ErrorCodes.NoEncontrado, "La incidencia no existe.");
    }

    private static IncidenciaDetalleResponse MapDetalle(Incidencia x, bool? miVoto, bool esAutor)
    {
        var inicial = string.IsNullOrWhiteSpace(x.UsuarioAutor?.Apellido)
            ? string.Empty
            : x.UsuarioAutor!.Apellido.Trim()[..1].ToUpperInvariant();
        return new IncidenciaDetalleResponse(
            x.IdIncidencia,
            x.IdPuntoInteres,
            x.Titulo,
            x.Descripcion,
            x.IdCategoria,
            x.Categoria?.Nombre ?? string.Empty,
            x.IdEstado,
            ((EstadoIncidencia)x.IdEstado).ToString(),
            x.IdPrioridad,
            ((PrioridadIncidencia)x.IdPrioridad).ToString(),
            x.IdUsuarioAutor,
            new AutorPublicoResponse(x.IdUsuarioAutor, x.UsuarioAutor?.Nombre ?? string.Empty, inicial),
            x.VotosAFavor,
            x.VotosEnContra,
            x.FechaRegistro,
            x.FechaResolucion,
            x.FechaRemocion,
            miVoto,
            esAutor);
    }
}
