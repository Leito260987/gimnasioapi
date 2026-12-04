using GimnasioApi.Data;
using GimnasioApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Repositories;

public interface IEjercicioRepository : IRepositoryBase<Ejercicios>
{
    Task<bool> ExisteNombreAsync(
        string nombre,
        int? excluirEjercicioId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Indica si el ejercicio esta incluido en alguna rutina.</summary>
    Task<bool> EstaEnAlgunaRutinaAsync(int ejercicioId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Identificadores que existen y estan activos, de entre los indicados.
    /// Permite validar de una sola vez todos los ejercicios de una rutina.
    /// </summary>
    Task<List<int>> ObtenerIdsActivosAsync(
        IReadOnlyCollection<int> ejercicioIds,
        CancellationToken cancellationToken = default);
}

public class EjercicioRepository : RepositoryBase<Ejercicios>, IEjercicioRepository
{
    public EjercicioRepository(GimnasioDbContext context) : base(context)
    {
    }

    public async Task<bool> ExisteNombreAsync(
        string nombre,
        int? excluirEjercicioId = null,
        CancellationToken cancellationToken = default)
    {
        var limpio = nombre.Trim();
        return await Set.AsNoTracking()
            .AnyAsync(
                e => e.Nombre == limpio
                     && (excluirEjercicioId == null || e.EjercicioId != excluirEjercicioId),
                cancellationToken);
    }

    public async Task<bool> EstaEnAlgunaRutinaAsync(
        int ejercicioId,
        CancellationToken cancellationToken = default) =>
        await Context.RutinaEjercicios
            .AsNoTracking()
            .AnyAsync(re => re.EjercicioId == ejercicioId, cancellationToken);

    public async Task<List<int>> ObtenerIdsActivosAsync(
        IReadOnlyCollection<int> ejercicioIds,
        CancellationToken cancellationToken = default)
    {
        if (ejercicioIds.Count == 0)
        {
            return new List<int>();
        }

        return await Set.AsNoTracking()
            .Where(e => ejercicioIds.Contains(e.EjercicioId) && e.IsActive)
            .Select(e => e.EjercicioId)
            .ToListAsync(cancellationToken);
    }
}
