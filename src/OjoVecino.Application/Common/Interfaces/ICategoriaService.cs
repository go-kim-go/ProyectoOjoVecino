using OjoVecino.Application.Categorias;

namespace OjoVecino.Application.Common.Interfaces;

public interface ICategoriaService
{
    Task<IReadOnlyList<CategoriaResponse>> ListarAdminAsync(CancellationToken cancellationToken = default);
    Task<CategoriaResponse> CrearAsync(CrearCategoriaRequest request, CancellationToken cancellationToken = default);
    Task ActualizarAsync(int idCategoria, ActualizarCategoriaRequest request, CancellationToken cancellationToken = default);
}
