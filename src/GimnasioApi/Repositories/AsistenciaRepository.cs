using GimnasioApi.Data;
using GimnasioApi.Models;
using GimnasioApi.Models.Resultados;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Repositories;

public interface IAsistenciaRepository : IRepositoryBase<Asistencias>
{
    /// <summary>
    /// Asistencia del socio que todavia no tiene hora de salida registrada.
    /// Sirve para impedir dos entradas abiertas a la vez y para cerrar la visita.
    /// </summary>
    Task<Asistencias?> ObtenerAbiertaDeSocioAsync(int socioId, CancellationToken cancellationToken = default);

    /// <summary>Indica si el socio ya registro una entrada en la fecha indicada.</summary>
    Task<bool> ExisteEnFechaAsync(
        int socioId,
        DateOnly fecha,
        CancellationToken cancellationToken = default);

    Task<Asistencias?> ObtenerConSocioAsync(int asistenciaId, CancellationToken cancellationToken = default);

    /// <summary>Consulta base del historial con los filtros opcionales aplicados.</summary>
    IQueryable<Asistencias> QueryHistorial(
        int? socioId = null,
        DateOnly? desde = null,
        DateOnly? hasta = null,
        bool? soloAbiertas = null);

    /// <summary>Ejecuta el procedimiento almacenado dbo.usp_ResumenAsistenciasPorSocio.</summary>
    Task<ResumenAsistenciasResult?> ObtenerResumenAsync(
        int socioId,
        DateOnly? desde,
        DateOnly? hasta,
        CancellationToken cancellationToken = default);
}

public class AsistenciaRepository : RepositoryBase<Asistencias>, IAsistenciaRepository
{
    public AsistenciaRepository(GimnasioDbContext context) : base(context)
    {
    }

    public async Task<Asistencias?> ObtenerAbiertaDeSocioAsync(
        int socioId,
        CancellationToken cancellationToken = default) =>
        await Set
            .Where(a => a.SocioId == socioId && a.FechaHoraSalida == null)
            .OrderByDescending(a => a.FechaHoraEntrada)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> ExisteEnFechaAsync(
        int socioId,
        DateOnly fecha,
        CancellationToken cancellationToken = default)
    {
        var inicio = fecha.ToDateTime(TimeOnly.MinValue);
        var fin = inicio.AddDays(1);

        // Se compara por rango en lugar de usar CONVERT(date, ...) para que
        // SQL Server pueda aprovechar el indice IX_Asistencias_Socio_Fecha.
        return await Set.AsNoTracking()
            .AnyAsync(
                a => a.SocioId == socioId
                     && a.FechaHoraEntrada >= inicio
                     && a.FechaHoraEntrada < fin,
                cancellationToken);
    }

    public async Task<Asistencias?> ObtenerConSocioAsync(
        int asistenciaId,
        CancellationToken cancellationToken = default) =>
        await Set
            .Include(a => a.Socio).ThenInclude(s => s.User)
            .Include(a => a.RegistradaPorUser)
            .FirstOrDefaultAsync(a => a.AsistenciaId == asistenciaId, cancellationToken);

    public IQueryable<Asistencias> QueryHistorial(
        int? socioId = null,
        DateOnly? desde = null,
        DateOnly? hasta = null,
        bool? soloAbiertas = null)
    {
        var query = Set.AsNoTracking()
            .Include(a => a.Socio).ThenInclude(s => s.User)
            .Include(a => a.RegistradaPorUser)
            .AsQueryable();

        if (socioId.HasValue)
        {
            query = query.Where(a => a.SocioId == socioId.Value);
        }

        if (desde.HasValue)
        {
            var inicio = desde.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.FechaHoraEntrada >= inicio);
        }

        if (hasta.HasValue)
        {
            var fin = hasta.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.FechaHoraEntrada < fin);
        }

        if (soloAbiertas == true)
        {
            query = query.Where(a => a.FechaHoraSalida == null);
        }

        return query.OrderByDescending(a => a.FechaHoraEntrada);
    }

    public async Task<ResumenAsistenciasResult?> ObtenerResumenAsync(
        int socioId,
        DateOnly? desde,
        DateOnly? hasta,
        CancellationToken cancellationToken = default)
    {
        // Los nulos se envian como DBNull para que el procedimiento aplique sus
        // valores por defecto (ultimos 30 dias).
        var inicio = desde.HasValue ? (object)desde.Value.ToString("yyyy-MM-dd") : DBNull.Value;
        var fin = hasta.HasValue ? (object)hasta.Value.ToString("yyyy-MM-dd") : DBNull.Value;

        var filas = await Context.ResumenAsistencias
            .FromSqlInterpolated(
                $"EXEC dbo.usp_ResumenAsistenciasPorSocio @SocioId = {socioId}, @FechaInicio = {inicio}, @FechaFin = {fin}")
            .ToListAsync(cancellationToken);

        return filas.FirstOrDefault();
    }
}
