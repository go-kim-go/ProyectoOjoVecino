using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OjoVecino.Application.Common;
using OjoVecino.Application.Incidencias;

namespace OjoVecino.API.Controllers;

[ApiController]
[Route("api/v1/incidencias")]
public sealed class IncidenciasController : ControllerBase
{
    private readonly IIncidenciaService _service;

    public IncidenciasController(IIncidenciaService service)
    {
        _service = service;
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
