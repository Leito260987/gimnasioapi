using System;
using System.Collections.Generic;

namespace GimnasioApi.Models;

public partial class Membresias
{
    public int MembresiaId { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public int DuracionDias { get; set; }

    public decimal Precio { get; set; }

    public bool EsRenovable { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<SocioMembresia> SocioMembresia { get; set; } = new List<SocioMembresia>();
}
