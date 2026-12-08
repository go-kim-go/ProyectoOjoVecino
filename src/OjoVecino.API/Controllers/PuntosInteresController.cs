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
    private readonly OjoVecino.Application.Incidencias.IIncidenciaService _incidenciaService;

    public PuntosInteresController(IPuntoInteresService service, OjoVecino.Application.Incidencias.IIncidenciaService incidenciaService)
    {
        _service = service;
        _incidenciaService = incidenciaService;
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

    [HttpPost("{id:int}/incidencias")]
    [Authorize(Roles = "Ciudadano")]
    [ProducesResponseType(typeof(OjoVecino.Application.Incidencias.IncidenciaDetalleResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<OjoVecino.Application.Incidencias.IncidenciaDetalleResponse>> CrearIncidencia([FromRoute] int id, [FromBody] OjoVecino.Application.Incidencias.CrearIncidenciaRequest request, CancellationToken cancellationToken)
    {
        var result = await _incidenciaService.CrearEnPuntoAsync(id, ObtenerIdUsuarioActual(), request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("{id:int}/incidencias")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PaginacionResponse<OjoVecino.Application.Incidencias.IncidenciaListaItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginacionResponse<OjoVecino.Application.Incidencias.IncidenciaListaItemResponse>>> ListarIncidencias(
        [FromRoute] int id,
        [FromQuery] byte? idEstado,
        [FromQuery] byte? idPrioridad,
        [FromQuery] string? orden,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _incidenciaService.ListarPorPuntoAsync(id, new OjoVecino.Application.Incidencias.IncidenciasPuntoQuery(idEstado, idPrioridad, orden, pagina, tamanoPagina), cancellationToken);
        return Ok(result);
    }

    private int ObtenerIdUsuarioActual()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return int.Parse(value!, CultureInfo.InvariantCulture);
    }
}
