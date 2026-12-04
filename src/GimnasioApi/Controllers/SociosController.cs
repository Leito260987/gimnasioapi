using GimnasioApi.Common;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Dtos.Socios;
using GimnasioApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GimnasioApi.Controllers;

/// <summary>
/// Administracion de socios.
///
/// Reparto de permisos:
///   ADMIN      -> alta, baja, listado completo y asignacion de entrenadores.
///   ENTRENADOR -> solo los socios que tiene asignados.
///   SOCIO      -> solo su propia ficha.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class SociosController : ControllerBase
{
    private readonly ISocioService _socios;

    public SociosController(ISocioService socios) => _socios = socios;

    /// <summary>Listado paginado de socios con su membresia vigente. Solo ADMIN.</summary>
    [HttpGet]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(typeof(PagedResult<SocioListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<SocioListItemDto>>> Listar(
        [FromQuery] SociosQuery query,
        CancellationToken cancellationToken)
    {
        var resultado = await _socios.ListarAsync(query, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>
    /// Socios con asignacion activa al entrenador autenticado.
    /// Es la vista que usa el ENTRENADOR para su trabajo diario.
    /// </summary>
    [HttpGet("asignados")]
    [Authorize(Roles = RolesApp.Entrenador)]
    [ProducesResponseType(typeof(PagedResult<SocioListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<SocioListItemDto>>> ListarAsignados(
        [FromQuery] SociosQuery query,
        CancellationToken cancellationToken)
    {
        var resultado = await _socios.ListarAsignadosAlEntrenadorAsync(query, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>Ficha del socio autenticado. Solo SOCIO.</summary>
    [HttpGet("mi-perfil")]
    [Authorize(Roles = RolesApp.Socio)]
    [ProducesResponseType(typeof(SocioDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<SocioDetalleDto>> MiPerfil(CancellationToken cancellationToken)
    {
        var socio = await _socios.ObtenerMiPerfilAsync(cancellationToken);

        return Ok(socio);
    }

    /// <summary>
    /// Detalle de un socio. ADMIN puede ver cualquiera; ENTRENADOR solo los
    /// asignados; SOCIO unicamente el suyo (si pide otro recibe 403).
    /// </summary>
    [HttpGet("{socioId:int}")]
    [ProducesResponseType(typeof(SocioDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SocioDetalleDto>> Obtener(
        int socioId,
        CancellationToken cancellationToken)
    {
        var socio = await _socios.ObtenerDetalleAsync(socioId, cancellationToken);

        return Ok(socio);
    }

    /// <summary>
    /// Registra un socio: crea su cuenta, le asigna el rol SOCIO y, de forma
    /// opcional, le contrata una membresia inicial. Solo ADMIN.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(typeof(SocioDetalleDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SocioDetalleDto>> Crear(
        [FromBody] CrearSocioRequest request,
        CancellationToken cancellationToken)
    {
        var socio = await _socios.CrearAsync(request, cancellationToken);

        return CreatedAtAction(nameof(Obtener), new { socioId = socio.SocioId }, socio);
    }

    /// <summary>
    /// Actualiza los datos del socio. ADMIN puede modificar cualquiera;
    /// un SOCIO solo su propia ficha.
    /// </summary>
    [HttpPut("{socioId:int}")]
    [Authorize(Roles = RolesApp.Admin + "," + RolesApp.Socio)]
    [ProducesResponseType(typeof(SocioDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SocioDetalleDto>> Actualizar(
        int socioId,
        [FromBody] ActualizarSocioRequest request,
        CancellationToken cancellationToken)
    {
        var socio = await _socios.ActualizarAsync(socioId, request, cancellationToken);

        return Ok(socio);
    }

    /// <summary>
    /// Baja logica del socio y de su cuenta de acceso. No se borra ninguna
    /// fila: el historial de asistencias y membresias se conserva. Solo ADMIN.
    /// </summary>
    [HttpDelete("{socioId:int}")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Desactivar(int socioId, CancellationToken cancellationToken)
    {
        await _socios.DesactivarAsync(socioId, cancellationToken);

        return NoContent();
    }

    /// <summary>Reactiva un socio dado de baja. Solo ADMIN.</summary>
    [HttpPatch("{socioId:int}/reactivar")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reactivar(int socioId, CancellationToken cancellationToken)
    {
        await _socios.ReactivarAsync(socioId, cancellationToken);

        return NoContent();
    }

    /// <summary>Asigna un entrenador al socio (relacion N:N). Solo ADMIN.</summary>
    [HttpPost("{socioId:int}/entrenadores/{entrenadorId:int}")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AsignarEntrenador(
        int socioId,
        int entrenadorId,
        CancellationToken cancellationToken)
    {
        await _socios.AsignarEntrenadorAsync(socioId, entrenadorId, cancellationToken);

        return NoContent();
    }

    /// <summary>Da de baja la asignacion socio-entrenador. Solo ADMIN.</summary>
    [HttpDelete("{socioId:int}/entrenadores/{entrenadorId:int}")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> QuitarEntrenador(
        int socioId,
        int entrenadorId,
        CancellationToken cancellationToken)
    {
        await _socios.QuitarEntrenadorAsync(socioId, entrenadorId, cancellationToken);

        return NoContent();
    }
}
