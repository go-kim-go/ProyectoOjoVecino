using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OjoVecino.Application.Common;
using OjoVecino.Application.PuntosInteres;

namespace OjoVecino.API.Controllers;

[ApiController]
[Route("api/v1/puntos-interes")]
public sealed class PuntosInteresController : ControllerBase
{
    private readonly IPuntoInteresService _service;

    public PuntosInteresController(IPuntoInteresService service)
    {
        _service = service;
    }

    [HttpPost("buscar")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PaginacionResponse<PuntoInteresBusquedaItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginacionResponse<PuntoInteresBusquedaItemResponse>>> Buscar([FromBody] BuscarPuntosRequest request, CancellationToken cancellationToken)
    {
        var result = await _service.BuscarAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("duplicados")]
    [Authorize(Roles = "Ciudadano")]
    [ProducesResponseType(typeof(IReadOnlyList<PuntoInteresDuplicadoResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PuntoInteresDuplicadoResponse>>> Duplicados([FromBody] DuplicadosPuntoRequest request, CancellationToken cancellationToken)
    {
        var result = await _service.BuscarDuplicadosAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = "Ciudadano")]
    [ProducesResponseType(typeof(PuntoInteresDetalleResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<PuntoInteresDetalleResponse>> Crear([FromBody] CrearPuntoInteresRequest request, CancellationToken cancellationToken)
    {
        var result = await _service.CrearAsync(ObtenerIdUsuarioActual(), request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PuntoInteresDetalleResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<PuntoInteresDetalleResponse>> Obtener([FromRoute] int id, CancellationToken cancellationToken)
    {
        var result = await _service.ObtenerDetalleAsync(id, cancellationToken);
        return Ok(result);
    }

    [HttpPut("{id:int}")]
    [Authorize]
    [ProducesResponseType(typeof(PuntoInteresDetalleResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<PuntoInteresDetalleResponse>> Actualizar([FromRoute] int id, [FromBody] ActualizarPuntoInteresRequest request, CancellationToken cancellationToken)
    {
        var result = await _service.ActualizarAsync(id, ObtenerIdUsuarioActual(), request, cancellationToken);
        return Ok(result);
    }

    private int ObtenerIdUsuarioActual()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return int.Parse(value!, CultureInfo.InvariantCulture);
    }
}
