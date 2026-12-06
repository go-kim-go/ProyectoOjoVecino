namespace OjoVecino.Application.Auth;

public sealed record RegistroResponse(
    int IdUsuario,
    string Nombre,
    string Apellido,
    string Email,
    string? Telefono,
    string Rol);
