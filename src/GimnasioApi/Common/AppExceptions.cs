namespace GimnasioApi.Common;

/// <summary>
/// Excepcion base del dominio. El middleware de errores la traduce al
/// codigo HTTP indicado en <see cref="StatusCode"/>, de modo que los
/// servicios no necesitan conocer nada de HTTP.
/// </summary>
public abstract class AppException : Exception
{
    protected AppException(string message, int statusCode, string errorCode)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
    }

    /// <summary>Codigo HTTP con el que se responde al cliente.</summary>
    public int StatusCode { get; }

    /// <summary>Codigo corto y estable para que el cliente identifique el error.</summary>
    public string ErrorCode { get; }
}

/// <summary>404 - El recurso solicitado no existe.</summary>
public class NotFoundException : AppException
{
    public NotFoundException(string message)
        : base(message, StatusCodes.Status404NotFound, "RECURSO_NO_ENCONTRADO")
    {
    }

    public static NotFoundException For(string entidad, object id) =>
        new($"No se encontro {entidad} con identificador {id}.");
}

/// <summary>409 - La operacion choca con el estado actual de los datos (duplicados, solapamientos).</summary>
public class ConflictException : AppException
{
    public ConflictException(string message)
        : base(message, StatusCodes.Status409Conflict, "CONFLICTO")
    {
    }
}

/// <summary>422 - Los datos son sintacticamente validos pero rompen una regla de negocio.</summary>
public class BusinessRuleException : AppException
{
    public BusinessRuleException(string message)
        : base(message, StatusCodes.Status422UnprocessableEntity, "REGLA_DE_NEGOCIO")
    {
    }
}

/// <summary>403 - El usuario esta autenticado pero no es dueño del recurso ni tiene permiso sobre el.</summary>
public class ForbiddenException : AppException
{
    public ForbiddenException(string message)
        : base(message, StatusCodes.Status403Forbidden, "ACCESO_DENEGADO")
    {
    }
}

/// <summary>401 - Credenciales invalidas o token no utilizable.</summary>
public class UnauthorizedException : AppException
{
    public UnauthorizedException(string message)
        : base(message, StatusCodes.Status401Unauthorized, "NO_AUTENTICADO")
    {
    }
}
