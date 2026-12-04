using System;
using System.Collections.Generic;

namespace GimnasioApi.Models;

public partial class Entrenadores
{
    public int EntrenadorId { get; set; }

    public int UserId { get; set; }

    public string? Especialidad { get; set; }

    public string? Certificaciones { get; set; }

    public DateOnly FechaIngreso { get; set; }

    public bool IsActive { get; set; }

    public virtual ICollection<Rutinas> Rutinas { get; set; } = new List<Rutinas>();

    public virtual ICollection<SocioEntrenador> SocioEntrenador { get; set; } = new List<SocioEntrenador>();

    public virtual Users User { get; set; } = null!;
}
