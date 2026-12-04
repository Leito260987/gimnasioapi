using System.Linq.Expressions;
using GimnasioApi.Data;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Repositories;

/// <summary>
/// Implementacion generica del repositorio sobre Entity Framework Core.
/// Los repositorios concretos heredan de aqui y añaden sus consultas propias.
/// </summary>
public class RepositoryBase<T> : IRepositoryBase<T> where T : class
{
    protected readonly GimnasioDbContext Context;
    protected readonly DbSet<T> Set;

    public RepositoryBase(GimnasioDbContext context)
    {
        Context = context;
        Set = context.Set<T>();
    }

    // Las lecturas usan AsNoTracking por defecto: la mayoria de endpoints solo
    // proyectan a DTOs y no necesitan el seguimiento de cambios.
    public IQueryable<T> Query() => Set.AsNoTracking();

    public IQueryable<T> QueryTracked() => Set.AsQueryable();

    public async Task<T?> ObtenerPorIdAsync(params object[] claves) =>
        await Set.FindAsync(claves);

    public async Task<IReadOnlyList<T>> ListarAsync(CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().ToListAsync(cancellationToken);

    public async Task<bool> ExisteAsync(
        Expression<Func<T, bool>> predicado,
        CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().AnyAsync(predicado, cancellationToken);

    public async Task<int> ContarAsync(
        Expression<Func<T, bool>> predicado,
        CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().CountAsync(predicado, cancellationToken);

    public async Task AgregarAsync(T entidad, CancellationToken cancellationToken = default) =>
        await Set.AddAsync(entidad, cancellationToken);

    public void Actualizar(T entidad) => Set.Update(entidad);

    public void Eliminar(T entidad) => Set.Remove(entidad);
}
