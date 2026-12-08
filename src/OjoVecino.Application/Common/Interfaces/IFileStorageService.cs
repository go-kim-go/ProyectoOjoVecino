namespace OjoVecino.Application.Common.Interfaces;

public sealed record ArchivoGuardado(string Clave, string UrlPublica);

public interface IFileStorageService
{
    Task<ArchivoGuardado> GuardarAsync(Stream contenido, string extension, string contentType, CancellationToken cancellationToken = default);
    Task EliminarAsync(string clave, CancellationToken cancellationToken = default);
    string ObtenerUrlPublica(string clave);
}
