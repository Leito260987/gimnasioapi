using GimnasioApi.Data;
using GimnasioApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Repositories;

public interface ISocioRepository : IRepositoryBase<Socios>
{
    /// <summary>Socio con su cuenta de usuario, para listados y detalle.</summary>
    Task<Socios?> ObtenerConUsuarioAsync(int socioId, CancellationToken cancellationToken = default);

    /// <summary>Socio con usuario, entrenadores asignados y membresias.</summary>
    Task<Socios?> ObtenerDetalleCompletoAsync(int socioId, CancellationToken cancellationToken = default);

    Task<Socios?> ObtenerPorUserIdAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>Indica si el socio esta asignado al entrenador con asignacion activa.</summary>
    Task<bool> EstaAsignadoAEntrenadorAsync(
        int socioId,
        int entrenadorId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Indica si el socio tiene una membresia vigente en la fecha indicada.
    /// Se usa como regla previa al registro de asistencias.
    /// </summary>
    Task<bool> TieneMembresiaVigenteAsync(
        int socioId,
        DateOnly fecha,
        CancellationToken cancellationToken = default);

    /// <summary>Consulta base de los socios asignados a un entrenador.</summary>
    IQueryable<Socios> QueryAsignadosAEntrenador(int entrenadorId);
}

public class SocioRepository : RepositoryBase<Socios>, ISocioRepository
{
    public SocioRepository(GimnasioDbContext context) : base(context)
    {
    }

    public async Task<Socios?> ObtenerConUsuarioAsync(
        int socioId,
        CancellationToken cancellationToken = default) =>
        await Set
            .AsNoTracking()
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.SocioId == socioId, cancellationToken);

    public async Task<Socios?> ObtenerDetalleCompletoAsync(
        int socioId,
        CancellationToken cancellationToken = default) =>
        await Set
            .AsNoTracking()
            .Include(s => s.User)
            .Include(s => s.SocioEntrenador.Where(se => se.Activo))
                .ThenInclude(se => se.Entrenador)
                .ThenInclude(e => e.User)
            .Include(s => s.SocioMembresia)
                .ThenInclude(sm => sm.Membresia)
            .FirstOrDefaultAsync(s => s.SocioId == socioId, cancellationToken);

    public async Task<Socios?> ObtenerPorUserIdAsync(
        int userId,
        CancellationToken cancellationToken = default) =>
        await Set
            .AsNoTracking()
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);

    public async Task<bool> EstaAsignadoAEntrenadorAsync(
        int socioId,
        int entrenadorId,
        CancellationToken cancellationToken = default) =>
        await Context.SocioEntrenador
            .AsNoTracking()
            .AnyAsync(
                se => se.SocioId == socioId && se.EntrenadorId == entrenadorId && se.Activo,
                cancellationToken);

    public async Task<bool> TieneMembresiaVigenteAsync(
        int socioId,
        DateOnly fecha,
        CancellationToken cancellationToken = default) =>
        await Context.SocioMembresia
            .AsNoTracking()
            .AnyAsync(
                sm => sm.SocioId == socioId
                      && sm.Estado == "ACTIVA"
                      && sm.FechaInicio <= fecha
                      && sm.FechaFin >= fecha,
                cancellationToken);

    public IQueryable<Socios> QueryAsignadosAEntrenador(int entrenadorId) =>
        Set.AsNoTracking()
            .Include(s => s.User)
            .Where(s => s.SocioEntrenador.Any(se => se.EntrenadorId == entrenadorId && se.Activo));
}
