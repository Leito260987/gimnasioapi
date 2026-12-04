using GimnasioApi.Data;
using GimnasioApi.Dtos.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Security;

/// <summary>
/// Filtro de seguridad propio que se ejecuta despues de validar el JWT.
///
/// Motivo: el JWT es stateless, de modo que un token firmado sigue siendo
/// criptograficamente valido hasta que expira, aunque entre tanto el
/// administrador haya desactivado la cuenta. Este filtro comprueba contra la
/// base de datos que el usuario del token siga existiendo y activo, y corta la
/// peticion con 401 cuando ya no lo esta.
///
/// Se registra de forma global, pero no hace nada en los endpoints marcados
/// con [AllowAnonymous].
/// </summary>
public class UsuarioActivoFilter : IAsyncAuthorizationFilter
{
    private readonly GimnasioDbContext _context;
    private readonly ILogger<UsuarioActivoFilter> _logger;

    public UsuarioActivoFilter(GimnasioDbContext context, ILogger<UsuarioActivoFilter> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        // Los endpoints publicos (login, refresh) no requieren comprobacion.
        var endpoint = context.HttpContext.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return;
        }

        var usuario = context.HttpContext.User;
        if (usuario.Identity?.IsAuthenticated != true)
        {
            // La respuesta 401 la produce el middleware de autenticacion.
            return;
        }

        var userId = usuario.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(userId, out var id))
        {
            context.Result = Rechazar(context, "TOKEN_INVALIDO",
                "El token no contiene un identificador de usuario valido.");
            return;
        }

        var sigueActivo = await _context.Users
            .AsNoTracking()
            .AnyAsync(u => u.UserId == id && u.IsActive);

        if (!sigueActivo)
        {
            _logger.LogWarning(
                "Se rechazo un token valido porque el usuario {UserId} ya no esta activo o fue eliminado.", id);

            context.Result = Rechazar(context, "CUENTA_DESACTIVADA",
                "La cuenta asociada a este token fue desactivada o eliminada. Inicie sesion nuevamente.");
        }
    }

    private static IActionResult Rechazar(AuthorizationFilterContext context, string code, string mensaje) =>
        new ObjectResult(new ErrorResponse
        {
            Status = StatusCodes.Status401Unauthorized,
            Code = code,
            Message = mensaje,
            Path = context.HttpContext.Request.Path,
            TraceId = context.HttpContext.TraceIdentifier
        })
        {
            StatusCode = StatusCodes.Status401Unauthorized
        };
}
