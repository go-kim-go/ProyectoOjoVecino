namespace OjoVecino.Application.Votos;

public interface IVotoService
{
    Task<VotoResponse> VotarAsync(int idIncidencia, int idUsuario, bool esAFavor, CancellationToken cancellationToken = default);
    Task<VotoResponse?> RetirarVotoAsync(int idIncidencia, int idUsuario, CancellationToken cancellationToken = default);
}
