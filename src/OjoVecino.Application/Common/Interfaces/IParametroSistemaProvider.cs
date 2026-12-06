namespace OjoVecino.Application.Common.Interfaces;

public interface IParametroSistemaProvider
{
    Task<int> ObtenerEnteroAsync(string clave, CancellationToken cancellationToken = default);
    Task<string> ObtenerStringAsync(string clave, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> ObtenerListaStringAsync(string clave, CancellationToken cancellationToken = default);
    Task ValidarAlArrancarAsync(CancellationToken cancellationToken = default);
    void Invalidar(string clave);
    void InvalidarTodo();
}
