namespace OjoVecino.Application.Auth;

public interface IAuthService
{
    Task<RegistroResponse> RegistrarAsync(RegistroRequest request, CancellationToken cancellationToken);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken);
    Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken);
    Task LogoutAsync(LogoutRequest request, int idUsuario, CancellationToken cancellationToken);
}
