namespace OjoVecino.Application.Auth;

public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiraEn,
    string RefreshToken,
    DateTime RefreshTokenExpiraEn,
    string TipoToken = "Bearer");
