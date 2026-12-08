namespace OjoVecino.Application.Common.Interfaces;

public interface IRemocionIncidenciasService
{
    Task<int> EjecutarAsync(CancellationToken cancellationToken = default);
}
