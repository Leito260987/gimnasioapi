using System.ComponentModel.DataAnnotations;

namespace GimnasioApi.Configurations;

/// <summary>
/// Parametros de firma y vigencia del JWT. Se enlazan desde la seccion
/// "Jwt" de appsettings.json y se validan al arrancar, de modo que la
/// aplicacion no llegue a atender peticiones con una clave invalida.
/// </summary>
public class JwtSettings
{
    public const string SectionName = "Jwt";

    /// <summary>Emisor del token (claim iss).</summary>
    [Required(ErrorMessage = "Jwt:Issuer es obligatorio.")]
    public string Issuer { get; set; } = string.Empty;

    /// <summary>Audiencia del token (claim aud).</summary>
    [Required(ErrorMessage = "Jwt:Audience es obligatorio.")]
    public string Audience { get; set; } = string.Empty;

    /// <summary>
    /// Clave simetrica para firmar con HMAC-SHA256. Se exige una longitud
    /// minima de 32 caracteres porque HS256 trabaja con claves de 256 bits.
    /// </summary>
    [Required(ErrorMessage = "Jwt:Key es obligatorio.")]
    [MinLength(32, ErrorMessage = "Jwt:Key debe tener al menos 32 caracteres para firmar con HS256.")]
    public string Key { get; set; } = string.Empty;

    /// <summary>Vigencia del token de acceso, en minutos.</summary>
    [Range(1, 1440, ErrorMessage = "Jwt:AccessTokenMinutes debe estar entre 1 y 1440.")]
    public int AccessTokenMinutes { get; set; } = 30;

    /// <summary>Vigencia del token de refresco, en dias.</summary>
    [Range(1, 90, ErrorMessage = "Jwt:RefreshTokenDays debe estar entre 1 y 90.")]
    public int RefreshTokenDays { get; set; } = 7;
}
