using GimnasioApi.Data;
using GimnasioApi.Models;
using GimnasioApi.Models.Resultados;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Repositories;

public interface IMembresiaRepository : IRepositoryBase<Membresias>
{
    Task<bool> ExisteNombreAsync(
        string nombre,
        int? excluirMembresiaId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Indica si el plan ya fue contratado por algun socio.</summary>
    Task<bool> TieneContratacionesAsync(int membresiaId, CancellationToken cancellationToken = default);

    /// <summary>Historial de membresias de un socio, de la mas reciente a la mas antigua.</summary>
    IQueryable<SocioMembresia> QueryMembresiasDeSocio(int socioId);

    Task<SocioMembresia?> ObtenerContratacionAsync(
        int socioMembresiaId,
        CancellationToken cancellationToken = default);

    /// <summary>Contrataciones en estado ACTIVA de un socio (con seguimiento, para actualizarlas).</summary>
    Task<List<SocioMembresia>> ObtenerActivasDeSocioAsync(
        int socioId,
        CancellationToken cancellationToken = default);

    Task AgregarContratacionAsync(SocioMembresia contratacion, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ejecuta el procedimiento almacenado dbo.usp_MembresiasPorVencer.
    /// </summary>
    Task<List<MembresiaPorVencerResult>> ObtenerPorVencerAsync(
        int diasAnticipacion,
        CancellationToken cancellationToken = default);

    /// <summary>Consulta la vista dbo.vSocioUltimaMembresia creada en el script del docente.</summary>
    Task<VSocioUltimaMembresia?> ObtenerUltimaMembresiaAsync(
        int socioId,
        CancellationToken cancellationToken = default);
}

public class MembresiaRepository : RepositoryBase<Membresias>, IMembresiaRepository
{
    public MembresiaRepository(GimnasioDbContext context) : base(context)
    {
    }

    public async Task<bool> ExisteNombreAsync(
        string nombre,
        int? excluirMembresiaId = null,
        CancellationToken cancellationToken = default)
    {
        var limpio = nombre.Trim();
        return await Set.AsNoTracking()
            .AnyAsync(
                m => m.Nombre == limpio
                     && (excluirMembresiaId == null || m.MembresiaId != excluirMembresiaId),
                cancellationToken);
    }

    public async Task<bool> TieneContratacionesAsync(
        int membresiaId,
        CancellationToken cancellationToken = default) =>
        await Context.SocioMembresia
            .AsNoTracking()
            .AnyAsync(sm => sm.MembresiaId == membresiaId, cancellationToken);

    public IQueryable<SocioMembresia> QueryMembresiasDeSocio(int socioId) =>
        Context.SocioMembresia
            .AsNoTracking()
            .Include(sm => sm.Membresia)
            .Where(sm => sm.SocioId == socioId)
            .OrderByDescending(sm => sm.FechaFin)
            .ThenByDescending(sm => sm.SocioMembresiaId);

    public async Task<SocioMembresia?> ObtenerContratacionAsync(
        int socioMembresiaId,
        CancellationToken cancellationToken = default) =>
        await Context.SocioMembresia
            .Include(sm => sm.Membresia)
            .FirstOrDefaultAsync(sm => sm.SocioMembresiaId == socioMembresiaId, cancellationToken);

    public async Task<List<SocioMembresia>> ObtenerActivasDeSocioAsync(
        int socioId,
        CancellationToken cancellationToken = default) =>
        await Context.SocioMembresia
            .Where(sm => sm.SocioId == socioId && sm.Estado == "ACTIVA")
            .ToListAsync(cancellationToken);

    public async Task AgregarContratacionAsync(
        SocioMembresia contratacion,
        CancellationToken cancellationToken = default) =>
        await Context.SocioMembresia.AddAsync(contratacion, cancellationToken);

    public async Task<List<MembresiaPorVencerResult>> ObtenerPorVencerAsync(
        int diasAnticipacion,
        CancellationToken cancellationToken = default) =>
        // FromSqlInterpolated parametriza el valor, no lo concatena: no hay
        // riesgo de inyeccion de SQL.
        await Context.MembresiasPorVencer
            .FromSqlInterpolated($"EXEC dbo.usp_MembresiasPorVencer @DiasAnticipacion = {diasAnticipacion}")
            .ToListAsync(cancellationToken);

    public async Task<VSocioUltimaMembresia?> ObtenerUltimaMembresiaAsync(
        int socioId,
        CancellationToken cancellationToken = default) =>
        await Context.VSocioUltimaMembresia
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.SocioId == socioId, cancellationToken);
}
