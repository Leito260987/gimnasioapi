using GimnasioApi.Common;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Dtos.Ejercicios;
using GimnasioApi.Models;
using GimnasioApi.Repositories;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Services;

public interface IEjercicioService
{
    Task<PagedResult<EjercicioDto>> ListarAsync(
        EjerciciosQuery query,
        CancellationToken cancellationToken = default);

    Task<EjercicioDto> ObtenerAsync(int ejercicioId, CancellationToken cancellationToken = default);

    Task<EjercicioDto> CrearAsync(CrearEjercicioRequest request, CancellationToken cancellationToken = default);

    Task<EjercicioDto> ActualizarAsync(
        int ejercicioId,
        ActualizarEjercicioRequest request,
        CancellationToken cancellationToken = default);

    Task DesactivarAsync(int ejercicioId, CancellationToken cancellationToken = default);
}

/// <summary>Catalogo de ejercicios con el que se arman las rutinas.</summary>
public class EjercicioService : IEjercicioService
{
    private readonly IEjercicioRepository _ejercicios;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<EjercicioService> _logger;

    public EjercicioService(
        IEjercicioRepository ejercicios,
        IUnitOfWork unitOfWork,
        ILogger<EjercicioService> logger)
    {
        _ejercicios = ejercicios;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<PagedResult<EjercicioDto>> ListarAsync(
        EjerciciosQuery query,
        CancellationToken cancellationToken = default)
    {
        var origen = _ejercicios.Query();

        if (!string.IsNullOrWhiteSpace(query.Buscar))
        {
            var texto = query.Buscar.Trim();
            origen = origen.Where(e =>
                e.Nombre.Contains(texto) ||
                (e.Descripcion != null && e.Descripcion.Contains(texto)));
        }

        if (!string.IsNullOrWhiteSpace(query.GrupoMuscular))
        {
            var grupo = query.GrupoMuscular.Trim();
            origen = origen.Where(e => e.GrupoMuscular != null && e.GrupoMuscular.Contains(grupo));
        }

        if (query.Activo.HasValue)
        {
            origen = origen.Where(e => e.IsActive == query.Activo.Value);
        }

        var total = await origen.CountAsync(cancellationToken);

        var items = await origen
            .OrderBy(e => e.GrupoMuscular)
            .ThenBy(e => e.Nombre)
            .Skip(query.Skip)
            .Take(query.PageSize)
            .Select(e => new EjercicioDto
            {
                EjercicioId = e.EjercicioId,
                Nombre = e.Nombre,
                Descripcion = e.Descripcion,
                GrupoMuscular = e.GrupoMuscular,
                IsActive = e.IsActive
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<EjercicioDto>(items, total, query.Page, query.PageSize);
    }

    public async Task<EjercicioDto> ObtenerAsync(
        int ejercicioId,
        CancellationToken cancellationToken = default)
    {
        var ejercicio = await _ejercicios.ObtenerPorIdAsync(ejercicioId)
            ?? throw NotFoundException.For("el ejercicio", ejercicioId);

        return Mapear(ejercicio);
    }

    public async Task<EjercicioDto> CrearAsync(
        CrearEjercicioRequest request,
        CancellationToken cancellationToken = default)
    {
        if (await _ejercicios.ExisteNombreAsync(request.Nombre, null, cancellationToken))
        {
            throw new ConflictException($"Ya existe un ejercicio con el nombre '{request.Nombre.Trim()}'.");
        }

        var ejercicio = new Ejercicios
        {
            Nombre = request.Nombre.Trim(),
            Descripcion = request.Descripcion?.Trim(),
            GrupoMuscular = request.GrupoMuscular?.Trim(),
            IsActive = true
        };

        await _ejercicios.AgregarAsync(ejercicio, cancellationToken);
        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation("Se creo el ejercicio {EjercicioId}.", ejercicio.EjercicioId);

        return Mapear(ejercicio);
    }

    public async Task<EjercicioDto> ActualizarAsync(
        int ejercicioId,
        ActualizarEjercicioRequest request,
        CancellationToken cancellationToken = default)
    {
        var ejercicio = await _ejercicios.ObtenerPorIdAsync(ejercicioId)
            ?? throw NotFoundException.For("el ejercicio", ejercicioId);

        if (await _ejercicios.ExisteNombreAsync(request.Nombre, ejercicioId, cancellationToken))
        {
            throw new ConflictException($"Ya existe otro ejercicio con el nombre '{request.Nombre.Trim()}'.");
        }

        ejercicio.Nombre = request.Nombre.Trim();
        ejercicio.Descripcion = request.Descripcion?.Trim();
        ejercicio.GrupoMuscular = request.GrupoMuscular?.Trim();
        ejercicio.IsActive = request.IsActive;

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation("Se actualizo el ejercicio {EjercicioId}.", ejercicioId);

        return Mapear(ejercicio);
    }

    public async Task DesactivarAsync(int ejercicioId, CancellationToken cancellationToken = default)
    {
        var ejercicio = await _ejercicios.ObtenerPorIdAsync(ejercicioId)
            ?? throw NotFoundException.For("el ejercicio", ejercicioId);

        if (!ejercicio.IsActive)
        {
            throw new ConflictException("El ejercicio ya se encuentra desactivado.");
        }

        // Si ya forma parte de alguna rutina se desactiva en lugar de borrarse,
        // para no perder el historial de entrenamientos.
        var enUso = await _ejercicios.EstaEnAlgunaRutinaAsync(ejercicioId, cancellationToken);

        ejercicio.IsActive = false;

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation(
            "Se desactivo el ejercicio {EjercicioId} (en uso en rutinas: {EnUso}).", ejercicioId, enUso);
    }

    private static EjercicioDto Mapear(Ejercicios ejercicio) => new()
    {
        EjercicioId = ejercicio.EjercicioId,
        Nombre = ejercicio.Nombre,
        Descripcion = ejercicio.Descripcion,
        GrupoMuscular = ejercicio.GrupoMuscular,
        IsActive = ejercicio.IsActive
    };
}
