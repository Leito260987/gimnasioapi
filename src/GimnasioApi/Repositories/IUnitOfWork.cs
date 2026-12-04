using GimnasioApi.Data;
using Microsoft.EntityFrameworkCore.Storage;

namespace GimnasioApi.Repositories;

/// <summary>
/// Confirma los cambios acumulados por los repositorios y permite agrupar
/// varias operaciones en una unica transaccion de base de datos.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Confirma en la base de datos los cambios pendientes.</summary>
    Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default);

    /// <summary>Abre una transaccion explicita.</summary>
    Task<IDbContextTransaction> IniciarTransaccionAsync(CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public class UnitOfWork : IUnitOfWork
{
    private readonly GimnasioDbContext _context;

    public UnitOfWork(GimnasioDbContext context) => _context = context;

    public Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default) =>
        _context.SaveChangesAsync(cancellationToken);

    public Task<IDbContextTransaction> IniciarTransaccionAsync(CancellationToken cancellationToken = default) =>
        _context.Database.BeginTransactionAsync(cancellationToken);
}
