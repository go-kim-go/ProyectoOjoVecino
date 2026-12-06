namespace OjoVecino.Application.Auth;

public sealed record RegistroRequest(
    string Nombre,
    string Apellido,
    string Email,
    string Password,
    string? Telefono);
