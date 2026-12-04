using GimnasioApi.Data;
using GimnasioApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Repositories;

public interface IUserRepository : IRepositoryBase<Users>
{
    /// <summary>
    /// Busca la cuenta por nombre de usuario o por correo, comparando contra
    /// las columnas normalizadas para que el login no distinga mayusculas.
    /// La entidad vuelve con seguimiento porque el login actualiza LastLoginAt.
    /// </summary>
    Task<Users?> ObtenerParaLoginAsync(string usuarioOEmail, CancellationToken cancellationToken = default);

    /// <summary>Carga el usuario con sus roles y sus perfiles de socio/entrenador.</summary>
    Task<Users?> ObtenerConPerfilesAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Igual que <see cref="ObtenerConPerfilesAsync"/> pero con seguimiento, para
    /// volver a emitir tokens al refrescar la sesion.
    /// </summary>
    Task<Users?> ObtenerParaTokenAsync(int userId, CancellationToken cancellationToken = default);

    Task<bool> ExisteUserNameAsync(string userName, CancellationToken cancellationToken = default);

    Task<bool> ExisteEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Nombres de los roles asignados a un usuario.</summary>
    Task<List<string>> ObtenerRolesAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>Busca un rol activo por su nombre normalizado.</summary>
    Task<Roles?> ObtenerRolPorNombreAsync(string nombre, CancellationToken cancellationToken = default);
}

public class UserRepository : RepositoryBase<Users>, IUserRepository
{
    public UserRepository(GimnasioDbContext context) : base(context)
    {
    }

    public async Task<Users?> ObtenerParaLoginAsync(
        string usuarioOEmail,
        CancellationToken cancellationToken = default)
    {
        var normalizado = usuarioOEmail.Trim().ToUpperInvariant();

        return await Set
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Include(u => u.Socios)
            .Include(u => u.Entrenadores)
            .FirstOrDefaultAsync(
                u => u.NormalizedUserName == normalizado || u.NormalizedEmail == normalizado,
                cancellationToken);
    }

    public async Task<Users?> ObtenerConPerfilesAsync(
        int userId,
        CancellationToken cancellationToken = default) =>
        await Set
            .AsNoTracking()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Include(u => u.Socios)
            .Include(u => u.Entrenadores)
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken);

    public async Task<Users?> ObtenerParaTokenAsync(
        int userId,
        CancellationToken cancellationToken = default) =>
        await Set
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Include(u => u.Socios)
            .Include(u => u.Entrenadores)
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken);

    public async Task<bool> ExisteUserNameAsync(
        string userName,
        CancellationToken cancellationToken = default)
    {
        var normalizado = userName.Trim().ToUpperInvariant();
        return await Set.AsNoTracking()
            .AnyAsync(u => u.NormalizedUserName == normalizado, cancellationToken);
    }

    public async Task<bool> ExisteEmailAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        var normalizado = email.Trim().ToUpperInvariant();
        return await Set.AsNoTracking()
            .AnyAsync(u => u.NormalizedEmail == normalizado, cancellationToken);
    }

    public async Task<List<string>> ObtenerRolesAsync(
        int userId,
        CancellationToken cancellationToken = default) =>
        await Context.UserRoles
            .AsNoTracking()
            .Where(ur => ur.UserId == userId && ur.Role.IsActive)
            .Select(ur => ur.Role.Name)
            .ToListAsync(cancellationToken);

    public async Task<Roles?> ObtenerRolPorNombreAsync(
        string nombre,
        CancellationToken cancellationToken = default)
    {
        var normalizado = nombre.Trim().ToUpperInvariant();
        return await Context.Roles
            .FirstOrDefaultAsync(r => r.NormalizedName == normalizado && r.IsActive, cancellationToken);
    }
}
