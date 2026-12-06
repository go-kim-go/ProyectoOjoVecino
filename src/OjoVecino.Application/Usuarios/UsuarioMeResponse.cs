namespace OjoVecino.Application.Usuarios;

public sealed record UsuarioMeResponse(
    int IdUsuario,
    string Nombre,
    string Apellido,
    string Email,
    string? Telefono,
    byte IdRol,
    string Rol,
    DateTime FechaRegistro);
