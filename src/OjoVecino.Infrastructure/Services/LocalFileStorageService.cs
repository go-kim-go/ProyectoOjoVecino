using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using OjoVecino.Application.Common.Interfaces;

namespace OjoVecino.Infrastructure.Services;

public sealed class LocalFileStorageService : IFileStorageService
{
    private readonly string _rootPath;
    private readonly string _publicBaseUrl;

    public LocalFileStorageService(IConfiguration configuration, IHostEnvironment environment)
    {
        var configuredRoot = configuration["Storage:RootPath"];
        _rootPath = string.IsNullOrWhiteSpace(configuredRoot)
            ? Path.Combine(environment.ContentRootPath, "storage")
            : Path.GetFullPath(configuredRoot);

        var configuredBaseUrl = configuration["Storage:PublicBaseUrl"];
        _publicBaseUrl = string.IsNullOrWhiteSpace(configuredBaseUrl) ? "/archivos" : configuredBaseUrl.TrimEnd('/');
    }

    public string RootPath => _rootPath;
    public string PublicBaseUrl => _publicBaseUrl;

    public async Task<ArchivoGuardado> GuardarAsync(Stream contenido, string extension, string contentType, CancellationToken cancellationToken = default)
    {
        var ext = extension.StartsWith('.') ? extension.ToLowerInvariant() : "." + extension.ToLowerInvariant();
        var now = DateTime.UtcNow;
        var clave = $"evidencias/{now:yyyy}/{now:MM}/{Guid.NewGuid():N}{ext}".Replace('\\', '/');
        var rutaFisica = ObtenerRutaFisica(clave);

        var directorio = Path.GetDirectoryName(rutaFisica);
        if (!string.IsNullOrWhiteSpace(directorio))
        {
            Directory.CreateDirectory(directorio);
        }

        await using (var fs = new FileStream(rutaFisica, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await contenido.CopyToAsync(fs, cancellationToken);
        }

        return new ArchivoGuardado(clave, ObtenerUrlPublica(clave));
    }

    public Task EliminarAsync(string clave, CancellationToken cancellationToken = default)
    {
        var ruta = ObtenerRutaFisica(clave);
        if (File.Exists(ruta))
        {
            File.Delete(ruta);
        }

        return Task.CompletedTask;
    }

    public string ObtenerUrlPublica(string clave)
    {
        var limpia = clave.Replace('\\', '/').TrimStart('/');
        return $"{_publicBaseUrl}/{limpia}";
    }

    private string ObtenerRutaFisica(string clave)
    {
        var relativa = clave.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        var full = Path.GetFullPath(Path.Combine(_rootPath, relativa));
        var rootFull = Path.GetFullPath(_rootPath + Path.DirectorySeparatorChar);
        if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Ruta de almacenamiento inválida.");
        }

        return full;
    }
}
