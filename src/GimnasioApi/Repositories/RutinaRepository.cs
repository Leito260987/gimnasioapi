using GimnasioApi.Data;
using GimnasioApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Repositories;

public interface IRutinaRepository : IRepositoryBase<Rutinas>
{
    /// <summary>Rutina con socio, entrenador y sus ejercicios ordenados.</summary>
    Task<Rutinas?> ObtenerDetalleAsync(int rutinaId, CancellationToken cancellationToken = default);

    /// <summary>Rutina con seguimiento y sus ejercicios, para modificarla.</summary>
    Task<Rutinas?> ObtenerParaEditarAsync(int rutinaId, CancellationToken cancellationToken = default);

    /// <summary>Plan activo del socio. Es el que consulta el propio socio.</summary>
    Task<Rutinas?> ObtenerActivaDeSocioAsync(int socioId, CancellationToken cancellationToken = default);

    IQueryable<Rutinas> QueryDeSocio(int socioId, bool? soloActivas = null);

    /// <summary>Rutinas creadas por un entrenador.</summary>
    IQueryable<Rutinas> QueryDeEntrenador(int entrenadorId, bool? soloActivas = null);

    Task AgregarDetalleAsync(RutinaEjercicios detalle, CancellationToken cancellationToken = default);

    Task<RutinaEjercicios?> ObtenerDetalleEjercicioAsync(
        int rutinaId,
        int ejercicioId,
        CancellationToken cancellationToken = default);

    void EliminarDetalle(RutinaEjercicios detalle);
}

public class RutinaRepository : RepositoryBase<Rutinas>, IRutinaRepository
{
    public RutinaRepository(GimnasioDbContext context) : base(context)
    {
    }

    public async Task<Rutinas?> ObtenerDetalleAsync(
        int rutinaId,
        CancellationToken cancellationToken = default) =>
        await Set
            .AsNoTracking()
            .Include(r => r.Socio).ThenInclude(s => s.User)
            .Include(r => r.Entrenador).ThenInclude(e => e!.User)
            .Include(r => r.RutinaEjercicios.OrderBy(re => re.Orden))
                .ThenInclude(re => re.Ejercicio)
            .FirstOrDefaultAsync(r => r.RutinaId == rutinaId, cancellationToken);

    public async Task<Rutinas?> ObtenerParaEditarAsync(
        int rutinaId,
        CancellationToken cancellationToken = default) =>
        await Set
            .Include(r => r.RutinaEjercicios)
            .FirstOrDefaultAsync(r => r.RutinaId == rutinaId, cancellationToken);

    public async Task<Rutinas?> ObtenerActivaDeSocioAsync(
        int socioId,
        CancellationToken cancellationToken = default) =>
        await Set
            .AsNoTracking()
            .Include(r => r.Socio).ThenInclude(s => s.User)
            .Include(r => r.Entrenador).ThenInclude(e => e!.User)
            .Include(r => r.RutinaEjercicios.OrderBy(re => re.Orden))
                .ThenInclude(re => re.Ejercicio)
            .Where(r => r.SocioId == socioId && r.Activa)
            .OrderByDescending(r => r.FechaInicio)
            .ThenByDescending(r => r.RutinaId)
            .FirstOrDefaultAsync(cancellationToken);

    public IQueryable<Rutinas> QueryDeSocio(int socioId, bool? soloActivas = null)
    {
        var query = Set.AsNoTracking()
            .Include(r => r.Entrenador).ThenInclude(e => e!.User)
            .Where(r => r.SocioId == socioId);

        if (soloActivas.HasValue)
        {
            query = query.Where(r => r.Activa == soloActivas.Value);
        }

        return query
            .OrderByDescending(r => r.Activa)
            .ThenByDescending(r => r.FechaInicio);
    }

    public IQueryable<Rutinas> QueryDeEntrenador(int entrenadorId, bool? soloActivas = null)
    {
        var query = Set.AsNoTracking()
            .Include(r => r.Socio).ThenInclude(s => s.User)
            .Where(r => r.EntrenadorId == entrenadorId);

        if (soloActivas.HasValue)
        {
            query = query.Where(r => r.Activa == soloActivas.Value);
        }

        return query
            .OrderByDescending(r => r.Activa)
            .ThenByDescending(r => r.FechaInicio);
    }

    public async Task AgregarDetalleAsync(
        RutinaEjercicios detalle,
        CancellationToken cancellationToken = default) =>
        await Context.RutinaEjercicios.AddAsync(detalle, cancellationToken);

    public async Task<RutinaEjercicios?> ObtenerDetalleEjercicioAsync(
        int rutinaId,
        int ejercicioId,
        CancellationToken cancellationToken = default) =>
        await Context.RutinaEjercicios
            .FirstOrDefaultAsync(
                re => re.RutinaId == rutinaId && re.EjercicioId == ejercicioId,
                cancellationToken);

    public void EliminarDetalle(RutinaEjercicios detalle) =>
        Context.RutinaEjercicios.Remove(detalle);
}
