using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Infrastructure.Persistence;

namespace OjoVecino.Infrastructure.Services;

public sealed class ParametroSistemaProvider : IParametroSistemaProvider
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);
    private static readonly string[] ClavesRequeridas =
    [
        "UmbralVotosUrgente",
        "DiasSinVotosRemocion",
        "RadioDuplicadosMetros",
        "TamanoMaximoEvidenciaMB",
        "TiposMimePermitidos",
        "MaxEvidenciasPorComentario",
        "RadioBusquedaPorDefectoMetros",
        "RadioBusquedaMaximoMetros",
        "MaxResultadosBusqueda"
    ];

    private static readonly HashSet<string> MimesPermitidosConocidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp"
    };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMemoryCache _cache;

    public ParametroSistemaProvider(IServiceScopeFactory scopeFactory, IMemoryCache cache)
    {
        _scopeFactory = scopeFactory;
        _cache = cache;
    }

    public async Task<int> ObtenerEnteroAsync(string clave, CancellationToken cancellationToken = default)
    {
        var valor = await ObtenerStringAsync(clave, cancellationToken);
        if (!int.TryParse(valor, out var entero))
        {
            throw new InvalidOperationException($"El parámetro '{clave}' no tiene un valor entero válido.");
        }

        return entero;
    }

    public async Task<string> ObtenerStringAsync(string clave, CancellationToken cancellationToken = default)
    {
        var cacheKey = CacheKey(clave);
        if (_cache.TryGetValue<string>(cacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
        var parametro = await db.ParametrosSistema
            .AsNoTracking()
            .Where(x => x.Clave == clave)
            .Select(x => new { x.Clave, x.Valor })
            .SingleOrDefaultAsync(cancellationToken);

        if (parametro is null)
        {
            throw new InvalidOperationException($"Falta el parámetro de sistema '{clave}'.");
        }

        _cache.Set(cacheKey, parametro.Valor, CacheTtl);
        return parametro.Valor;
    }

    public async Task<IReadOnlyList<string>> ObtenerListaStringAsync(string clave, CancellationToken cancellationToken = default)
    {
        var valor = await ObtenerStringAsync(clave, cancellationToken);
        return valor
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
    }

    public async Task ValidarAlArrancarAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
        var parametros = await db.ParametrosSistema
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var porClave = parametros.ToDictionary(x => x.Clave, StringComparer.OrdinalIgnoreCase);
        foreach (var clave in ClavesRequeridas)
        {
            if (!porClave.TryGetValue(clave, out var parametro))
            {
                throw new InvalidOperationException($"Falta el parámetro de sistema '{clave}'.");
            }

            ValidarValor(clave, parametro.Valor, porClave.ToDictionary(k => k.Key, v => v.Value.Valor, StringComparer.OrdinalIgnoreCase));
        }

        // cross validations needing parsed values
        var valores = porClave.ToDictionary(k => k.Key, v => v.Value.Valor, StringComparer.OrdinalIgnoreCase);
        var defecto = ParseEntero("RadioBusquedaPorDefectoMetros", valores["RadioBusquedaPorDefectoMetros"]);
        var maximo = ParseEntero("RadioBusquedaMaximoMetros", valores["RadioBusquedaMaximoMetros"]);
        if (defecto > maximo)
        {
            throw new InvalidOperationException("El parámetro 'RadioBusquedaPorDefectoMetros' no puede ser mayor que 'RadioBusquedaMaximoMetros'.");
        }
    }

    public void Invalidar(string clave)
    {
        _cache.Remove(CacheKey(clave));
    }

    public void InvalidarTodo()
    {
        foreach (var clave in ClavesRequeridas)
        {
            Invalidar(clave);
        }
    }

    public static void ValidarValor(string clave, string valor, IReadOnlyDictionary<string, string>? valoresActuales = null)
    {
        switch (clave)
        {
            case "UmbralVotosUrgente":
            case "DiasSinVotosRemocion":
            case "RadioDuplicadosMetros":
            case "TamanoMaximoEvidenciaMB":
            case "MaxEvidenciasPorComentario":
            case "MaxResultadosBusqueda":
                RequerirEnteroMinimo(clave, valor, 1);
                break;
            case "RadioBusquedaPorDefectoMetros":
            {
                var defecto = RequerirEnteroMinimo(clave, valor, 1);
                if (valoresActuales is not null && valoresActuales.TryGetValue("RadioBusquedaMaximoMetros", out var maxRaw)
                    && int.TryParse(maxRaw, out var maximo) && defecto > maximo)
                {
                    throw new InvalidOperationException("El parámetro 'RadioBusquedaPorDefectoMetros' no puede ser mayor que 'RadioBusquedaMaximoMetros'.");
                }
                break;
            }
            case "RadioBusquedaMaximoMetros":
            {
                var maximo = RequerirEnteroMinimo(clave, valor, 1);
                if (valoresActuales is not null && valoresActuales.TryGetValue("RadioBusquedaPorDefectoMetros", out var defRaw)
                    && int.TryParse(defRaw, out var defecto) && maximo < defecto)
                {
                    throw new InvalidOperationException("El parámetro 'RadioBusquedaMaximoMetros' no puede ser menor que 'RadioBusquedaPorDefectoMetros'.");
                }
                break;
            }
            case "TiposMimePermitidos":
                ValidarTiposMime(valor);
                break;
            default:
                break;
        }
    }

    private static int RequerirEnteroMinimo(string clave, string valor, int minimo)
    {
        if (!int.TryParse(valor, out var entero) || entero < minimo)
        {
            throw new InvalidOperationException($"El parámetro '{clave}' debe ser un entero >= {minimo}.");
        }

        return entero;
    }

    private static int ParseEntero(string clave, string valor)
    {
        if (!int.TryParse(valor, out var entero))
        {
            throw new InvalidOperationException($"El parámetro '{clave}' no tiene un valor entero válido.");
        }

        return entero;
    }

    private static void ValidarTiposMime(string valor)
    {
        var items = valor
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();

        if (items.Count == 0)
        {
            throw new InvalidOperationException("El parámetro 'TiposMimePermitidos' debe contener al menos un MIME permitido.");
        }

        foreach (var item in items)
        {
            if (!MimesPermitidosConocidos.Contains(item))
            {
                throw new InvalidOperationException($"El tipo MIME '{item}' no está permitido por el sistema.");
            }
        }
    }

    private static string CacheKey(string clave) => $"parametros:{clave}:valor";
}

public sealed class ParametroSistemaStartupValidator : IHostedService
{
    private readonly IParametroSistemaProvider _provider;

    public ParametroSistemaStartupValidator(IParametroSistemaProvider provider)
    {
        _provider = provider;
    }

    public Task StartAsync(CancellationToken cancellationToken) => _provider.ValidarAlArrancarAsync(cancellationToken);
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
