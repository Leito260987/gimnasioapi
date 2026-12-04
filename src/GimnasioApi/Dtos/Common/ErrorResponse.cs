namespace GimnasioApi.Dtos.Common;

/// <summary>
/// Formato unico de error de la API. Todos los fallos (validacion, negocio,
/// autorizacion o error inesperado) se devuelven con esta forma, para que el
/// cliente siempre pueda leer el mismo contrato.
/// </summary>
public class ErrorResponse
{
    /// <summary>Codigo HTTP devuelto.</summary>
    public int Status { get; set; }

    /// <summary>Codigo corto y estable del error, por ejemplo RECURSO_NO_ENCONTRADO.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Mensaje legible para el usuario final.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Ruta que origino el error.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Momento del error en UTC.</summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Errores por campo cuando el fallo proviene de la validacion del modelo.
    /// Se omite cuando no aplica.
    /// </summary>
    public Dictionary<string, string[]>? Errors { get; set; }

    /// <summary>Identificador de la peticion, util para localizar el error en los logs.</summary>
    public string? TraceId { get; set; }
}
