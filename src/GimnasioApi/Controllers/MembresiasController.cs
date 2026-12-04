using GimnasioApi.Common;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Dtos.Membresias;
using GimnasioApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GimnasioApi.Controllers;

/// <summary>
/// Catalogo de planes y contratacion de membresias.
///
/// Reparto de permisos:
///   ADMIN      -> administra el catalogo y contrata planes a los socios.
///   ENTRENADOR -> consulta el catalogo y las membresias de sus socios.
///   SOCIO      -> consulta el catalogo y sus propias membresias.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class MembresiasController : ControllerBase
{
    private readonly IMembresiaService _membresias;

    public MembresiasController(IMembresiaService membresias) => _membresias = membresias;

    /// <summary>Catalogo de planes. Disponible para cualquier usuario autenticado.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<MembresiaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<MembresiaDto>>> Listar(
        [FromQuery] MembresiasQuery query,
        CancellationToken cancellationToken)
    {
        var resultado = await _membresias.ListarCatalogoAsync(query, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>
    /// Membresias activas proximas a vencer. Se resuelve con el procedimiento
    /// almacenado dbo.usp_MembresiasPorVencer. Solo ADMIN.
    /// </summary>
    [HttpGet("por-vencer")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(typeof(IReadOnlyList<MembresiaPorVencerDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<IReadOnlyList<MembresiaPorVencerDto>>> PorVencer(
        [FromQuery] int dias = 7,
        CancellationToken cancellationToken = default)
    {
        var resultado = await _membresias.ObtenerPorVencerAsync(dias, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>Membresias del socio autenticado. Solo SOCIO.</summary>
    [HttpGet("mis-membresias")]
    [Authorize(Roles = RolesApp.Socio)]
    [ProducesResponseType(typeof(PagedResult<SocioMembresiaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<SocioMembresiaDto>>> MisMembresias(
        [FromQuery] PaginacionQuery query,
        CancellationToken cancellationToken)
    {
        var resultado = await _membresias.ListarMisMembresiasAsync(query, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>
    /// Historial de membresias de un socio. ADMIN cualquiera, ENTRENADOR solo
    /// sus asignados, SOCIO solo el propio.
    /// </summary>
    [HttpGet("socio/{socioId:int}")]
    [ProducesResponseType(typeof(PagedResult<SocioMembresiaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<SocioMembresiaDto>>> PorSocio(
        int socioId,
        [FromQuery] PaginacionQuery query,
        CancellationToken cancellationToken)
    {
        var resultado = await _membresias.ListarDeSocioAsync(socioId, query, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>Detalle de un plan del catalogo.</summary>
    [HttpGet("{membresiaId:int}")]
    [ProducesResponseType(typeof(MembresiaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MembresiaDto>> Obtener(
        int membresiaId,
        CancellationToken cancellationToken)
    {
        var membresia = await _membresias.ObtenerAsync(membresiaId, cancellationToken);

        return Ok(membresia);
    }

    /// <summary>Crea un plan en el catalogo. Solo ADMIN.</summary>
    [HttpPost]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(typeof(MembresiaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MembresiaDto>> Crear(
        [FromBody] CrearMembresiaRequest request,
        CancellationToken cancellationToken)
    {
        var membresia = await _membresias.CrearAsync(request, cancellationToken);

        return CreatedAtAction(nameof(Obtener), new { membresiaId = membresia.MembresiaId }, membresia);
    }

    /// <summary>Actualiza un plan del catalogo. Solo ADMIN.</summary>
    [HttpPut("{membresiaId:int}")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(typeof(MembresiaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MembresiaDto>> Actualizar(
        int membresiaId,
        [FromBody] ActualizarMembresiaRequest request,
        CancellationToken cancellationToken)
    {
        var membresia = await _membresias.ActualizarAsync(membresiaId, request, cancellationToken);

        return Ok(membresia);
    }

    /// <summary>
    /// Baja logica del plan. No se borra porque hay contrataciones que lo
    /// referencian. Solo ADMIN.
    /// </summary>
    [HttpDelete("{membresiaId:int}")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Desactivar(int membresiaId, CancellationToken cancellationToken)
    {
        await _membresias.DesactivarAsync(membresiaId, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Contrata un plan para un socio. Dentro de la misma transaccion vence las
    /// membresias ACTIVA anteriores del socio. Solo ADMIN.
    /// </summary>
    [HttpPost("asignar")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(typeof(SocioMembresiaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SocioMembresiaDto>> AsignarASocio(
        [FromBody] AsignarMembresiaRequest request,
        CancellationToken cancellationToken)
    {
        var contratacion = await _membresias.AsignarASocioAsync(request, cancellationToken);

        return CreatedAtAction(
            nameof(PorSocio),
            new { socioId = contratacion.SocioId },
            contratacion);
    }

    /// <summary>Cambia el estado de una membresia contratada. Solo ADMIN.</summary>
    [HttpPatch("contratadas/{socioMembresiaId:int}/estado")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(typeof(SocioMembresiaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SocioMembresiaDto>> CambiarEstado(
        int socioMembresiaId,
        [FromBody] CambiarEstadoMembresiaRequest request,
        CancellationToken cancellationToken)
    {
        var contratacion = await _membresias.CambiarEstadoAsync(socioMembresiaId, request, cancellationToken);

        return Ok(contratacion);
    }
}
