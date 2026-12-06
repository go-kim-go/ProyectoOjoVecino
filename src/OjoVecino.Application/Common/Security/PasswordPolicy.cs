using System.Text;

namespace OjoVecino.Application.Common.Security;

public static class PasswordPolicy
{
    public const int MinLengthBytes = 8;
    public const int MaxLengthBytes = 72;

    private static readonly HashSet<string> CommonPasswords = new(StringComparer.OrdinalIgnoreCase)
    {
        "12345678", "123456789", "1234567890", "password", "password1", "password123",
        "qwerty123", "qwertyui", "iloveyou", "11111111", "00000000", "abc12345",
        "administrador", "admin123", "admin1234", "clave123", "contrasena", "contraseña",
        "ojo vecino", "ojovecino", "bienvenido", "welcome1", "letmein1", "passw0rd"
    };

    public static bool TieneLongitudValida(string password)
    {
        var bytes = Encoding.UTF8.GetByteCount(password);
        return bytes >= MinLengthBytes && bytes <= MaxLengthBytes;
    }

    public static bool EsComun(string password)
    {
        var normalized = password.Trim();
        return CommonPasswords.Contains(normalized);
    }
}
