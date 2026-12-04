using GimnasioApi.Common;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Dtos.Entrenadores;
using GimnasioApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GimnasioApi.Controllers;

/// <summary>
/// Administracion de entrenadores.
///
/// El alta, la modificacion y la baja estan reservadas a ADMIN, tal como exige
/// el enunciado ("solo ADMIN puede registrar entrenadores").
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class EntrenadoresController : ControllerBase
{
    private readonly IEntrenadorService _entrenadores;

    public EntrenadoresController(IEntrenadorService entrenadores) => _entrenadores = entrenadores;

    /// <summary>Listado paginado de entrenadores. Disponible para ADMIN y ENTRENADOR.</summary>
    [HttpGet]
    [Authorize(Roles = RolesApp.AdminOEntrenador)]
    [ProducesResponseType(typeof(PagedResult<EntrenadorDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<EntrenadorDto>>> Listar(
        [FromQuery] EntrenadoresQuery query,
        CancellationToken cancellationToken)
    {
        var resultado = await _entrenadores.ListarAsync(query, cancellationToken);

        return Ok(resultado);
    }

    /// <summary>Perfil del entrenador autenticado. Solo ENTRENADOR.</summary>
    [HttpGet("mi-perfil")]
    [Authorize(Roles = RolesApp.Entrenador)]
    [ProducesResponseType(typeof(EntrenadorDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<EntrenadorDto>> MiPerfil(CancellationToken cancellationToken)
    {
        var entrenador = await _entrenadores.ObtenerMiPerfilAsync(cancellationToken);

        return Ok(entrenador);
    }

    /// <summary>Detalle de un entrenador. Disponible para ADMIN y ENTRENADOR.</summary>
    [HttpGet("{entrenadorId:int}")]
    [Authorize(Roles = RolesApp.AdminOEntrenador)]
    [ProducesResponseType(typeof(EntrenadorDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EntrenadorDto>> Obtener(
        int entrenadorId,
        CancellationToken cancellationToken)
    {
        var entrenador = await _entrenadores.ObtenerAsync(entrenadorId, cancellationToken);

        return Ok(entrenador);
    }

    /// <summary>
    /// Registra un entrenador: crea su cuenta, le asigna el rol ENTRENADOR y
    /// crea su perfil profesional. Solo ADMIN.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(typeof(EntrenadorDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<EntrenadorDto>> Crear(
        [FromBody] CrearEntrenadorRequest request,
        CancellationToken cancellationToken)
    {
        var entrenador = await _entrenadores.CrearAsync(request, cancellationToken);

        return CreatedAtAction(
            nameof(Obtener),
            new { entrenadorId = entrenador.EntrenadorId },
            entrenador);
    }

    /// <summary>Actualiza los datos profesionales del entrenador. Solo ADMIN.</summary>
    [HttpPut("{entrenadorId:int}")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(typeof(EntrenadorDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EntrenadorDto>> Actualizar(
        int entrenadorId,
        [FromBody] ActualizarEntrenadorRequest request,
        CancellationToken cancellationToken)
    {
        var entrenador = await _entrenadores.ActualizarAsync(entrenadorId, request, cancellationToken);

        return Ok(entrenador);
    }

    /// <summary>
    /// Baja logica del entrenador. Tambien libera las asignaciones que tenia
    /// sobre sus socios. Solo ADMIN.
    /// </summary>
    [HttpDelete("{entrenadorId:int}")]
    [Authorize(Roles = RolesApp.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Desactivar(int entrenadorId, CancellationToken cancellationToken)
    {
        await _entrenadores.DesactivarAsync(entrenadorId, cancellationToken);

        return NoContent();
    }
}
