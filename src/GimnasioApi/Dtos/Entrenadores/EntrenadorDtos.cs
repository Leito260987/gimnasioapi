using System.ComponentModel.DataAnnotations;
using GimnasioApi.Dtos.Common;

namespace GimnasioApi.Dtos.Entrenadores;

/// <summary>
/// Alta de un entrenador. Solo ADMIN puede ejecutarla. Crea la cuenta en
/// dbo.Users, le asigna el rol ENTRENADOR y crea el perfil en
/// dbo.Entrenadores, todo dentro de una misma transaccion.
/// </summary>
public class CrearEntrenadorRequest
{
    [Required(ErrorMessage = "El nombre de usuario es obligatorio.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "El nombre de usuario debe tener entre 3 y 100 caracteres.")]
    [RegularExpression(@"^[a-zA-Z0-9._-]+$",
        ErrorMessage = "El nombre de usuario solo admite letras, numeros, punto, guion y guion bajo.")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo electronico es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo electronico no tiene un formato valido.")]
    [StringLength(256, ErrorMessage = "El correo electronico no puede superar los 256 caracteres.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener al menos 8 caracteres.")]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$",
        ErrorMessage = "La contraseña debe incluir al menos una minuscula, una mayuscula y un numero.")]
    public string Password { get; set; } = string.Empty;

    [StringLength(25, ErrorMessage = "El telefono no puede superar los 25 caracteres.")]
    [Phone(ErrorMessage = "El telefono no tiene un formato valido.")]
    public string? PhoneNumber { get; set; }

    [StringLength(120, ErrorMessage = "La especialidad no puede superar los 120 caracteres.")]
    public string? Especialidad { get; set; }

    [StringLength(250, ErrorMessage = "Las certificaciones no pueden superar los 250 caracteres.")]
    public string? Certificaciones { get; set; }

    /// <summary>Si se omite, la base de datos usa la fecha actual.</summary>
    public DateOnly? FechaIngreso { get; set; }
}

/// <summary>Actualizacion de los datos profesionales del entrenador.</summary>
public class ActualizarEntrenadorRequest
{
    [StringLength(25, ErrorMessage = "El telefono no puede superar los 25 caracteres.")]
    [Phone(ErrorMessage = "El telefono no tiene un formato valido.")]
    public string? PhoneNumber { get; set; }

    [StringLength(120, ErrorMessage = "La especialidad no puede superar los 120 caracteres.")]
    public string? Especialidad { get; set; }

    [StringLength(250, ErrorMessage = "Las certificaciones no pueden superar los 250 caracteres.")]
    public string? Certificaciones { get; set; }
}

/// <summary>Datos de un entrenador devueltos por la API.</summary>
public class EntrenadorDto
{
    public int EntrenadorId { get; set; }

    public int UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public string? Especialidad { get; set; }

    public string? Certificaciones { get; set; }

    public DateOnly FechaIngreso { get; set; }

    public bool IsActive { get; set; }

    /// <summary>Cantidad de socios con asignacion activa.</summary>
    public int SociosAsignados { get; set; }
}

/// <summary>Filtros del listado de entrenadores.</summary>
public class EntrenadoresQuery : PaginacionQuery
{
    [StringLength(100, ErrorMessage = "El texto de busqueda no puede superar los 100 caracteres.")]
    public string? Buscar { get; set; }

    [StringLength(120, ErrorMessage = "La especialidad no puede superar los 120 caracteres.")]
    public string? Especialidad { get; set; }

    public bool? Activo { get; set; }
}
