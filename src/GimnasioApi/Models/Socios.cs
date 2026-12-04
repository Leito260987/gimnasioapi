using System;
using System.Collections.Generic;

namespace GimnasioApi.Models;

public partial class Socios
{
    public int SocioId { get; set; }

    public int UserId { get; set; }

    public DateOnly? FechaNacimiento { get; set; }

    public string? Genero { get; set; }

    public decimal? AlturaCm { get; set; }

    public decimal? PesoKg { get; set; }

    public string? EmergenciaNombre { get; set; }

    public string? EmergenciaTelefono { get; set; }

    public DateOnly FechaRegistro { get; set; }

    public bool IsActive { get; set; }

    public virtual ICollection<Asistencias> Asistencias { get; set; } = new List<Asistencias>();

    public virtual ICollection<Rutinas> Rutinas { get; set; } = new List<Rutinas>();

    public virtual ICollection<SocioEntrenador> SocioEntrenador { get; set; } = new List<SocioEntrenador>();

    public virtual ICollection<SocioMembresia> SocioMembresia { get; set; } = new List<SocioMembresia>();

    public virtual Users User { get; set; } = null!;
}
