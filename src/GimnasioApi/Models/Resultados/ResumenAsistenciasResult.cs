namespace GimnasioApi.Models.Resultados;

/// <summary>
/// Fila devuelta por el procedimiento almacenado
/// dbo.usp_ResumenAsistenciasPorSocio. La agregacion se calcula en SQL Server
/// para no traer todo el historial de asistencias a memoria.
/// </summary>
public class ResumenAsistenciasResult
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

    public int DiasDistintos { get; set; }
}
