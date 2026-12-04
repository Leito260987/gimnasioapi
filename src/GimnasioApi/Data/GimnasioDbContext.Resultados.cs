using GimnasioApi.Models.Resultados;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Data;

/// <summary>
/// Parte escrita a mano del contexto generado con Scaffold-DbContext.
///
/// El scaffolding solo mapea tablas y vistas, no procedimientos almacenados.
/// Aqui se registran como entidades sin clave los tipos que devuelven los
/// procedimientos, de modo que se puedan consultar con FromSqlInterpolated.
///
/// Al estar en un archivo aparte, volver a ejecutar Scaffold-DbContext con
/// --force no borra esta configuracion.
/// </summary>
public partial class GimnasioDbContext
{
    /// <summary>Resultado de dbo.usp_MembresiasPorVencer.</summary>
    public virtual DbSet<MembresiaPorVencerResult> MembresiasPorVencer { get; set; } = null!;

    /// <summary>Resultado de dbo.usp_ResumenAsistenciasPorSocio.</summary>
    public virtual DbSet<ResumenAsistenciasResult> ResumenAsistencias { get; set; } = null!;

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        // ToView(null) indica que no existe una tabla ni vista detras: estas
        // entidades solo se obtienen ejecutando los procedimientos almacenados.
        modelBuilder.Entity<MembresiaPorVencerResult>(entity =>
        {
            entity.HasNoKey().ToView(null);
            entity.Property(e => e.MontoPagado).HasColumnType("decimal(10, 2)");
        });

        modelBuilder.Entity<ResumenAsistenciasResult>(entity =>
        {
            entity.HasNoKey().ToView(null);
            entity.Property(e => e.PromedioMinutos).HasColumnType("decimal(10, 2)");
        });
    }
}
