namespace OjoVecino.Application.Common;

public sealed record PaginacionResponse<T>(
    IReadOnlyList<T> Items,
    int Pagina,
    int TamanoPagina,
    int TotalItems,
    int TotalPaginas);
