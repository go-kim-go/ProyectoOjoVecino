using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Application.Parametros;

namespace OjoVecino.API.Controllers;

[ApiController]
[Route("api/v1/admin/parametros")]
[Authorize(Roles = "Administrador")]
public sealed class AdminParametrosController : ControllerBase
{
    private readonly IParametroSistemaService _parametroService;

    public AdminParametrosController(IParametroSistemaService parametroService)
    {
        _parametroService = parametroService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ParametroSistemaResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ParametroSistemaResponse>>> Listar(CancellationToken cancellationToken)
    {
        var result = await _parametroService.ListarAsync(cancellationToken);
        return Ok(result);
    }

    [HttpPut("{clave}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Actualizar([FromRoute] string clave, [FromBody] ActualizarParametroRequest request, CancellationToken cancellationToken)
    {
        await _parametroService.ActualizarAsync(clave, request, cancellationToken);
        return NoContent();
    }
}
