using GimnasioApi.Data;
using GimnasioApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Repositories;

public interface IEntrenadorRepository : IRepositoryBase<Entrenadores>
{
    Task<Entrenadores?> ObtenerConUsuarioAsync(int entrenadorId, CancellationToken cancellationToken = default);

    Task<Entrenadores?> ObtenerPorUserIdAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>Numero de socios con asignacion activa, para los listados.</summary>
    Task<Dictionary<int, int>> ContarSociosAsignadosAsync(
        IReadOnlyCollection<int> entrenadorIds,
        CancellationToken cancellationToken = default);

    /// <summary>Recupera la asignacion socio-entrenador, exista o no activa.</summary>
    Task<SocioEntrenador?> ObtenerAsignacionAsync(
        int socioId,
        int entrenadorId,
        CancellationToken cancellationToken = default);

    Task AgregarAsignacionAsync(SocioEntrenador asignacion, CancellationToken cancellationToken = default);
}

public class EntrenadorRepository : RepositoryBase<Entrenadores>, IEntrenadorRepository
{
    public EntrenadorRepository(GimnasioDbContext context) : base(context)
    {
    }

    public async Task<Entrenadores?> ObtenerConUsuarioAsync(
        int entrenadorId,
        CancellationToken cancellationToken = default) =>
        await Set
            .AsNoTracking()
            .Include(e => e.User)
            .FirstOrDefaultAsync(e => e.EntrenadorId == entrenadorId, cancellationToken);

    public async Task<Entrenadores?> ObtenerPorUserIdAsync(
        int userId,
        CancellationToken cancellationToken = default) =>
        await Set
            .AsNoTracking()
            .Include(e => e.User)
            .FirstOrDefaultAsync(e => e.UserId == userId, cancellationToken);

    public async Task<Dictionary<int, int>> ContarSociosAsignadosAsync(
        IReadOnlyCollection<int> entrenadorIds,
        CancellationToken cancellationToken = default)
    {
        if (entrenadorIds.Count == 0)
        {
            return new Dictionary<int, int>();
        }

        // Una sola consulta agrupada evita el problema N+1 al armar el listado.
        return await Context.SocioEntrenador
            .AsNoTracking()
            .Where(se => entrenadorIds.Contains(se.EntrenadorId) && se.Activo)
            .GroupBy(se => se.EntrenadorId)
            .Select(g => new { EntrenadorId = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.EntrenadorId, x => x.Total, cancellationToken);
    }

    public async Task<SocioEntrenador?> ObtenerAsignacionAsync(
        int socioId,
        int entrenadorId,
        CancellationToken cancellationToken = default) =>
        await Context.SocioEntrenador
            .FirstOrDefaultAsync(
                se => se.SocioId == socioId && se.EntrenadorId == entrenadorId,
                cancellationToken);

    public async Task AgregarAsignacionAsync(
        SocioEntrenador asignacion,
        CancellationToken cancellationToken = default) =>
        await Context.SocioEntrenador.AddAsync(asignacion, cancellationToken);
}
