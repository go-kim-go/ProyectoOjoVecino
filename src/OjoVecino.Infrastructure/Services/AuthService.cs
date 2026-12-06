using Microsoft.EntityFrameworkCore;
using OjoVecino.Application.Auth;
using OjoVecino.Application.Common;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Domain.Entities;
using OjoVecino.Domain.Enums;
using OjoVecino.Infrastructure.Persistence;

namespace OjoVecino.Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private readonly OjoVecinoDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IRefreshTokenService _refreshTokenService;

    public AuthService(
        OjoVecinoDbContext db,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        IRefreshTokenService refreshTokenService)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _refreshTokenService = refreshTokenService;
    }

    public async Task<RegistroResponse> RegistrarAsync(RegistroRequest request, CancellationToken cancellationToken)
    {
        var email = NormalizarEmail(request.Email);

        var existe = await _db.Usuarios.AnyAsync(x => x.Email == email, cancellationToken);
        if (existe)
        {
            throw ApiException.Conflict("EMAIL_DUPLICADO", "El correo electrónico ya está registrado.");
        }

        var usuario = new Usuario
        {
            IdRol = (byte)Rol.Ciudadano,
            Nombre = request.Nombre.Trim(),
            Apellido = request.Apellido.Trim(),
            Email = email,
            Telefono = string.IsNullOrWhiteSpace(request.Telefono) ? null : request.Telefono.Trim(),
            PasswordHash = _passwordHasher.Hash(request.Password),
            Activo = true
        };

        _db.Usuarios.Add(usuario);
        await _db.SaveChangesAsync(cancellationToken);

        return new RegistroResponse(
            usuario.IdUsuario,
            usuario.Nombre,
            usuario.Apellido,
            usuario.Email,
            usuario.Telefono,
            Rol.Ciudadano.ToString());
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = NormalizarEmail(request.Email);
        var usuario = await _db.Usuarios.SingleOrDefaultAsync(x => x.Email == email, cancellationToken);

        if (usuario is null || !usuario.Activo || !_passwordHasher.Verify(request.Password, usuario.PasswordHash))
        {
            throw ApiException.Unauthorized("CREDENCIALES_INVALIDAS", "Credenciales inválidas.");
        }

        return await EmitirTokensAsync(usuario, cancellationToken);
    }

    public async Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var tokenHash = _refreshTokenService.Hash(request.RefreshToken);
        var ahora = DateTime.UtcNow;

        await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

        var token = await _db.TokensRefresco
            .Include(x => x.Usuario)
            .SingleOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);

        if (token is null)
        {
            throw ApiException.Unauthorized("REFRESH_TOKEN_INVALIDO", "El refresh token no es válido.");
        }

        if (token.FechaRevocacion is not null)
        {
            await RevocarTokensActivosUsuarioAsync(token.IdUsuario, ahora, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            throw ApiException.Unauthorized("REFRESH_TOKEN_REUTILIZADO", "El refresh token no es válido.");
        }

        if (token.FechaExpiracion <= ahora)
        {
            throw ApiException.Unauthorized("REFRESH_TOKEN_EXPIRADO", "El refresh token no es válido.");
        }

        if (token.Usuario is null || !token.Usuario.Activo)
        {
            throw ApiException.Unauthorized("NO_AUTENTICADO", "No se pudo renovar la sesión.");
        }

        token.FechaRevocacion = ahora;

        var nuevo = _refreshTokenService.Crear();
        _db.TokensRefresco.Add(new TokenRefresco
        {
            IdUsuario = token.IdUsuario,
            TokenHash = nuevo.TokenHash,
            FechaExpiracion = nuevo.ExpiraEn
        });

        var access = _jwtTokenService.CrearAccessToken(token.Usuario);
        await _db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return new AuthResponse(access.Token, access.ExpiraEn, nuevo.TokenPlano, nuevo.ExpiraEn);
    }

    public async Task LogoutAsync(LogoutRequest request, int idUsuario, CancellationToken cancellationToken)
    {
        var tokenHash = _refreshTokenService.Hash(request.RefreshToken);
        var ahora = DateTime.UtcNow;

        var token = await _db.TokensRefresco
            .SingleOrDefaultAsync(x => x.TokenHash == tokenHash && x.IdUsuario == idUsuario, cancellationToken);

        if (token is null || token.FechaRevocacion is not null)
        {
            return;
        }

        token.FechaRevocacion = ahora;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<AuthResponse> EmitirTokensAsync(Usuario usuario, CancellationToken cancellationToken)
    {
        var refresh = _refreshTokenService.Crear();
        var access = _jwtTokenService.CrearAccessToken(usuario);

        _db.TokensRefresco.Add(new TokenRefresco
        {
            IdUsuario = usuario.IdUsuario,
            TokenHash = refresh.TokenHash,
            FechaExpiracion = refresh.ExpiraEn
        });

        await _db.SaveChangesAsync(cancellationToken);

        return new AuthResponse(access.Token, access.ExpiraEn, refresh.TokenPlano, refresh.ExpiraEn);
    }

    private async Task RevocarTokensActivosUsuarioAsync(int idUsuario, DateTime ahora, CancellationToken cancellationToken)
    {
        var tokensActivos = await _db.TokensRefresco
            .Where(x => x.IdUsuario == idUsuario && x.FechaRevocacion == null && x.FechaExpiracion > ahora)
            .ToListAsync(cancellationToken);

        foreach (var token in tokensActivos)
        {
            token.FechaRevocacion = ahora;
        }
    }

    private static string NormalizarEmail(string email)
    {
        return email.Trim().ToLowerInvariant();
    }
}
