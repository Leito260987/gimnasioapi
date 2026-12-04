using System.ComponentModel.DataAnnotations;

namespace GimnasioApi.Dtos.Auth;

/// <summary>Credenciales enviadas al endpoint de login.</summary>
public class LoginRequest
{
    /// <summary>Nombre de usuario o correo electronico.</summary>
    [Required(ErrorMessage = "El usuario es obligatorio.")]
    [StringLength(256, MinimumLength = 3, ErrorMessage = "El usuario debe tener entre 3 y 256 caracteres.")]
    public string Usuario { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "La contraseña debe tener entre 6 y 100 caracteres.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Par de tokens devuelto tras un login o un refresco correcto.</summary>
public class TokenResponse
{
    public string AccessToken { get; set; } = string.Empty;

    public string RefreshToken { get; set; } = string.Empty;

    /// <summary>Tipo de esquema a usar en la cabecera Authorization.</summary>
    public string TokenType { get; set; } = "Bearer";

    /// <summary>Segundos de vida restantes del token de acceso.</summary>
    public int ExpiresIn { get; set; }

    /// <summary>Instante exacto de expiracion del token de acceso (UTC).</summary>
    public DateTime AccessTokenExpiresAt { get; set; }

    /// <summary>Instante exacto de expiracion del token de refresco (UTC).</summary>
    public DateTime RefreshTokenExpiresAt { get; set; }

    public UsuarioAutenticadoDto Usuario { get; set; } = new();
}

/// <summary>Datos del usuario que acompañan al token.</summary>
public class UsuarioAutenticadoDto
{
    public int UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();

    /// <summary>Identificador de socio, solo cuando el usuario tiene perfil de socio.</summary>
    public int? SocioId { get; set; }

    /// <summary>Identificador de entrenador, solo cuando el usuario tiene perfil de entrenador.</summary>
    public int? EntrenadorId { get; set; }
}

/// <summary>Solicitud de refresco: se envia el refresh token vigente.</summary>
public class RefreshTokenRequest
{
    [Required(ErrorMessage = "El token de refresco es obligatorio.")]
    public string RefreshToken { get; set; } = string.Empty;
}

/// <summary>Cambio de contraseña del propio usuario autenticado.</summary>
public class CambiarPasswordRequest
{
    [Required(ErrorMessage = "La contraseña actual es obligatoria.")]
    public string PasswordActual { get; set; } = string.Empty;

    [Required(ErrorMessage = "La nueva contraseña es obligatoria.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La nueva contraseña debe tener al menos 8 caracteres.")]
    [RegularExpression(
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$",
        ErrorMessage = "La nueva contraseña debe incluir al menos una minuscula, una mayuscula y un numero.")]
    public string PasswordNueva { get; set; } = string.Empty;

    [Required(ErrorMessage = "Debe confirmar la nueva contraseña.")]
    [Compare(nameof(PasswordNueva), ErrorMessage = "La confirmacion no coincide con la nueva contraseña.")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}

/// <summary>Perfil del usuario autenticado devuelto por GET /api/auth/perfil.</summary>
public class PerfilDto
{
    public int UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public bool IsActive { get; set; }

    public DateTime? LastLoginAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();

    public int? SocioId { get; set; }

    public int? EntrenadorId { get; set; }
}
