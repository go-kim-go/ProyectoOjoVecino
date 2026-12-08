using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OjoVecino.Application.Comentarios;
using OjoVecino.Application.Common;

namespace OjoVecino.API.Controllers;

[ApiController]
[Route("api/v1/incidencias/{idIncidencia:int}/comentarios")]
public sealed class ComentariosController : ControllerBase
{
    private readonly IComentarioService _service;

    public ComentariosController(IComentarioService service)
    {
        _service = service;
    }

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PaginacionResponse<ComentarioResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginacionResponse<ComentarioResponse>>> Listar(
        [FromRoute] int idIncidencia,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.ListarPorIncidenciaAsync(idIncidencia, pagina, tamanoPagina, ObtenerUsuarioActualOpcional(), cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = "Ciudadano,Autoridad")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(52_428_800)] // tope de solicitud; tamaño real por archivo se valida en servicio
    [ProducesResponseType(typeof(ComentarioResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<ComentarioResponse>> Crear(
        [FromRoute] int idIncidencia,
        [FromForm] CrearComentarioRequest request,
        CancellationToken cancellationToken)
    {
        var actual = ObtenerUsuarioActualOpcional() ?? throw new InvalidOperationException("Usuario no autenticado.");

        var archivos = Request.Form.Files?.ToList() ?? new List<IFormFile>();
        var archivosSubidos = archivos
            .Select(a => new ArchivoSubido(a.FileName, a.ContentType, a.Length, a.OpenReadStream))
            .ToList();

        var result = await _service.CrearAsync(
            idIncidencia,
            new UsuarioActualComentario(actual.IdUsuario, actual.Rol),
            request.IdTipoComentario,
            request.Contenido ?? string.Empty,
            archivosSubidos,
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, result);
    }

    private UsuarioActualComentario? ObtenerUsuarioActualOpcional()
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
        return new UsuarioActualComentario(int.Parse(value, CultureInfo.InvariantCulture), rol);
    }
}
