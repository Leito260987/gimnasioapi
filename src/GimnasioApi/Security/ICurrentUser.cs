using System.Security.Claims;
using GimnasioApi.Common;

namespace GimnasioApi.Security;

/// <summary>
/// Acceso tipado al usuario de la peticion actual. Evita que los servicios
/// dependan de HttpContext y centraliza la lectura de los claims del JWT.
/// </summary>
public interface ICurrentUser
{
    bool EstaAutenticado { get; }

    /// <summary>UserId tomado del claim "sub". Null si no hay usuario autenticado.</summary>
    int? UserId { get; }

    string? UserName { get; }

    /// <summary>SocioId del token, cuando el usuario tiene perfil de socio.</summary>
    int? SocioId { get; }

    /// <summary>EntrenadorId del token, cuando el usuario tiene perfil de entrenador.</summary>
    int? EntrenadorId { get; }

    IReadOnlyList<string> Roles { get; }

    bool EsAdmin { get; }

    bool EsEntrenador { get; }

    bool EsSocio { get; }

    /// <summary>Devuelve el UserId o lanza 401 si la peticion no esta autenticada.</summary>
    int RequerirUserId();

    /// <summary>Devuelve el SocioId del token o lanza 403 si el usuario no tiene perfil de socio.</summary>
    int RequerirSocioId();

    /// <summary>Devuelve el EntrenadorId del token o lanza 403 si el usuario no tiene perfil de entrenador.</summary>
    int RequerirEntrenadorId();
}

/// <inheritdoc />
public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public CurrentUser(IHttpContextAccessor accessor) => _accessor = accessor;

    private ClaimsPrincipal? Principal => _accessor.HttpContext?.User;

    public bool EstaAutenticado => Principal?.Identity?.IsAuthenticated == true;

    public int? UserId => LeerEntero(ClaimTypes.NameIdentifier);

    public string? UserName => Principal?.FindFirstValue(ClaimTypes.Name);

    public int? SocioId => LeerEntero(ClaimsApp.SocioId);

    public int? EntrenadorId => LeerEntero(ClaimsApp.EntrenadorId);

    public IReadOnlyList<string> Roles =>
        Principal?.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList() ?? new List<string>();

    public bool EsAdmin => Principal?.IsInRole(RolesApp.Admin) == true;

    public bool EsEntrenador => Principal?.IsInRole(RolesApp.Entrenador) == true;

    public bool EsSocio => Principal?.IsInRole(RolesApp.Socio) == true;

    public int RequerirUserId() =>
        UserId ?? throw new UnauthorizedException("La peticion no contiene un usuario autenticado valido.");

    public int RequerirSocioId() =>
        SocioId ?? throw new ForbiddenException(
            "Su cuenta no tiene un perfil de socio asociado, por lo que no puede acceder a este recurso.");

    public int RequerirEntrenadorId() =>
        EntrenadorId ?? throw new ForbiddenException(
            "Su cuenta no tiene un perfil de entrenador asociado, por lo que no puede acceder a este recurso.");

    private int? LeerEntero(string claimType)
    {
        var valor = Principal?.FindFirstValue(claimType);
        return int.TryParse(valor, out var numero) ? numero : null;
    }
}
