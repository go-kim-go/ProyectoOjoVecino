namespace OjoVecino.Domain.Entities;

public class Usuario
{
    public int IdUsuario { get; set; }
    public byte IdRol { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public bool Activo { get; set; }
    public DateTime FechaRegistro { get; set; }

    public RolCatalogo? Rol { get; set; }
}
