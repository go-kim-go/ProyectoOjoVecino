using Microsoft.EntityFrameworkCore;
using OjoVecino.Application.Common;
using OjoVecino.Application.Usuarios;
using OjoVecino.Domain.Enums;
using OjoVecino.Infrastructure.Persistence;

namespace OjoVecino.Infrastructure.Services;

public sealed class UsuarioService : IUsuarioService
{
    private readonly OjoVecinoDbContext _db;

    public UsuarioService(OjoVecinoDbContext db)
    {
        _db = db;
    }

    public async Task<UsuarioMeResponse> ObtenerMeAsync(int idUsuario, CancellationToken cancellationToken)
    {
        var usuario = await _db.Usuarios
            .AsNoTracking()
            .Where(x => x.IdUsuario == idUsuario)
            .Select(x => new UsuarioMeResponse(
                x.IdUsuario,
                x.Nombre,
                x.Apellido,
                x.Email,
                x.Telefono,
                x.IdRol,
                ((Rol)x.IdRol).ToString(),
                x.FechaRegistro))
            .SingleOrDefaultAsync(cancellationToken);

        if (usuario is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "El usuario no existe.");
        }

        return usuario;
    }

    public async Task<PaginacionResponse<UsuarioAdminResponse>> ListarAsync(
        string? email,
        int pagina,
        int tamanoPagina,
        CancellationToken cancellationToken)
    {
        var paginacion = new PaginacionRequest(pagina, tamanoPagina);

        var query = _db.Usuarios.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(email))
        {
            var emailNormalizado = email.Trim().ToLowerInvariant();
            query = query.Where(x => x.Email.Contains(emailNormalizado));
        }

        var totalItems = await query.CountAsync(cancellationToken);
        var totalPaginas = (int)Math.Ceiling(totalItems / (double)paginacion.TamanoPaginaNormalizado);

        var items = await query
            .OrderByDescending(x => x.FechaRegistro)
            .Skip((paginacion.PaginaNormalizada - 1) * paginacion.TamanoPaginaNormalizado)
            .Take(paginacion.TamanoPaginaNormalizado)
            .Select(x => new UsuarioAdminResponse(
                x.IdUsuario,
                x.Nombre,
                x.Apellido,
                x.Email,
                x.Telefono,
                x.IdRol,
                ((Rol)x.IdRol).ToString(),
                x.Activo,
                x.FechaRegistro))
            .ToListAsync(cancellationToken);

        return new PaginacionResponse<UsuarioAdminResponse>(
            items,
            paginacion.PaginaNormalizada,
            paginacion.TamanoPaginaNormalizado,
            totalItems,
            totalPaginas);
    }

    public async Task CambiarRolAsync(int idUsuarioActual, int idUsuarioObjetivo, byte idRol, CancellationToken cancellationToken)
    {
        if (idUsuarioActual == idUsuarioObjetivo)
        {
            throw ApiException.Forbidden("ACCION_NO_PERMITIDA", "No puede cambiar su propio rol.");
        }

        var usuario = await _db.Usuarios.SingleOrDefaultAsync(x => x.IdUsuario == idUsuarioObjetivo, cancellationToken);
        if (usuario is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "El usuario no existe.");
        }

        if (!Enum.IsDefined(typeof(Rol), idRol))
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "El rol indicado no es válido.");
        }

        usuario.IdRol = idRol;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task CambiarActivoAsync(int idUsuarioActual, int idUsuarioObjetivo, bool activo, CancellationToken cancellationToken)
    {
        if (idUsuarioActual == idUsuarioObjetivo)
        {
            throw ApiException.Forbidden("ACCION_NO_PERMITIDA", "No puede cambiar su propio estado.");
        }

        var usuario = await _db.Usuarios.SingleOrDefaultAsync(x => x.IdUsuario == idUsuarioObjetivo, cancellationToken);
        if (usuario is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "El usuario no existe.");
        }

        if (usuario.Activo == activo)
        {
            return;
        }

        usuario.Activo = activo;

        if (!activo)
        {
            var ahora = DateTime.UtcNow;
            var tokensActivos = await _db.TokensRefresco
                .Where(x => x.IdUsuario == idUsuarioObjetivo && x.FechaRevocacion == null && x.FechaExpiracion > ahora)
                .ToListAsync(cancellationToken);

            foreach (var token in tokensActivos)
            {
                token.FechaRevocacion = ahora;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}
