using OjoVecino.Application.Parametros;

namespace OjoVecino.Application.Common.Interfaces;

public interface IParametroSistemaService
{
    Task<IReadOnlyList<ParametroSistemaResponse>> ListarAsync(CancellationToken cancellationToken = default);
    Task ActualizarAsync(string clave, ActualizarParametroRequest request, CancellationToken cancellationToken = default);
}
