using System.ComponentModel.DataAnnotations;
using GimnasioApi.Dtos.Common;

namespace GimnasioApi.Dtos.Ejercicios;

/// <summary>Alta de un ejercicio en el catalogo dbo.Ejercicios. Solo ADMIN.</summary>
public class CrearEjercicioRequest
{
    [Required(ErrorMessage = "El nombre del ejercicio es obligatorio.")]
    [StringLength(120, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 120 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(400, ErrorMessage = "La descripcion no puede superar los 400 caracteres.")]
    public string? Descripcion { get; set; }

    [StringLength(60, ErrorMessage = "El grupo muscular no puede superar los 60 caracteres.")]
    public string? GrupoMuscular { get; set; }
}

/// <summary>Actualizacion de un ejercicio del catalogo. Solo ADMIN.</summary>
public class ActualizarEjercicioRequest
{
    [Required(ErrorMessage = "El nombre del ejercicio es obligatorio.")]
    [StringLength(120, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 120 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(400, ErrorMessage = "La descripcion no puede superar los 400 caracteres.")]
    public string? Descripcion { get; set; }

    [StringLength(60, ErrorMessage = "El grupo muscular no puede superar los 60 caracteres.")]
    public string? GrupoMuscular { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>Ejercicio devuelto por la API.</summary>
public class EjercicioDto
{
    public int EjercicioId { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public string? Descripcion { get; set; }

    public string? GrupoMuscular { get; set; }

    public bool IsActive { get; set; }
}

/// <summary>Filtros del catalogo de ejercicios.</summary>
public class EjerciciosQuery : PaginacionQuery
{
    [StringLength(120, ErrorMessage = "El texto de busqueda no puede superar los 120 caracteres.")]
    public string? Buscar { get; set; }

    [StringLength(60, ErrorMessage = "El grupo muscular no puede superar los 60 caracteres.")]
    public string? GrupoMuscular { get; set; }

    public bool? Activo { get; set; }
}
