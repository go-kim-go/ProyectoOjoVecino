using Microsoft.EntityFrameworkCore;
using OjoVecino.Application.Common;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Application.Parametros;
using OjoVecino.Infrastructure.Persistence;

namespace OjoVecino.Infrastructure.Services;

public sealed class ParametroSistemaService : IParametroSistemaService
{
    private readonly OjoVecinoDbContext _db;
    private readonly IParametroSistemaProvider _provider;

    public ParametroSistemaService(OjoVecinoDbContext db, IParametroSistemaProvider provider)
    {
        _db = db;
        _provider = provider;
    }

    public async Task<IReadOnlyList<ParametroSistemaResponse>> ListarAsync(CancellationToken cancellationToken = default)
    {
        return await _db.ParametrosSistema
            .AsNoTracking()
            .OrderBy(x => x.Clave)
            .Select(x => new ParametroSistemaResponse(x.Clave, x.Valor, x.Descripcion))
            .ToListAsync(cancellationToken);
    }

    public async Task ActualizarAsync(string clave, ActualizarParametroRequest request, CancellationToken cancellationToken = default)
    {
        var parametro = await _db.ParametrosSistema.SingleOrDefaultAsync(x => x.Clave == clave, cancellationToken);
        if (parametro is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "El parámetro no existe.");
        }

        var valor = (request.Valor ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(valor))
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "El valor del parámetro es obligatorio.");
        }

        var valoresActuales = await _db.ParametrosSistema
            .AsNoTracking()
            .ToDictionaryAsync(x => x.Clave, x => x.Valor, StringComparer.OrdinalIgnoreCase, cancellationToken);
        valoresActuales[parametro.Clave] = valor;

        try
        {
            ParametroSistemaProvider.ValidarValor(parametro.Clave, valor, valoresActuales);
        }
        catch (InvalidOperationException ex)
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, ex.Message);
        }

        parametro.Valor = valor;
        await _db.SaveChangesAsync(cancellationToken);
        _provider.Invalidar(parametro.Clave);
    }
}
