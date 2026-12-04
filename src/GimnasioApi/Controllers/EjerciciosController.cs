using GimnasioApi.Common;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Dtos.Ejercicios;
using GimnasioApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GimnasioApi.Controllers;

/// <summary>
/// Catalogo de ejercicios con el que los entrenadores arman las rutinas.
/// La consulta esta abierta a cualquier usuario autenticado; la
/// administracion del catalogo queda reservada a ADMIN.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class EjerciciosController : ControllerBase
{
    private readonly IEjercicioService _ejercicios;

    public EjerciciosController(IEjercicioService ejercicios) => _ejercicios = ejercicios;

    /// <summary>Catalogo paginado, con filtros por texto y grupo muscular.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<EjercicioDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<EjercicioDto>>> Listar(
        [FromQuery] EjerciciosQuery query,
        CancellationToken cancellationToken)
    {
        var resultado = await _ejercicios.ListarAsync(query, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>Detalle de un ejercicio del catalogo.</summary>
    [HttpGet("{ejercicioId:int}")]
    [ProducesResponseType(typeof(EjercicioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EjercicioDto>> Obtener(
        int ejercicioId,
        CancellationToken cancellationToken)
    {
        var ejercicio = await _ejercicios.ObtenerAsync(ejercicioId, cancellationToken);

        return Ok(ejercicio);
    }

    /// <summary>Agrega un ejercicio al catalogo. Solo ADMIN.</summary>
    [HttpPost]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(typeof(EjercicioDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EjercicioDto>> Crear(
        [FromBody] CrearEjercicioRequest request,
        CancellationToken cancellationToken)
    {
        var ejercicio = await _ejercicios.CrearAsync(request, cancellationToken);

        return CreatedAtAction(nameof(Obtener), new { ejercicioId = ejercicio.EjercicioId }, ejercicio);
    }

    /// <summary>Actualiza un ejercicio del catalogo. Solo ADMIN.</summary>
    [HttpPut("{ejercicioId:int}")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(typeof(EjercicioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EjercicioDto>> Actualizar(
        int ejercicioId,
        [FromBody] ActualizarEjercicioRequest request,
        CancellationToken cancellationToken)
    {
        var ejercicio = await _ejercicios.ActualizarAsync(ejercicioId, request, cancellationToken);

        return Ok(ejercicio);
    }

    /// <summary>
    /// Baja logica del ejercicio. No se borra para no perder el historial de
    /// las rutinas que ya lo incluyen. Solo ADMIN.
    /// </summary>
    [HttpDelete("{ejercicioId:int}")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Desactivar(int ejercicioId, CancellationToken cancellationToken)
    {
        await _ejercicios.DesactivarAsync(ejercicioId, cancellationToken);

        return NoContent();
    }
}
