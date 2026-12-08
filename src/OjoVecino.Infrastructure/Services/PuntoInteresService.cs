using Microsoft.EntityFrameworkCore;
using OjoVecino.Application.Common;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Application.PuntosInteres;
using OjoVecino.Domain.Common;
using OjoVecino.Domain.Entities;
using OjoVecino.Domain.Enums;
using OjoVecino.Infrastructure.Persistence;

namespace OjoVecino.Infrastructure.Services;

public sealed class PuntoInteresService : IPuntoInteresService
{
    private readonly OjoVecinoDbContext _db;
    private readonly IParametroSistemaProvider _parametros;

    public PuntoInteresService(OjoVecinoDbContext db, IParametroSistemaProvider parametros)
    {
        _db = db;
        _parametros = parametros;
    }

    public async Task<PaginacionResponse<PuntoInteresBusquedaItemResponse>> BuscarAsync(BuscarPuntosRequest request, CancellationToken cancellationToken = default)
    {
        ValidarCoordenadas(request.Latitud, request.Longitud);

        var radioPorDefecto = await _parametros.ObtenerEnteroAsync("RadioBusquedaPorDefectoMetros", cancellationToken);
        var radioMaximo = await _parametros.ObtenerEnteroAsync("RadioBusquedaMaximoMetros", cancellationToken);
        var maxResultados = await _parametros.ObtenerEnteroAsync("MaxResultadosBusqueda", cancellationToken);

        var radio = request.RadioMetros ?? radioPorDefecto;
        if (radio < 1 || radio > radioMaximo)
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, $"El radio debe estar entre 1 y {radioMaximo} metros.");
        }

        var paginacion = new PaginacionRequest(request.Pagina, request.TamanoPagina);
        var origen = GeoFactory.CrearPunto(request.Latitud, request.Longitud);

        var query = _db.PuntosInteresResumen
            .AsNoTracking()
            .Where(x => x.Ubicacion.IsWithinDistance(origen, radio));

        if (request.SoloAbiertos == true)
        {
            query = query.Where(x => x.IncidenciasAbiertas > 0);
        }

        var baseQuery = query
            .Select(x => new
            {
                Punto = x,
                DistanciaMetros = x.Ubicacion.Distance(origen)
            })
            .OrderBy(x => x.DistanciaMetros)
            .ThenBy(x => x.Punto.IdPuntoInteres)
            .Take(maxResultados);

        var totalItems = await baseQuery.CountAsync(cancellationToken);
        var items = await baseQuery
            .Skip((paginacion.PaginaNormalizada - 1) * paginacion.TamanoPaginaNormalizado)
            .Take(paginacion.TamanoPaginaNormalizado)
            .Select(x => new PuntoInteresBusquedaItemResponse(
                x.Punto.IdPuntoInteres,
                x.Punto.Nombre,
                x.Punto.Descripcion,
                x.Punto.Direccion,
                x.Punto.Ubicacion.Y,
                x.Punto.Ubicacion.X,
                x.DistanciaMetros,
                x.Punto.IncidenciasVigentes,
                x.Punto.IncidenciasAbiertas,
                x.Punto.IncidenciasUrgentes,
                x.Punto.VotosAFavor,
                x.Punto.VotosEnContra,
                x.Punto.EstadoDerivado))
            .ToListAsync(cancellationToken);

        var totalPaginas = (int)Math.Ceiling(totalItems / (double)paginacion.TamanoPaginaNormalizado);
        return new PaginacionResponse<PuntoInteresBusquedaItemResponse>(
            items,
            paginacion.PaginaNormalizada,
            paginacion.TamanoPaginaNormalizado,
            totalItems,
            totalPaginas);
    }

    public async Task<IReadOnlyList<PuntoInteresDuplicadoResponse>> BuscarDuplicadosAsync(DuplicadosPuntoRequest request, CancellationToken cancellationToken = default)
    {
        ValidarCoordenadas(request.Latitud, request.Longitud);
        var radio = await _parametros.ObtenerEnteroAsync("RadioDuplicadosMetros", cancellationToken);
        var origen = GeoFactory.CrearPunto(request.Latitud, request.Longitud);

        return await _db.PuntosInteres
            .AsNoTracking()
            .Where(x => x.Activo && x.Ubicacion.IsWithinDistance(origen, radio))
            .OrderBy(x => x.Ubicacion.Distance(origen))
            .ThenBy(x => x.IdPuntoInteres)
            .Take(10)
            .Select(x => new PuntoInteresDuplicadoResponse(
                x.IdPuntoInteres,
                x.Nombre,
                x.Descripcion,
                x.Direccion,
                x.Ubicacion.Distance(origen)))
            .ToListAsync(cancellationToken);
    }

    public async Task<PuntoInteresDetalleResponse> CrearAsync(int idUsuario, CrearPuntoInteresRequest request, CancellationToken cancellationToken = default)
    {
        ValidarCoordenadas(request.Latitud, request.Longitud);

        var categoria = await _db.CategoriasIncidencia
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdCategoria == request.Incidencia.IdCategoria, cancellationToken);
        if (categoria is null)
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "La categoría indicada no existe.");
        }
        if (!categoria.Activo)
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "La categoría indicada no está activa.");
        }

        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        var punto = new PuntoInteres
        {
            IdUsuarioAutor = idUsuario,
            Nombre = request.Nombre.Trim(),
            Descripcion = request.Descripcion.Trim(),
            Direccion = string.IsNullOrWhiteSpace(request.Direccion) ? null : request.Direccion.Trim(),
            Ubicacion = GeoFactory.CrearPunto(request.Latitud, request.Longitud),
            Activo = true
        };
        _db.PuntosInteres.Add(punto);
        await _db.SaveChangesAsync(cancellationToken);

        var incidencia = new Incidencia
        {
            IdPuntoInteres = punto.IdPuntoInteres,
            IdCategoria = request.Incidencia.IdCategoria,
            IdEstado = (byte)EstadoIncidencia.Pendiente,
            IdPrioridad = (byte)PrioridadIncidencia.Normal,
            IdUsuarioAutor = idUsuario,
            Titulo = request.Incidencia.Titulo.Trim(),
            Descripcion = request.Incidencia.Descripcion.Trim(),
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
            IdCategoriaNueva = request.Incidencia.IdCategoria
        });
        await _db.SaveChangesAsync(cancellationToken);

        await tx.CommitAsync(cancellationToken);

        return await ObtenerDetalleAsync(punto.IdPuntoInteres, cancellationToken);
    }

    public async Task<PuntoInteresDetalleResponse> ObtenerDetalleAsync(int idPuntoInteres, CancellationToken cancellationToken = default)
    {
        var punto = await _db.PuntosInteresResumen
            .AsNoTracking()
            .Where(x => x.IdPuntoInteres == idPuntoInteres)
            .Select(x => new PuntoInteresDetalleResponse(
                x.IdPuntoInteres,
                x.Nombre,
                x.Descripcion,
                x.Direccion,
                x.Ubicacion.Y,
                x.Ubicacion.X,
                x.IncidenciasVigentes,
                x.IncidenciasAbiertas,
                x.IncidenciasUrgentes,
                x.VotosAFavor,
                x.VotosEnContra,
                x.EstadoDerivado))
            .SingleOrDefaultAsync(cancellationToken);

        if (punto is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "El punto de interés no existe o no tiene incidencias vigentes.");
        }

        return punto;
    }

    public async Task<PuntoInteresDetalleResponse> ActualizarAsync(int idPuntoInteres, int idUsuario, ActualizarPuntoInteresRequest request, CancellationToken cancellationToken = default)
    {
        var punto = await _db.PuntosInteres.SingleOrDefaultAsync(x => x.IdPuntoInteres == idPuntoInteres, cancellationToken);
        if (punto is null || !punto.Activo)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "El punto de interés no existe.");
        }

        if (punto.IdUsuarioAutor != idUsuario)
        {
            throw ApiException.Forbidden(ErrorCodes.NoAutorizado, "Solo el autor del punto puede editarlo.");
        }

        punto.Nombre = request.Nombre.Trim();
        punto.Descripcion = request.Descripcion.Trim();
        punto.Direccion = string.IsNullOrWhiteSpace(request.Direccion) ? null : request.Direccion.Trim();
        await _db.SaveChangesAsync(cancellationToken);

        return await ObtenerDetalleAsync(idPuntoInteres, cancellationToken);
    }

    private static void ValidarCoordenadas(double latitud, double longitud)
    {
        if (latitud < -90 || latitud > 90 || longitud < -180 || longitud > 180 || (latitud == 0 && longitud == 0))
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "Las coordenadas son inválidas.");
        }
    }
}
