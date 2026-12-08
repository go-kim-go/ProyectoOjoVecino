using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OjoVecino.Application.Common;
using OjoVecino.Application.Incidencias;
using OjoVecino.Application.Votos;

namespace OjoVecino.API.Controllers;

[ApiController]
[Route("api/v1/incidencias")]
public sealed class IncidenciasController : ControllerBase
{
    private readonly IIncidenciaService _service;
    private readonly IVotoService _votoService;

    public IncidenciasController(IIncidenciaService service, IVotoService votoService)
    {
        _service = service;
        _votoService = votoService;
    }

    [HttpGet("mias")]
    [Authorize(Roles = "Ciudadano")]
    [ProducesResponseType(typeof(PaginacionResponse<IncidenciaListaItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginacionResponse<IncidenciaListaItemResponse>>> Mias([FromQuery] int pagina = 1, [FromQuery] int tamanoPagina = 20, CancellationToken cancellationToken = default)
    {
        var result = await _service.ListarMiasAsync(ObtenerIdUsuarioActualObligatorio(), pagina, tamanoPagina, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IncidenciaDetalleResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<IncidenciaDetalleResponse>> Obtener([FromRoute] int id, CancellationToken cancellationToken)
    {
        var result = await _service.ObtenerDetalleAsync(id, ObtenerUsuarioActualOpcional(), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:int}/historial")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<IncidenciaHistorialItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<IncidenciaHistorialItemResponse>>> Historial([FromRoute] int id, CancellationToken cancellationToken)
    {
        var result = await _service.ObtenerHistorialAsync(id, ObtenerUsuarioActualOpcional(), cancellationToken);
        return Ok(result);
    }

    [HttpPut("{id:int}")]
    [Authorize]
    [ProducesResponseType(typeof(IncidenciaDetalleResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<IncidenciaDetalleResponse>> Editar([FromRoute] int id, [FromBody] EditarIncidenciaRequest request, CancellationToken cancellationToken)
    {
        var result = await _service.EditarAsync(id, ObtenerIdUsuarioActualObligatorio(), request, cancellationToken);
        return Ok(result);
    }

    [HttpPut("{id:int}/estado")]
    [Authorize]
    [ProducesResponseType(typeof(IncidenciaDetalleResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<IncidenciaDetalleResponse>> CambiarEstado([FromRoute] int id, [FromBody] CambiarEstadoIncidenciaRequest request, CancellationToken cancellationToken)
    {
        var actual = ObtenerUsuarioActualOpcional() ?? throw new InvalidOperationException("Usuario no autenticado.");
        var result = await _service.CambiarEstadoAsync(id, actual, request, cancellationToken);
        return Ok(result);
    }

    [HttpPut("{id:int}/voto")]
    [Authorize(Roles = "Ciudadano")]
    [ProducesResponseType(typeof(VotoResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<VotoResponse>> Votar([FromRoute] int id, [FromBody] VotarRequest request, CancellationToken cancellationToken)
    {
        var result = await _votoService.VotarAsync(id, ObtenerIdUsuarioActualObligatorio(), request.EsAFavor, cancellationToken);
        return Ok(result);
    }

    [HttpDelete("{id:int}/voto")]
    [Authorize(Roles = "Ciudadano")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RetirarVoto([FromRoute] int id, CancellationToken cancellationToken)
    {
        await _votoService.RetirarVotoAsync(id, ObtenerIdUsuarioActualObligatorio(), cancellationToken);
        return NoContent();
    }

    private int ObtenerIdUsuarioActualObligatorio()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return int.Parse(value!, CultureInfo.InvariantCulture);
    }

    private UsuarioActual? ObtenerUsuarioActualOpcional()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return null;
        }
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        var rol = User.FindFirstValue("role") ?? User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        return new UsuarioActual(int.Parse(value, CultureInfo.InvariantCulture), rol);
    }
}
