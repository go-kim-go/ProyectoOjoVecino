using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OjoVecino.Application.Common;
using OjoVecino.Application.Usuarios;

namespace OjoVecino.API.Controllers;

[ApiController]
[Route("api/v1/admin/usuarios")]
[Authorize(Roles = "Administrador")]
public sealed class AdminUsuariosController : ControllerBase
{
    private readonly IUsuarioService _usuarioService;

    public AdminUsuariosController(IUsuarioService usuarioService)
    {
        _usuarioService = usuarioService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PaginacionResponse<UsuarioAdminResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginacionResponse<UsuarioAdminResponse>>> Listar(
        [FromQuery] string? email,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanoPagina = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _usuarioService.ListarAsync(email, pagina, tamanoPagina, cancellationToken);
        return Ok(result);
    }

    [HttpPatch("{id:int}/rol")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CambiarRol([FromRoute] int id, [FromBody] CambiarRolRequest request, CancellationToken cancellationToken)
    {
        await _usuarioService.CambiarRolAsync(ObtenerIdUsuarioActual(), id, request.IdRol, cancellationToken);
        return NoContent();
    }

    [HttpPatch("{id:int}/activo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CambiarActivo([FromRoute] int id, [FromBody] CambiarActivoRequest request, CancellationToken cancellationToken)
    {
        await _usuarioService.CambiarActivoAsync(ObtenerIdUsuarioActual(), id, request.Activo, cancellationToken);
        return NoContent();
    }

    private int ObtenerIdUsuarioActual()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return int.Parse(value!, CultureInfo.InvariantCulture);
    }
}
