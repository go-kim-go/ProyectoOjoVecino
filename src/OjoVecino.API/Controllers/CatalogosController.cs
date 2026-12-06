using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OjoVecino.Application.Catalogos;
using OjoVecino.Application.Common.Interfaces;

namespace OjoVecino.API.Controllers;

[ApiController]
[Route("api/v1/catalogos")]
public sealed class CatalogosController : ControllerBase
{
    private readonly ICatalogoService _catalogoService;

    public CatalogosController(ICatalogoService catalogoService)
    {
        _catalogoService = catalogoService;
    }

    [HttpGet]
    [AllowAnonymous]
    [ResponseCache(Duration = 86400, Location = ResponseCacheLocation.Any)]
    [ProducesResponseType(typeof(CatalogosResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<CatalogosResponse>> Obtener(CancellationToken cancellationToken)
    {
        var result = await _catalogoService.ObtenerAsync(cancellationToken);
        return Ok(result);
    }
}
