using System.ComponentModel.DataAnnotations;
using GimnasioApi.Dtos.Common;

namespace GimnasioApi.Dtos.Rutinas;

/// <summary>
/// Alta de un plan de entrenamiento con su detalle de ejercicios.
/// La cabecera y el detalle se insertan dentro de una misma transaccion.
/// </summary>
public class CrearRutinaRequest : IValidatableObject
{
    [Range(1, int.MaxValue, ErrorMessage = "Debe indicar un socio valido.")]
    public int SocioId { get; set; }

    /// <summary>
    /// Entrenador responsable. Si lo crea un ENTRENADOR se fuerza su propio
    /// identificador; un ADMIN puede indicar cualquiera o dejarlo vacio.
    /// </summary>
    public int? EntrenadorId { get; set; }

    [Required(ErrorMessage = "El nombre de la rutina es obligatorio.")]
    [StringLength(120, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 120 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "El objetivo no puede superar los 300 caracteres.")]
    public string? Objetivo { get; set; }

    /// <summary>Si se omite, se usa la fecha de hoy.</summary>
    public DateOnly? FechaInicio { get; set; }

    public DateOnly? FechaFin { get; set; }

    /// <summary>
    /// Ejercicios del plan. Puede enviarse vacio y completarse despues con
    /// POST /api/rutinas/{id}/ejercicios.
    /// </summary>
    public List<RutinaEjercicioRequest> Ejercicios { get; set; } = new();

    /// <summary>Validaciones que dependen de varios campos a la vez.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FechaFin.HasValue && FechaInicio.HasValue && FechaFin.Value < FechaInicio.Value)
        {
            yield return new ValidationResult(
                "La fecha de fin no puede ser anterior a la fecha de inicio.",
                new[] { nameof(FechaFin) });
        }

        var idsRepetidos = Ejercicios
            .GroupBy(e => e.EjercicioId)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (idsRepetidos.Count > 0)
        {
            yield return new ValidationResult(
                $"La rutina no puede repetir el mismo ejercicio. Repetidos: {string.Join(", ", idsRepetidos)}.",
                new[] { nameof(Ejercicios) });
        }

        var ordenesRepetidos = Ejercicios
            .GroupBy(e => e.Orden)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (ordenesRepetidos.Count > 0)
        {
            yield return new ValidationResult(
                $"Dos ejercicios no pueden compartir el mismo orden. Repetidos: {string.Join(", ", ordenesRepetidos)}.",
                new[] { nameof(Ejercicios) });
        }
    }
}

/// <summary>
/// Linea de detalle de una rutina. Los rangos replican los CHECK de
/// dbo.RutinaEjercicios.
/// </summary>
public class RutinaEjercicioRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Debe indicar un ejercicio valido.")]
    public int EjercicioId { get; set; }

    [Range(1, 1000, ErrorMessage = "El orden debe ser mayor que 0.")]
    public int Orden { get; set; }

    [Range(1, 100, ErrorMessage = "Las series deben ser mayores que 0.")]
    public int? Series { get; set; }

    [Range(1, 1000, ErrorMessage = "Las repeticiones deben ser mayores que 0.")]
    public int? Repeticiones { get; set; }

    [Range(0, 9999.99, ErrorMessage = "El peso objetivo debe ser mayor o igual a 0.")]
    public decimal? PesoObjetivoKg { get; set; }

    [Range(0, 86400, ErrorMessage = "La duracion en segundos debe ser mayor o igual a 0.")]
    public int? DuracionSegundos { get; set; }

    [Range(0, 3600, ErrorMessage = "El descanso en segundos debe ser mayor o igual a 0.")]
    public int? DescansoSegundos { get; set; }

    [StringLength(250, ErrorMessage = "Las notas no pueden superar los 250 caracteres.")]
    public string? Notas { get; set; }
}

/// <summary>Actualizacion de la cabecera de una rutina.</summary>
public class ActualizarRutinaRequest
{
    [Required(ErrorMessage = "El nombre de la rutina es obligatorio.")]
    [StringLength(120, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 120 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(300, ErrorMessage = "El objetivo no puede superar los 300 caracteres.")]
    public string? Objetivo { get; set; }

    /// <summary>
    /// La coherencia contra FechaInicio se valida en el servicio, porque esa
    /// fecha vive en la entidad y no se puede modificar desde aqui.
    /// </summary>
    public DateOnly? FechaFin { get; set; }

    public bool Activa { get; set; } = true;
}

/// <summary>Plan de entrenamiento con su detalle completo.</summary>
public class RutinaDto
{
    public int RutinaId { get; set; }

    public int SocioId { get; set; }

    public string Socio { get; set; } = string.Empty;

    public int? EntrenadorId { get; set; }

    public string? Entrenador { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public string? Objetivo { get; set; }

    public DateOnly FechaInicio { get; set; }

    public DateOnly? FechaFin { get; set; }

    public bool Activa { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<RutinaEjercicioDto> Ejercicios { get; set; } = new();
}

/// <summary>Linea de detalle devuelta por la API.</summary>
public class RutinaEjercicioDto
{
    public int EjercicioId { get; set; }

    public string Ejercicio { get; set; } = string.Empty;

    public string? GrupoMuscular { get; set; }

    public int Orden { get; set; }

    public int? Series { get; set; }

    public int? Repeticiones { get; set; }

    public decimal? PesoObjetivoKg { get; set; }

    public int? DuracionSegundos { get; set; }

    public int? DescansoSegundos { get; set; }

    public string? Notas { get; set; }
}

/// <summary>Fila de los listados de rutinas.</summary>
public class RutinaListItemDto
{
    public int RutinaId { get; set; }

    public int SocioId { get; set; }

    public string Socio { get; set; } = string.Empty;

    public string? Entrenador { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public string? Objetivo { get; set; }

    public DateOnly FechaInicio { get; set; }

    public DateOnly? FechaFin { get; set; }

    public bool Activa { get; set; }

    public int TotalEjercicios { get; set; }
}

/// <summary>Filtros del listado de rutinas.</summary>
public class RutinasQuery : PaginacionQuery
{
    public bool? Activa { get; set; }
}
