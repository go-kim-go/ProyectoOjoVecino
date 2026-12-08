namespace OjoVecino.Application.Categorias;

public sealed record CategoriaResponse(int IdCategoria, string Nombre, bool Activo);
public sealed record CrearCategoriaRequest(string Nombre);
public sealed record ActualizarCategoriaRequest(string Nombre, bool Activo);
