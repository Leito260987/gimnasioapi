using System.ComponentModel.DataAnnotations;
using GimnasioApi.Dtos.Common;

namespace GimnasioApi.Dtos.Asistencias;

/// <summary>
/// Registro de entrada al gimnasio. Lo ejecutan ADMIN o ENTRENADOR.
/// El servidor guarda quien lo registro en RegistradaPorUserId.
/// </summary>
public class RegistrarEntradaRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Debe indicar un socio valido.")]
    public int SocioId { get; set; }

    /// <summary>
    /// Momento de la entrada. Si se omite se usa la hora del servidor.
    /// No se admiten fechas futuras.
    /// </summary>
    public DateTime? FechaHoraEntrada { get; set; }

    [StringLength(300, ErrorMessage = "Las observaciones no pueden superar los 300 caracteres.")]
    public string? Observaciones { get; set; }
}

/// <summary>Cierre de una visita abierta.</summary>
public class RegistrarSalidaRequest
{
    /// <summary>
    /// Momento de la salida. Si se omite se usa la hora del servidor.
    /// Debe ser posterior o igual a la entrada (lo exige CK_Asistencias_Rango).
    /// </summary>
    public DateTime? FechaHoraSalida { get; set; }

    [StringLength(300, ErrorMessage = "Las observaciones no pueden superar los 300 caracteres.")]
    public string? Observaciones { get; set; }
}

/// <summary>Asistencia devuelta por la API.</summary>
public class AsistenciaDto
{
    public int AsistenciaId { get; set; }

    public int SocioId { get; set; }

    public string Socio { get; set; } = string.Empty;

    public DateTime FechaHoraEntrada { get; set; }

    public DateTime? FechaHoraSalida { get; set; }

    /// <summary>Duracion de la visita en minutos. Null mientras no haya salida.</summary>
    public int? DuracionMinutos { get; set; }

    /// <summary>True mientras la visita no tenga hora de salida.</summary>
    public bool EnCurso { get; set; }

    public string? Observaciones { get; set; }

    public int? RegistradaPorUserId { get; set; }

    public string? RegistradaPor { get; set; }
}

/// <summary>Filtros del historial de asistencias.</summary>
public class AsistenciasQuery : PaginacionQuery
{
    /// <summary>
    /// Socio a consultar. En los endpoints propios del socio se ignora y se
    /// fuerza el SocioId del token.
    /// </summary>
    public int? SocioId { get; set; }

    public DateOnly? Desde { get; set; }

    public DateOnly? Hasta { get; set; }

    /// <summary>Si es true, devuelve solo las visitas sin hora de salida.</summary>
    public bool? SoloEnCurso { get; set; }
}

/// <summary>Resultado del procedimiento almacenado de resumen de asistencias.</summary>
public class ResumenAsistenciasDto
{
    public int SocioId { get; set; }

    public DateOnly FechaInicio { get; set; }

    public DateOnly FechaFin { get; set; }

    public int TotalVisitas { get; set; }

    public int VisitasCerradas { get; set; }

    public int VisitasSinSalida { get; set; }

    public decimal PromedioMinutos { get; set; }

    public DateTime? PrimeraVisita { get; set; }

    public DateTime? UltimaVisita { get; set; }

    /// <summary>Dias distintos en los que el socio asistio dentro del rango.</summary>
    public int DiasDistintos { get; set; }
}
