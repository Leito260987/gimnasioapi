using System.Linq.Expressions;

namespace GimnasioApi.Repositories;

/// <summary>
/// Operaciones comunes a todos los repositorios. Los metodos de escritura solo
/// preparan los cambios en el contexto; es el <see cref="IUnitOfWork"/> quien
/// los confirma, de modo que un servicio puede agrupar varias operaciones de
/// distintos repositorios en una sola transaccion.
/// </summary>
public interface IRepositoryBase<T> where T : class
{
    /// <summary>Consulta base sin seguimiento, para componer filtros con LINQ.</summary>
    IQueryable<T> Query();

    /// <summary>Consulta con seguimiento, para entidades que se van a modificar.</summary>
    IQueryable<T> QueryTracked();

    /// <summary>Busca por clave primaria (admite claves compuestas).</summary>
    Task<T?> ObtenerPorIdAsync(params object[] claves);

    Task<IReadOnlyList<T>> ListarAsync(CancellationToken cancellationToken = default);

    Task<bool> ExisteAsync(Expression<Func<T, bool>> predicado, CancellationToken cancellationToken = default);

    Task<int> ContarAsync(Expression<Func<T, bool>> predicado, CancellationToken cancellationToken = default);

    Task AgregarAsync(T entidad, CancellationToken cancellationToken = default);

    void Actualizar(T entidad);

    void Eliminar(T entidad);
}
