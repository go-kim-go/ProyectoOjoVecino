using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OjoVecino.Application.Catalogos;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Infrastructure.Persistence;

namespace OjoVecino.Infrastructure.Services;

public sealed class CatalogoService : ICatalogoService
{
    private const string CacheKey = "catalogos:v1";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(24);
    private readonly OjoVecinoDbContext _db;
    private readonly IMemoryCache _cache;

    public CatalogoService(OjoVecinoDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<CatalogosResponse> ObtenerAsync(CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue<CatalogosResponse>(CacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        var estados = await _db.EstadosIncidencia.AsNoTracking()
            .OrderBy(x => x.IdEstado)
            .Select(x => new CatalogoItemResponse(x.IdEstado, x.Nombre))
            .ToListAsync(cancellationToken);

        var prioridades = await _db.PrioridadesIncidencia.AsNoTracking()
            .OrderBy(x => x.IdPrioridad)
            .Select(x => new CatalogoItemResponse(x.IdPrioridad, x.Nombre))
            .ToListAsync(cancellationToken);

        var tiposComentario = await _db.TiposComentario.AsNoTracking()
            .OrderBy(x => x.IdTipoComentario)
            .Select(x => new CatalogoItemResponse(x.IdTipoComentario, x.Nombre))
            .ToListAsync(cancellationToken);

        var categorias = await _db.CategoriasIncidencia.AsNoTracking()
            .Where(x => x.Activo)
            .OrderBy(x => x.Nombre)
            .Select(x => new CategoriaCatalogoResponse(x.IdCategoria, x.Nombre))
            .ToListAsync(cancellationToken);

        var response = new CatalogosResponse(estados, prioridades, tiposComentario, categorias);
        _cache.Set(CacheKey, response, CacheTtl);
        return response;
    }
}
