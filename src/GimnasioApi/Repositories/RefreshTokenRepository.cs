using GimnasioApi.Common;
using GimnasioApi.Data;
using GimnasioApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Repositories;

public interface IRefreshTokenRepository : IRepositoryBase<RefreshTokens>
{
    /// <summary>
    /// Busca el token por su hash. Nunca se guarda el valor en claro, asi que
    /// la busqueda siempre se hace por el hash calculado en el servidor.
    /// </summary>
    Task<RefreshTokens?> ObtenerPorHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    /// <summary>Tokens vigentes de un usuario (ni revocados ni expirados).</summary>
    Task<List<RefreshTokens>> ObtenerVigentesDeUsuarioAsync(
        int userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Borra los tokens ya expirados hace mas de los dias indicados.
    /// Mantiene la tabla acotada sin perder la traza reciente.
    /// </summary>
    Task<int> EliminarExpiradosAsync(int diasRetencion, CancellationToken cancellationToken = default);
}

public class RefreshTokenRepository : RepositoryBase<RefreshTokens>, IRefreshTokenRepository
{
    public RefreshTokenRepository(GimnasioDbContext context) : base(context)
    {
    }

    public async Task<RefreshTokens?> ObtenerPorHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default) =>
        await Set
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);

    public async Task<List<RefreshTokens>> ObtenerVigentesDeUsuarioAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var ahora = Fechas.AhoraUtc;

        return await Set
            .Where(rt => rt.UserId == userId
                         && rt.RevokedAt == null
                         && rt.ExpiresAt > ahora)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> EliminarExpiradosAsync(
        int diasRetencion,
        CancellationToken cancellationToken = default)
    {
        var limite = Fechas.AhoraUtc.AddDays(-diasRetencion);

        // ExecuteDeleteAsync genera un unico DELETE ... WHERE en SQL Server,
        // sin traer las filas al cliente (operacion DML directa).
        return await Set
            .Where(rt => rt.ExpiresAt < limite)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
