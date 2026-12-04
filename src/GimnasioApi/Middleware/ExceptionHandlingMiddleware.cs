using System.Text.Json;
using GimnasioApi.Common;
using GimnasioApi.Dtos.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Middleware;

/// <summary>
/// Manejo centralizado de errores. Captura cualquier excepcion que suba por el
/// pipeline y la traduce a una respuesta JSON uniforme, de modo que los
/// controladores no tengan que repetir bloques try/catch.
/// </summary>
public class ExceptionHandlingMiddleware
{
    // Numeros de error de SQL Server que corresponden a datos enviados por el
    // cliente y no a un fallo del servidor.
    private const int SqlUniqueIndexViolation = 2601;
    private const int SqlUniqueConstraintViolation = 2627;
    private const int SqlConstraintViolation = 547;  // FK o CHECK
    private const int SqlNotNullViolation = 515;
    private const int SqlStringTruncated = 2628;

    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await EscribirRespuestaAsync(context, ex);
        }
    }

    private async Task EscribirRespuestaAsync(HttpContext context, Exception ex)
    {
        // Si la respuesta ya empezo a enviarse no se puede reescribir la cabecera.
        if (context.Response.HasStarted)
        {
            _logger.LogError(ex, "Excepcion lanzada con la respuesta ya iniciada en {Path}.", context.Request.Path);
            return;
        }

        var (status, code, mensaje) = Traducir(ex);

        if (status >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(ex, "Error no controlado en {Method} {Path}.",
                context.Request.Method, context.Request.Path);
        }
        else
        {
            _logger.LogWarning("Peticion rechazada ({Status} {Code}) en {Method} {Path}: {Mensaje}",
                status, code, context.Request.Method, context.Request.Path, mensaje);
        }

        var respuesta = new ErrorResponse
        {
            Status = status,
            Code = code,
            Message = mensaje,
            Path = context.Request.Path,
            TraceId = context.TraceIdentifier
        };

        // En desarrollo se adjunta el detalle tecnico para facilitar la depuracion;
        // en produccion nunca se expone la traza interna.
        if (_environment.IsDevelopment() && status >= StatusCodes.Status500InternalServerError)
        {
            respuesta.Errors = new Dictionary<string, string[]>
            {
                ["excepcion"] = new[] { ex.GetType().Name, ex.Message }
            };
        }

        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";

        await context.Response.WriteAsync(JsonSerializer.Serialize(respuesta, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        }));
    }

    /// <summary>Convierte la excepcion en codigo HTTP, codigo de error y mensaje.</summary>
    private static (int Status, string Code, string Mensaje) Traducir(Exception ex) => ex switch
    {
        // Errores propios del dominio: ya traen su codigo HTTP.
        AppException app => (app.StatusCode, app.ErrorCode, app.Message),

        // Errores de persistencia: se inspecciona el SqlException interno.
        DbUpdateConcurrencyException => (
            StatusCodes.Status409Conflict,
            "CONFLICTO_CONCURRENCIA",
            "El registro fue modificado por otro usuario. Vuelva a consultarlo e intente de nuevo."),

        DbUpdateException dbEx when dbEx.InnerException is SqlException sql => TraducirSql(sql),

        SqlException sql => TraducirSql(sql),

        // Datos mal formados que llegan hasta el servicio.
        ArgumentException or FormatException => (
            StatusCodes.Status400BadRequest,
            "SOLICITUD_INVALIDA",
            ex.Message),

        OperationCanceledException => (
            StatusCodes.Status499ClientClosedRequest,
            "SOLICITUD_CANCELADA",
            "La peticion fue cancelada por el cliente."),

        _ => (
            StatusCodes.Status500InternalServerError,
            "ERROR_INTERNO",
            "Ocurrio un error inesperado al procesar la solicitud.")
    };

    /// <summary>
    /// Traduce los errores de SQL Server que son consecuencia de los datos
    /// enviados (duplicados, claves foraneas, CHECK) a respuestas 4xx claras.
    /// </summary>
    private static (int Status, string Code, string Mensaje) TraducirSql(SqlException sql) => sql.Number switch
    {
        SqlUniqueIndexViolation or SqlUniqueConstraintViolation => (
            StatusCodes.Status409Conflict,
            "REGISTRO_DUPLICADO",
            "Ya existe un registro con esos datos unicos (usuario, correo o nombre)."),

        SqlConstraintViolation => (
            StatusCodes.Status422UnprocessableEntity,
            "RESTRICCION_DE_DATOS",
            "La operacion viola una restriccion de la base de datos: " +
            "verifique que las entidades relacionadas existan y que los valores esten dentro del rango permitido."),

        SqlNotNullViolation => (
            StatusCodes.Status400BadRequest,
            "CAMPO_OBLIGATORIO",
            "Falta un campo obligatorio requerido por la base de datos."),

        SqlStringTruncated => (
            StatusCodes.Status400BadRequest,
            "LONGITUD_EXCEDIDA",
            "Uno de los textos enviados supera la longitud permitida por la base de datos."),

        // Errores lanzados con THROW desde los procedimientos almacenados.
        >= 50000 and < 51000 => (
            StatusCodes.Status422UnprocessableEntity,
            "REGLA_DE_NEGOCIO",
            sql.Message),

        -2 => (
            StatusCodes.Status504GatewayTimeout,
            "TIEMPO_AGOTADO",
            "La base de datos tardo demasiado en responder."),

        53 or 4060 or 18456 => (
            StatusCodes.Status503ServiceUnavailable,
            "BASE_DE_DATOS_NO_DISPONIBLE",
            "No fue posible conectar con la base de datos del gimnasio."),

        _ => (
            StatusCodes.Status500InternalServerError,
            "ERROR_BASE_DE_DATOS",
            "Ocurrio un error al acceder a la base de datos.")
    };
}
