using System.ComponentModel.DataAnnotations;
using GimnasioApi.Dtos.Common;

namespace GimnasioApi.Dtos.Socios;

/// <summary>
/// Alta de un socio. Crea la cuenta en dbo.Users, le asigna el rol SOCIO y
/// crea su perfil en dbo.Socios dentro de una sola transaccion.
/// Las longitudes replican las de la base de datos del docente.
/// </summary>
public class CrearSocioRequest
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

    public DateOnly? FechaNacimiento { get; set; }

    [RegularExpression("^[MFO]$", ErrorMessage = "El genero debe ser M, F u O.")]
    public string? Genero { get; set; }

    [Range(0, 300, ErrorMessage = "La altura en centimetros debe estar entre 0 y 300.")]
    public decimal? AlturaCm { get; set; }

    [Range(0, 500, ErrorMessage = "El peso en kilogramos debe estar entre 0 y 500.")]
    public decimal? PesoKg { get; set; }

    [StringLength(120, ErrorMessage = "El nombre del contacto de emergencia no puede superar los 120 caracteres.")]
    public string? EmergenciaNombre { get; set; }

    [StringLength(25, ErrorMessage = "El telefono de emergencia no puede superar los 25 caracteres.")]
    public string? EmergenciaTelefono { get; set; }

    /// <summary>
    /// Plan a contratar al momento del alta. Es opcional: si se indica, se crea
    /// tambien la membresia inicial dentro de la misma transaccion.
    /// </summary>
    public int? MembresiaId { get; set; }
}

/// <summary>Actualizacion de los datos del perfil de socio.</summary>
public class ActualizarSocioRequest
{
    [StringLength(25, ErrorMessage = "El telefono no puede superar los 25 caracteres.")]
    [Phone(ErrorMessage = "El telefono no tiene un formato valido.")]
    public string? PhoneNumber { get; set; }

    public DateOnly? FechaNacimiento { get; set; }

    [RegularExpression("^[MFO]$", ErrorMessage = "El genero debe ser M, F u O.")]
    public string? Genero { get; set; }

    [Range(0, 300, ErrorMessage = "La altura en centimetros debe estar entre 0 y 300.")]
    public decimal? AlturaCm { get; set; }

    [Range(0, 500, ErrorMessage = "El peso en kilogramos debe estar entre 0 y 500.")]
    public decimal? PesoKg { get; set; }

    [StringLength(120, ErrorMessage = "El nombre del contacto de emergencia no puede superar los 120 caracteres.")]
    public string? EmergenciaNombre { get; set; }

    [StringLength(25, ErrorMessage = "El telefono de emergencia no puede superar los 25 caracteres.")]
    public string? EmergenciaTelefono { get; set; }
}

/// <summary>Fila de los listados de socios.</summary>
public class SocioListItemDto
{
    public int SocioId { get; set; }

    public int UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public DateOnly FechaRegistro { get; set; }

    public bool IsActive { get; set; }

    /// <summary>Estado de la membresia vigente, si la tiene.</summary>
    public string? EstadoMembresia { get; set; }

    public string? MembresiaVigente { get; set; }

    public DateOnly? MembresiaVenceEl { get; set; }
}

/// <summary>Detalle de un socio con sus relaciones.</summary>
public class SocioDetalleDto
{
    public int SocioId { get; set; }

    public int UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public DateOnly? FechaNacimiento { get; set; }

    public int? Edad { get; set; }

    public string? Genero { get; set; }

    public decimal? AlturaCm { get; set; }

    public decimal? PesoKg { get; set; }

    /// <summary>Indice de masa corporal, calculado si hay talla y peso.</summary>
    public decimal? Imc { get; set; }

    public string? EmergenciaNombre { get; set; }

    public string? EmergenciaTelefono { get; set; }

    public DateOnly FechaRegistro { get; set; }

    public bool IsActive { get; set; }

    public List<EntrenadorAsignadoDto> Entrenadores { get; set; } = new();

    public List<MembresiaResumenDto> Membresias { get; set; } = new();
}

/// <summary>Entrenador con asignacion activa sobre el socio.</summary>
public class EntrenadorAsignadoDto
{
    public int EntrenadorId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string? Especialidad { get; set; }

    public DateOnly FechaAsignacion { get; set; }
}

/// <summary>Membresia contratada por el socio, en forma resumida.</summary>
public class MembresiaResumenDto
{
    public int SocioMembresiaId { get; set; }

    public int MembresiaId { get; set; }

    public string Membresia { get; set; } = string.Empty;

    public DateOnly FechaInicio { get; set; }

    public DateOnly FechaFin { get; set; }

    public string Estado { get; set; } = string.Empty;

    public decimal MontoPagado { get; set; }

    /// <summary>Indica si hoy esta dentro del rango de vigencia y en estado ACTIVA.</summary>
    public bool Vigente { get; set; }
}

/// <summary>Filtros del listado de socios.</summary>
public class SociosQuery : PaginacionQuery
{
    /// <summary>Texto libre que se busca en el usuario o el correo.</summary>
    [StringLength(100, ErrorMessage = "El texto de busqueda no puede superar los 100 caracteres.")]
    public string? Buscar { get; set; }

    /// <summary>Filtra por socios activos o inactivos. Si se omite, devuelve todos.</summary>
    public bool? Activo { get; set; }

    /// <summary>Si es true, devuelve solo socios con membresia vigente hoy.</summary>
    public bool? ConMembresiaVigente { get; set; }
}
