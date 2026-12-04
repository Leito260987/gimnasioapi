using GimnasioApi.Dtos.Auth;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Security;
using GimnasioApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GimnasioApi.Controllers;

/// <summary>
/// Autenticacion y gestion de la sesion. Es el unico controlador con
/// endpoints publicos: login y refresh.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly ICurrentUser _usuarioActual;

    public AuthController(IAuthService auth, ICurrentUser usuarioActual)
    {
        _auth = auth;
        _usuarioActual = usuarioActual;
    }

    /// <summary>
    /// Valida las credenciales y devuelve el par de tokens.
    /// Acepta indistintamente el nombre de usuario o el correo electronico.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var respuesta = await _auth.LoginAsync(request, ObtenerIp(), cancellationToken);

        return Ok(respuesta);
    }

    /// <summary>
    /// Entrega un nuevo access token a partir de un refresh token vigente.
    /// Cada refresco rota el refresh token: el anterior queda revocado.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponse>> Refresh(
        [FromBody] RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        var respuesta = await _auth.RefrescarAsync(request, ObtenerIp(), cancellationToken);

        return Ok(respuesta);
    }

    /// <summary>Revoca el refresh token enviado (cierra la sesion actual).</summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Logout(
        [FromBody] RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        await _auth.CerrarSesionAsync(request, cancellationToken);

        return NoContent();
    }

    /// <summary>Revoca todos los refresh tokens del usuario autenticado.</summary>
    [HttpPost("logout-todas")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> LogoutTodas(CancellationToken cancellationToken)
    {
        var revocadas = await _auth.CerrarTodasLasSesionesAsync(
            _usuarioActual.RequerirUserId(), cancellationToken);

        return Ok(new { sesionesCerradas = revocadas });
    }

    /// <summary>Devuelve el perfil del usuario autenticado, con sus roles.</summary>
    [HttpGet("perfil")]
    [Authorize]
    [ProducesResponseType(typeof(PerfilDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PerfilDto>> Perfil(CancellationToken cancellationToken)
    {
        var perfil = await _auth.ObtenerPerfilAsync(_usuarioActual.RequerirUserId(), cancellationToken);

        return Ok(perfil);
    }

    /// <summary>
    /// Cambia la contraseña del usuario autenticado. Por seguridad, cierra
    /// todas sus sesiones abiertas.
    /// </summary>
    [HttpPost("cambiar-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CambiarPassword(
        [FromBody] CambiarPasswordRequest request,
        CancellationToken cancellationToken)
    {
        await _auth.CambiarPasswordAsync(_usuarioActual.RequerirUserId(), request, cancellationToken);

        return NoContent();
    }

    private string? ObtenerIp() => HttpContext.Connection.RemoteIpAddress?.ToString();
}
