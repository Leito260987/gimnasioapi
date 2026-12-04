using System;
using System.Collections.Generic;

namespace GimnasioApi.Models;

public partial class SocioEntrenador
{
    public int SocioId { get; set; }

    public int EntrenadorId { get; set; }

    public DateOnly FechaAsignacion { get; set; }

    public bool Activo { get; set; }

    public virtual Entrenadores Entrenador { get; set; } = null!;

    public virtual Socios Socio { get; set; } = null!;
}
