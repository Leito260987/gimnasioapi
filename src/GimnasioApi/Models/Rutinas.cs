using System;
using System.Collections.Generic;

namespace GimnasioApi.Models;

public partial class Rutinas
{
    public int RutinaId { get; set; }

    public int SocioId { get; set; }

    public int? EntrenadorId { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Objetivo { get; set; }

    public DateOnly FechaInicio { get; set; }

    public DateOnly? FechaFin { get; set; }

    public bool Activa { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Entrenadores? Entrenador { get; set; }

    public virtual ICollection<RutinaEjercicios> RutinaEjercicios { get; set; } = new List<RutinaEjercicios>();

    public virtual Socios Socio { get; set; } = null!;
}
