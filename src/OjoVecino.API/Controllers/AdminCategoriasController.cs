using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OjoVecino.Application.Categorias;
using OjoVecino.Application.Common.Interfaces;

namespace OjoVecino.API.Controllers;

[ApiController]
[Route("api/v1/admin/categorias")]
[Authorize(Roles = "Administrador")]
public sealed class AdminCategoriasController : ControllerBase
{
    private readonly ICategoriaService _categoriaService;

    public AdminCategoriasController(ICategoriaService categoriaService)
    {
        _categoriaService = categoriaService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<CategoriaResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoriaResponse>>> Listar(CancellationToken cancellationToken)
    {
        var result = await _categoriaService.ListarAdminAsync(cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [ProducesResponseType(typeof(CategoriaResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<CategoriaResponse>> Crear([FromBody] CrearCategoriaRequest request, CancellationToken cancellationToken)
    {
        var result = await _categoriaService.CrearAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Actualizar([FromRoute] int id, [FromBody] ActualizarCategoriaRequest request, CancellationToken cancellationToken)
    {
        await _categoriaService.ActualizarAsync(id, request, cancellationToken);
        return NoContent();
    }
}
