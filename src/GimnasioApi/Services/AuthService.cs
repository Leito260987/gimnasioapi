using GimnasioApi.Common;
using GimnasioApi.Dtos.Auth;
using GimnasioApi.Models;
using GimnasioApi.Repositories;
using Microsoft.AspNetCore.Identity;

namespace GimnasioApi.Services;

public interface IAuthService
{
    Task<TokenResponse> LoginAsync(LoginRequest request, string? ip, CancellationToken cancellationToken = default);

    Task<TokenResponse> RefrescarAsync(
        RefreshTokenRequest request,
        string? ip,
        CancellationToken cancellationToken = default);

    /// <summary>Revoca el refresh token indicado (cierre de sesion del dispositivo actual).</summary>
    Task CerrarSesionAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default);

    /// <summary>Revoca todos los refresh tokens vigentes del usuario.</summary>
    Task<int> CerrarTodasLasSesionesAsync(int userId, CancellationToken cancellationToken = default);

    Task<PerfilDto> ObtenerPerfilAsync(int userId, CancellationToken cancellationToken = default);

    Task CambiarPasswordAsync(
        int userId,
        CambiarPasswordRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Autenticacion con JWT. Emite un access token de corta duracion y un refresh
/// token de larga duracion con rotacion: cada refresco invalida el token usado
/// y entrega uno nuevo.
/// </summary>
public class AuthService : IAuthService
{
    private readonly IUserRepository _usuarios;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly ITokenService _tokens;
    private readonly IPasswordHasher<Users> _hasher;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IUserRepository usuarios,
        IRefreshTokenRepository refreshTokens,
        ITokenService tokens,
        IPasswordHasher<Users> hasher,
        IUnitOfWork unitOfWork,
        ILogger<AuthService> logger)
    {
        _usuarios = usuarios;
        _refreshTokens = refreshTokens;
        _tokens = tokens;
        _hasher = hasher;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<TokenResponse> LoginAsync(
        LoginRequest request,
        string? ip,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _usuarios.ObtenerParaLoginAsync(request.Usuario, cancellationToken);

        // Se responde el mismo mensaje cuando el usuario no existe y cuando la
        // contraseña es incorrecta, para no revelar que cuentas estan dadas de alta.
        if (usuario is null)
        {
            _logger.LogWarning("Intento de login con un usuario inexistente: {Usuario}.", request.Usuario);
            throw new UnauthorizedException("Usuario o contraseña incorrectos.");
        }

        if (!usuario.IsActive)
        {
            _logger.LogWarning("Intento de login sobre la cuenta desactivada {UserId}.", usuario.UserId);
            throw new UnauthorizedException(
                "La cuenta se encuentra desactivada. Comuniquese con el administrador del gimnasio.");
        }

        var resultado = _hasher.VerifyHashedPassword(usuario, usuario.PasswordHash, request.Password);

        if (resultado == PasswordVerificationResult.Failed)
        {
            _logger.LogWarning("Contraseña incorrecta para el usuario {UserId}.", usuario.UserId);
            throw new UnauthorizedException("Usuario o contraseña incorrectos.");
        }

        // Si el hash quedo con parametros antiguos, se regraba con los actuales.
        if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
        {
            usuario.PasswordHash = _hasher.HashPassword(usuario, request.Password);
            usuario.UpdatedAt = Fechas.Ahora;
        }

        usuario.LastLoginAt = Fechas.Ahora;

        var respuesta = await EmitirTokensAsync(usuario, ip, cancellationToken);
        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation("Login correcto del usuario {UserId} ({UserName}).",
            usuario.UserId, usuario.UserName);

        return respuesta;
    }

    public async Task<TokenResponse> RefrescarAsync(
        RefreshTokenRequest request,
        string? ip,
        CancellationToken cancellationToken = default)
    {
        var hash = _tokens.CalcularHash(request.RefreshToken);
        var almacenado = await _refreshTokens.ObtenerPorHashAsync(hash, cancellationToken);

        if (almacenado is null)
        {
            throw new UnauthorizedException("El token de refresco no es valido.");
        }

        // Reutilizacion de un token ya rotado: se asume robo y se cierran todas
        // las sesiones del usuario.
        if (almacenado.RevokedAt is not null)
        {
            _logger.LogWarning(
                "Se reutilizo un refresh token ya revocado del usuario {UserId}. Se revocan todas sus sesiones.",
                almacenado.UserId);

            await RevocarTodosAsync(almacenado.UserId, "Reutilizacion de un token revocado", cancellationToken);
            await _unitOfWork.GuardarCambiosAsync(cancellationToken);

            throw new UnauthorizedException(
                "El token de refresco ya fue utilizado. Por seguridad se cerraron todas las sesiones.");
        }

        if (almacenado.ExpiresAt <= Fechas.AhoraUtc)
        {
            throw new UnauthorizedException("El token de refresco expiro. Inicie sesion nuevamente.");
        }

        var usuario = await _usuarios.ObtenerParaTokenAsync(almacenado.UserId, cancellationToken);

        if (usuario is null || !usuario.IsActive)
        {
            throw new UnauthorizedException("La cuenta asociada al token ya no esta disponible.");
        }

        // La rotacion revoca el token anterior y crea el nuevo; ambas escrituras
        // deben confirmarse juntas.
        await using var transaccion = await _unitOfWork.IniciarTransaccionAsync(cancellationToken);

        var respuesta = await EmitirTokensAsync(usuario, ip, cancellationToken);

        almacenado.RevokedAt = Fechas.AhoraUtc;
        almacenado.RevokedReason = "Rotado al refrescar la sesion";
        almacenado.ReplacedByTokenHash = _tokens.CalcularHash(respuesta.RefreshToken);
        _refreshTokens.Actualizar(almacenado);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);

        _logger.LogInformation("Refresh token rotado para el usuario {UserId}.", usuario.UserId);

        return respuesta;
    }

    public async Task CerrarSesionAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        var hash = _tokens.CalcularHash(request.RefreshToken);
        var almacenado = await _refreshTokens.ObtenerPorHashAsync(hash, cancellationToken);

        if (almacenado is null)
        {
            throw new NotFoundException("El token de refresco indicado no existe.");
        }

        if (almacenado.RevokedAt is not null)
        {
            // Cerrar una sesion ya cerrada no es un error: el resultado es el mismo.
            return;
        }

        almacenado.RevokedAt = Fechas.AhoraUtc;
        almacenado.RevokedReason = "Cierre de sesion solicitado por el usuario";
        _refreshTokens.Actualizar(almacenado);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation("Sesion cerrada para el usuario {UserId}.", almacenado.UserId);
    }

    public async Task<int> CerrarTodasLasSesionesAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var revocados = await RevocarTodosAsync(userId, "Cierre de todas las sesiones", cancellationToken);
        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        return revocados;
    }

    public async Task<PerfilDto> ObtenerPerfilAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _usuarios.ObtenerConPerfilesAsync(userId, cancellationToken)
            ?? throw NotFoundException.For("el usuario", userId);

        return new PerfilDto
        {
            UserId = usuario.UserId,
            UserName = usuario.UserName,
            Email = usuario.Email,
            PhoneNumber = usuario.PhoneNumber,
            IsActive = usuario.IsActive,
            LastLoginAt = usuario.LastLoginAt,
            CreatedAt = usuario.CreatedAt,
            Roles = usuario.UserRoles.Select(ur => ur.Role.Name).OrderBy(n => n).ToList(),
            SocioId = usuario.Socios?.SocioId,
            EntrenadorId = usuario.Entrenadores?.EntrenadorId
        };
    }

    public async Task CambiarPasswordAsync(
        int userId,
        CambiarPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _usuarios.ObtenerPorIdAsync(userId)
            ?? throw NotFoundException.For("el usuario", userId);

        var verificacion = _hasher.VerifyHashedPassword(usuario, usuario.PasswordHash, request.PasswordActual);

        if (verificacion == PasswordVerificationResult.Failed)
        {
            throw new UnauthorizedException("La contraseña actual no es correcta.");
        }

        if (request.PasswordActual == request.PasswordNueva)
        {
            throw new BusinessRuleException("La nueva contraseña debe ser distinta de la actual.");
        }

        // Cambiar la contraseña invalida las sesiones abiertas: ambas
        // operaciones van dentro de la misma transaccion.
        await using var transaccion = await _unitOfWork.IniciarTransaccionAsync(cancellationToken);

        usuario.PasswordHash = _hasher.HashPassword(usuario, request.PasswordNueva);
        usuario.UpdatedAt = Fechas.Ahora;
        _usuarios.Actualizar(usuario);

        await RevocarTodosAsync(userId, "Cambio de contraseña", cancellationToken);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);

        _logger.LogInformation("El usuario {UserId} cambio su contraseña y se revocaron sus sesiones.", userId);
    }

    /// <summary>Crea el par access/refresh del usuario y deja el refresh pendiente de guardar.</summary>
    private async Task<TokenResponse> EmitirTokensAsync(
        Users usuario,
        string? ip,
        CancellationToken cancellationToken)
    {
        var roles = usuario.UserRoles
            .Where(ur => ur.Role.IsActive)
            .Select(ur => ur.Role.Name)
            .OrderBy(nombre => nombre)
            .ToList();

        var socioId = usuario.Socios?.SocioId;
        var entrenadorId = usuario.Entrenadores?.EntrenadorId;

        var access = _tokens.GenerarAccessToken(usuario, roles, socioId, entrenadorId);
        var refresh = _tokens.GenerarRefreshToken(usuario.UserId, access.JwtId, ip);

        await _refreshTokens.AgregarAsync(refresh.Entidad, cancellationToken);

        return new TokenResponse
        {
            AccessToken = access.Token,
            RefreshToken = refresh.TokenPlano,
            ExpiresIn = _tokens.MinutosAccessToken * 60,
            AccessTokenExpiresAt = access.ExpiraEn,
            RefreshTokenExpiresAt = refresh.Entidad.ExpiresAt,
            Usuario = new UsuarioAutenticadoDto
            {
                UserId = usuario.UserId,
                UserName = usuario.UserName,
                Email = usuario.Email,
                Roles = roles,
                SocioId = socioId,
                EntrenadorId = entrenadorId
            }
        };
    }

    /// <summary>Marca como revocados todos los refresh tokens vigentes del usuario.</summary>
    private async Task<int> RevocarTodosAsync(int userId, string motivo, CancellationToken cancellationToken)
    {
        var vigentes = await _refreshTokens.ObtenerVigentesDeUsuarioAsync(userId, cancellationToken);
        var ahora = Fechas.AhoraUtc;

        foreach (var token in vigentes)
        {
            token.RevokedAt = ahora;
            token.RevokedReason = motivo;
        }

        return vigentes.Count;
    }
}
