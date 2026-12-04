using GimnasioApi.Common;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Dtos.Rutinas;
using GimnasioApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GimnasioApi.Controllers;

/// <summary>
/// Planes de entrenamiento (rutinas) y su detalle de ejercicios.
///
/// Reparto de permisos:
///   ADMIN      -> administra cualquier rutina.
///   ENTRENADOR -> crea y modifica las rutinas de sus socios asignados.
///   SOCIO      -> consulta unicamente su propio plan.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class RutinasController : ControllerBase
{
    private readonly IRutinaService _rutinas;

    public RutinasController(IRutinaService rutinas) => _rutinas = rutinas;

    /// <summary>
    /// Plan de entrenamiento vigente del socio autenticado, con sus ejercicios
    /// ordenados. Solo SOCIO.
    /// </summary>
    [HttpGet("mi-plan")]
    [Authorize(Roles = RolesApp.Socio)]
    [ProducesResponseType(typeof(RutinaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RutinaDto>> MiPlan(CancellationToken cancellationToken)
    {
        var rutina = await _rutinas.ObtenerMiPlanAsync(cancellationToken);

        return Ok(rutina);
    }

    /// <summary>Rutinas creadas por el entrenador autenticado. Solo ENTRENADOR.</summary>
    [HttpGet("mis-rutinas")]
    [Authorize(Roles = RolesApp.Entrenador)]
    [ProducesResponseType(typeof(PagedResult<RutinaListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<RutinaListItemDto>>> MisRutinas(
        [FromQuery] RutinasQuery query,
        CancellationToken cancellationToken)
    {
        var resultado = await _rutinas.ListarMisRutinasComoEntrenadorAsync(query, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>
    /// Rutinas de un socio. ADMIN cualquiera, ENTRENADOR solo sus asignados,
    /// SOCIO solo las propias.
    /// </summary>
    [HttpGet("socio/{socioId:int}")]
    [ProducesResponseType(typeof(PagedResult<RutinaListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<RutinaListItemDto>>> PorSocio(
        int socioId,
        [FromQuery] RutinasQuery query,
        CancellationToken cancellationToken)
    {
        var resultado = await _rutinas.ListarDeSocioAsync(socioId, query, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>Detalle completo de una rutina, con sus ejercicios ordenados.</summary>
    [HttpGet("{rutinaId:int}")]
    [ProducesResponseType(typeof(RutinaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RutinaDto>> Obtener(
        int rutinaId,
        CancellationToken cancellationToken)
    {
        var rutina = await _rutinas.ObtenerAsync(rutinaId, cancellationToken);

        return Ok(rutina);
    }

    /// <summary>
    /// Crea un plan de entrenamiento con su detalle de ejercicios. Al crearse,
    /// los planes activos anteriores del socio se cierran.
    /// ADMIN y ENTRENADOR (este ultimo solo para sus socios asignados).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = RolesApp.AdminOEntrenador)]
    [ProducesResponseType(typeof(RutinaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<RutinaDto>> Crear(
        [FromBody] CrearRutinaRequest request,
        CancellationToken cancellationToken)
    {
        var rutina = await _rutinas.CrearAsync(request, cancellationToken);

        return CreatedAtAction(nameof(Obtener), new { rutinaId = rutina.RutinaId }, rutina);
    }

    /// <summary>Actualiza la cabecera de una rutina. ADMIN y ENTRENADOR.</summary>
    [HttpPut("{rutinaId:int}")]
    [Authorize(Roles = RolesApp.AdminOEntrenador)]
    [ProducesResponseType(typeof(RutinaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<RutinaDto>> Actualizar(
        int rutinaId,
        [FromBody] ActualizarRutinaRequest request,
        CancellationToken cancellationToken)
    {
        var rutina = await _rutinas.ActualizarAsync(rutinaId, request, cancellationToken);

        return Ok(rutina);
    }

    /// <summary>Agrega un ejercicio al detalle de la rutina. ADMIN y ENTRENADOR.</summary>
    [HttpPost("{rutinaId:int}/ejercicios")]
    [Authorize(Roles = RolesApp.AdminOEntrenador)]
    [ProducesResponseType(typeof(RutinaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<RutinaDto>> AgregarEjercicio(
        int rutinaId,
        [FromBody] RutinaEjercicioRequest request,
        CancellationToken cancellationToken)
    {
        var rutina = await _rutinas.AgregarEjercicioAsync(rutinaId, request, cancellationToken);

        return Ok(rutina);
    }

    /// <summary>Quita un ejercicio del detalle de la rutina. ADMIN y ENTRENADOR.</summary>
    [HttpDelete("{rutinaId:int}/ejercicios/{ejercicioId:int}")]
    [Authorize(Roles = RolesApp.AdminOEntrenador)]
    [ProducesResponseType(typeof(RutinaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RutinaDto>> QuitarEjercicio(
        int rutinaId,
        int ejercicioId,
        CancellationToken cancellationToken)
    {
        var rutina = await _rutinas.QuitarEjercicioAsync(rutinaId, ejercicioId, cancellationToken);

        return Ok(rutina);
    }

    /// <summary>Cierra la rutina (baja logica). ADMIN y ENTRENADOR.</summary>
    [HttpDelete("{rutinaId:int}")]
    [Authorize(Roles = RolesApp.AdminOEntrenador)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Desactivar(int rutinaId, CancellationToken cancellationToken)
    {
        await _rutinas.DesactivarAsync(rutinaId, cancellationToken);

        return NoContent();
    }
}
