namespace OjoVecino.Application.Catalogos;

public sealed record CatalogoItemResponse(int Id, string Nombre);
public sealed record CategoriaCatalogoResponse(int IdCategoria, string Nombre);
public sealed record CatalogosResponse(
    IReadOnlyList<CatalogoItemResponse> Estados,
    IReadOnlyList<CatalogoItemResponse> Prioridades,
    IReadOnlyList<CatalogoItemResponse> TiposComentario,
    IReadOnlyList<CategoriaCatalogoResponse> Categorias);
