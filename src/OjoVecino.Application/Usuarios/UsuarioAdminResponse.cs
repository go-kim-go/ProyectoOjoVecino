namespace OjoVecino.Application.Usuarios;

public sealed record UsuarioAdminResponse(
    int IdUsuario,
    string Nombre,
    string Apellido,
    string Email,
    string? Telefono,
    byte IdRol,
    string Rol,
    bool Activo,
    DateTime FechaRegistro);
