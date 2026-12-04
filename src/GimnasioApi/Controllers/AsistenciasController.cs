using GimnasioApi.Common;
using GimnasioApi.Dtos.Asistencias;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GimnasioApi.Controllers;

/// <summary>
/// Control de asistencias al gimnasio.
///
/// Reparto de permisos:
///   ADMIN      -> registra y consulta la asistencia de cualquier socio.
///   ENTRENADOR -> registra y consulta solo la de sus socios asignados.
///   SOCIO      -> consulta unicamente su propio historial; no registra.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class AsistenciasController : ControllerBase
{
    private readonly IAsistenciaService _asistencias;

    public AsistenciasController(IAsistenciaService asistencias) => _asistencias = asistencias;

    /// <summary>
    /// Registra la entrada de un socio. Valida que tenga membresia vigente, que
    /// no tenga otra visita abierta y que no haya asistido ya ese dia.
    /// ADMIN y ENTRENADOR.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = RolesApp.AdminOEntrenador)]
    [ProducesResponseType(typeof(AsistenciaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AsistenciaDto>> RegistrarEntrada(
        [FromBody] RegistrarEntradaRequest request,
        CancellationToken cancellationToken)
    {
        var asistencia = await _asistencias.RegistrarEntradaAsync(request, cancellationToken);

        return CreatedAtAction(
            nameof(PorSocio),
            new { socioId = asistencia.SocioId },
            asistencia);
    }

    /// <summary>Cierra una visita registrando la hora de salida. ADMIN y ENTRENADOR.</summary>
    [HttpPut("{asistenciaId:int}/salida")]
    [Authorize(Roles = RolesApp.AdminOEntrenador)]
    [ProducesResponseType(typeof(AsistenciaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AsistenciaDto>> RegistrarSalida(
        int asistenciaId,
        [FromBody] RegistrarSalidaRequest request,
        CancellationToken cancellationToken)
    {
        var asistencia = await _asistencias.RegistrarSalidaAsync(asistenciaId, request, cancellationToken);

        return Ok(asistencia);
    }

    /// <summary>
    /// Historial general de asistencias con filtros por socio y por fechas.
    /// Solo ADMIN, porque permite ver a todos los socios a la vez.
    /// </summary>
    [HttpGet]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(typeof(PagedResult<AsistenciaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<AsistenciaDto>>> Listar(
        [FromQuery] AsistenciasQuery query,
        CancellationToken cancellationToken)
    {
        var resultado = await _asistencias.ListarAsync(query, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>Historial de asistencias del socio autenticado. Solo SOCIO.</summary>
    [HttpGet("mi-historial")]
    [Authorize(Roles = RolesApp.Socio)]
    [ProducesResponseType(typeof(PagedResult<AsistenciaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<AsistenciaDto>>> MiHistorial(
        [FromQuery] AsistenciasQuery query,
        CancellationToken cancellationToken)
    {
        var resultado = await _asistencias.ListarMiHistorialAsync(query, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>
    /// Resumen estadistico de las asistencias del socio autenticado, calculado
    /// con el procedimiento almacenado dbo.usp_ResumenAsistenciasPorSocio.
    /// Solo SOCIO.
    /// </summary>
    [HttpGet("mi-resumen")]
    [Authorize(Roles = RolesApp.Socio)]
    [ProducesResponseType(typeof(ResumenAsistenciasDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ResumenAsistenciasDto>> MiResumen(
        [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta,
        CancellationToken cancellationToken)
    {
        var resumen = await _asistencias.ObtenerMiResumenAsync(desde, hasta, cancellationToken);

        return Ok(resumen);
    }

    /// <summary>
    /// Historial de un socio concreto. ADMIN cualquiera, ENTRENADOR solo sus
    /// asignados, SOCIO solo el propio.
    /// </summary>
    [HttpGet("socio/{socioId:int}")]
    [ProducesResponseType(typeof(PagedResult<AsistenciaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<AsistenciaDto>>> PorSocio(
        int socioId,
        [FromQuery] AsistenciasQuery query,
        CancellationToken cancellationToken)
    {
        var resultado = await _asistencias.ListarDeSocioAsync(socioId, query, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>
    /// Resumen estadistico de un socio concreto (procedimiento almacenado).
    /// ADMIN y ENTRENADOR, con la misma restriccion de socios asignados.
    /// </summary>
    [HttpGet("resumen/{socioId:int}")]
    [Authorize(Roles = RolesApp.AdminOEntrenador)]
    [ProducesResponseType(typeof(ResumenAsistenciasDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ResumenAsistenciasDto>> Resumen(
        int socioId,
        [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta,
        CancellationToken cancellationToken)
    {
        var resumen = await _asistencias.ObtenerResumenAsync(socioId, desde, hasta, cancellationToken);

        return Ok(resumen);
    }
}
