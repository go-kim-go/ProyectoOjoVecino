namespace OjoVecino.Domain.Entities;

public class TokenRefresco
{
    public long IdTokenRefresco { get; set; }
    public int IdUsuario { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime FechaExpiracion { get; set; }
    public DateTime? FechaRevocacion { get; set; }

    public Usuario? Usuario { get; set; }
}
