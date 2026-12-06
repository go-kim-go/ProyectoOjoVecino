using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OjoVecino.Application.Categorias;
using OjoVecino.Application.Common;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Domain.Entities;
using OjoVecino.Infrastructure.Persistence;

namespace OjoVecino.Infrastructure.Services;

public sealed class CategoriaService : ICategoriaService
{
    private const string CatalogosCacheKey = "catalogos:v1";
    private readonly OjoVecinoDbContext _db;
    private readonly IMemoryCache _cache;

    public CategoriaService(OjoVecinoDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<IReadOnlyList<CategoriaResponse>> ListarAdminAsync(CancellationToken cancellationToken = default)
    {
        return await _db.CategoriasIncidencia
            .AsNoTracking()
            .OrderBy(x => x.Nombre)
            .Select(x => new CategoriaResponse(x.IdCategoria, x.Nombre, x.Activo))
            .ToListAsync(cancellationToken);
    }

    public async Task<CategoriaResponse> CrearAsync(CrearCategoriaRequest request, CancellationToken cancellationToken = default)
    {
        var nombre = NormalizarNombre(request.Nombre);
        await AsegurarNombreUnicoAsync(nombre, null, cancellationToken);

        var categoria = new CategoriaIncidencia
        {
            Nombre = nombre,
            Activo = true
        };

        _db.CategoriasIncidencia.Add(categoria);
        await GuardarAsync(cancellationToken);
        _cache.Remove(CatalogosCacheKey);

        return new CategoriaResponse(categoria.IdCategoria, categoria.Nombre, categoria.Activo);
    }

    public async Task ActualizarAsync(int idCategoria, ActualizarCategoriaRequest request, CancellationToken cancellationToken = default)
    {
        var categoria = await _db.CategoriasIncidencia.SingleOrDefaultAsync(x => x.IdCategoria == idCategoria, cancellationToken);
        if (categoria is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "La categoría no existe.");
        }

        var nombre = NormalizarNombre(request.Nombre);
        await AsegurarNombreUnicoAsync(nombre, idCategoria, cancellationToken);

        categoria.Nombre = nombre;
        categoria.Activo = request.Activo;

        await GuardarAsync(cancellationToken);
        _cache.Remove(CatalogosCacheKey);
    }

    private async Task AsegurarNombreUnicoAsync(string nombre, int? idCategoriaExcluir, CancellationToken cancellationToken)
    {
        var query = _db.CategoriasIncidencia.AsQueryable().Where(x => x.Nombre == nombre);
        if (idCategoriaExcluir.HasValue)
        {
            query = query.Where(x => x.IdCategoria != idCategoriaExcluir.Value);
        }

        var existe = await query.AnyAsync(cancellationToken);
        if (existe)
        {
            throw ApiException.Conflict("CATEGORIA_DUPLICADA", "Ya existe una categoría con ese nombre.");
        }
    }

    private async Task GuardarAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (EsConflictoUnicidad(ex))
        {
            throw ApiException.Conflict("CATEGORIA_DUPLICADA", "Ya existe una categoría con ese nombre.");
        }
    }

    private static bool EsConflictoUnicidad(DbUpdateException ex)
    {
        return ex.InnerException?.Message.Contains("2601", StringComparison.Ordinal) == true
            || ex.InnerException?.Message.Contains("2627", StringComparison.Ordinal) == true
            || ex.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static string NormalizarNombre(string nombre)
    {
        var normalizado = nombre?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizado))
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "El nombre de la categoría es obligatorio.");
        }

        if (normalizado.Length > 120)
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "El nombre de la categoría no debe exceder 120 caracteres.");
        }

        return normalizado;
    }
}
