namespace GimnasioApi.Models.Resultados;

/// <summary>
/// Fila devuelta por el procedimiento almacenado dbo.usp_MembresiasPorVencer.
/// Se mapea como entidad sin clave porque es un resultado de solo lectura.
/// </summary>
public class MembresiaPorVencerResult
{
    public int SocioMembresiaId { get; set; }

    public int SocioId { get; set; }

    public string Socio { get; set; } = string.Empty;

    public string Correo { get; set; } = string.Empty;

    public string Membresia { get; set; } = string.Empty;

    public DateOnly FechaInicio { get; set; }

    public DateOnly FechaFin { get; set; }

    public int DiasRestantes { get; set; }

    public string Estado { get; set; } = string.Empty;

    public decimal MontoPagado { get; set; }
}
