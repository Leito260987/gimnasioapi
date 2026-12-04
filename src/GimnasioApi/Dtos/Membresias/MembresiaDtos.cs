using System.ComponentModel.DataAnnotations;
using GimnasioApi.Dtos.Common;

namespace GimnasioApi.Dtos.Membresias;

/// <summary>Alta de un plan en el catalogo dbo.Membresias. Solo ADMIN.</summary>
public class CrearMembresiaRequest
{
    [Required(ErrorMessage = "El nombre del plan es obligatorio.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "La descripcion no puede superar los 300 caracteres.")]
    public string? Descripcion { get; set; }

    [Range(1, 3650, ErrorMessage = "La duracion debe estar entre 1 y 3650 dias.")]
    public int DuracionDias { get; set; }

    [Range(0, 99999999.99, ErrorMessage = "El precio debe ser mayor o igual a 0.")]
    public decimal Precio { get; set; }

    public bool EsRenovable { get; set; } = true;
}

/// <summary>Actualizacion de un plan del catalogo. Solo ADMIN.</summary>
public class ActualizarMembresiaRequest
{
    [Required(ErrorMessage = "El nombre del plan es obligatorio.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "La descripcion no puede superar los 300 caracteres.")]
    public string? Descripcion { get; set; }

    [Range(1, 3650, ErrorMessage = "La duracion debe estar entre 1 y 3650 dias.")]
    public int DuracionDias { get; set; }

    [Range(0, 99999999.99, ErrorMessage = "El precio debe ser mayor o igual a 0.")]
    public decimal Precio { get; set; }

    public bool EsRenovable { get; set; } = true;

    public bool IsActive { get; set; } = true;
}

/// <summary>Plan del catalogo devuelto por la API.</summary>
public class MembresiaDto
{
    public int MembresiaId { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public string? Descripcion { get; set; }

    public int DuracionDias { get; set; }

    public decimal Precio { get; set; }

    public bool EsRenovable { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Contratacion de un plan para un socio. Al confirmarse, las membresias
/// ACTIVA previas del socio pasan a VENCIDA dentro de la misma transaccion.
/// </summary>
public class AsignarMembresiaRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Debe indicar un socio valido.")]
    public int SocioId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Debe indicar un plan de membresia valido.")]
    public int MembresiaId { get; set; }

    /// <summary>Si se omite, se toma la fecha de hoy.</summary>
    public DateOnly? FechaInicio { get; set; }

    /// <summary>Si se omite, se cobra el precio vigente del plan.</summary>
    [Range(0, 99999999.99, ErrorMessage = "El monto pagado debe ser mayor o igual a 0.")]
    public decimal? MontoPagado { get; set; }

    [StringLength(300, ErrorMessage = "Las notas no pueden superar los 300 caracteres.")]
    public string? Notas { get; set; }
}

/// <summary>Membresia contratada por un socio.</summary>
public class SocioMembresiaDto
{
    public int SocioMembresiaId { get; set; }

    public int SocioId { get; set; }

    public int MembresiaId { get; set; }

    public string Membresia { get; set; } = string.Empty;

    public DateOnly FechaInicio { get; set; }

    public DateOnly FechaFin { get; set; }

    public string Estado { get; set; } = string.Empty;

    public decimal MontoPagado { get; set; }

    public string? Notas { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>True si el estado es ACTIVA y hoy esta dentro del rango de fechas.</summary>
    public bool Vigente { get; set; }

    /// <summary>Dias que faltan para el vencimiento. Negativo si ya vencio.</summary>
    public int DiasRestantes { get; set; }
}

/// <summary>Cambio de estado de una contratacion. Solo ADMIN.</summary>
public class CambiarEstadoMembresiaRequest
{
    /// <summary>Valores admitidos por el CHECK de la tabla: ACTIVA, VENCIDA, PAUSADA o CANCELADA.</summary>
    [Required(ErrorMessage = "El estado es obligatorio.")]
    [RegularExpression("^(ACTIVA|VENCIDA|PAUSADA|CANCELADA)$",
        ErrorMessage = "El estado debe ser ACTIVA, VENCIDA, PAUSADA o CANCELADA.")]
    public string Estado { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "Las notas no pueden superar los 300 caracteres.")]
    public string? Notas { get; set; }
}

/// <summary>Fila devuelta por el procedimiento almacenado de membresias por vencer.</summary>
public class MembresiaPorVencerDto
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

/// <summary>Filtros del catalogo de membresias.</summary>
public class MembresiasQuery : PaginacionQuery
{
    [StringLength(100, ErrorMessage = "El texto de busqueda no puede superar los 100 caracteres.")]
    public string? Buscar { get; set; }

    public bool? Activo { get; set; }

    [Range(0, 99999999.99, ErrorMessage = "El precio minimo debe ser mayor o igual a 0.")]
    public decimal? PrecioMinimo { get; set; }

    [Range(0, 99999999.99, ErrorMessage = "El precio maximo debe ser mayor o igual a 0.")]
    public decimal? PrecioMaximo { get; set; }
}
