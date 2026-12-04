using System;
using System.Collections.Generic;

namespace GimnasioApi.Models;

public partial class Ejercicios
{
    public int EjercicioId { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public string? GrupoMuscular { get; set; }

    public bool IsActive { get; set; }

    public virtual ICollection<RutinaEjercicios> RutinaEjercicios { get; set; } = new List<RutinaEjercicios>();
}
