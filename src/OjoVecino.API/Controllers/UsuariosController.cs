using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OjoVecino.Application.Usuarios;

namespace OjoVecino.API.Controllers;

[ApiController]
[Route("api/v1/usuarios")]
public sealed class UsuariosController : ControllerBase
{
    private readonly IUsuarioService _usuarioService;

    public UsuariosController(IUsuarioService usuarioService)
    {
        _usuarioService = usuarioService;
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UsuarioMeResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<UsuarioMeResponse>> Me(CancellationToken cancellationToken)
    {
        var result = await _usuarioService.ObtenerMeAsync(ObtenerIdUsuarioActual(), cancellationToken);
        return Ok(result);
    }

    private int ObtenerIdUsuarioActual()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return int.Parse(value!, CultureInfo.InvariantCulture);
    }
}
