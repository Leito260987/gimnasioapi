using GimnasioApi.Common;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Dtos.Rutinas;
using GimnasioApi.Models;
using GimnasioApi.Repositories;
using GimnasioApi.Security;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Services;

public interface IRutinaService
{
    Task<RutinaDto> CrearAsync(CrearRutinaRequest request, CancellationToken cancellationToken = default);

    Task<RutinaDto> ObtenerAsync(int rutinaId, CancellationToken cancellationToken = default);

    Task<PagedResult<RutinaListItemDto>> ListarDeSocioAsync(
        int socioId,
        RutinasQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Plan de entrenamiento vigente del socio autenticado.</summary>
    Task<RutinaDto> ObtenerMiPlanAsync(CancellationToken cancellationToken = default);

    Task<PagedResult<RutinaListItemDto>> ListarMisRutinasComoEntrenadorAsync(
        RutinasQuery query,
        CancellationToken cancellationToken = default);

    Task<RutinaDto> ActualizarAsync(
        int rutinaId,
        ActualizarRutinaRequest request,
        CancellationToken cancellationToken = default);

    Task<RutinaDto> AgregarEjercicioAsync(
        int rutinaId,
        RutinaEjercicioRequest request,
        CancellationToken cancellationToken = default);

    Task<RutinaDto> QuitarEjercicioAsync(
        int rutinaId,
        int ejercicioId,
        CancellationToken cancellationToken = default);

    Task DesactivarAsync(int rutinaId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Planes de entrenamiento. Un ADMIN puede operar sobre cualquier rutina; un
/// ENTRENADOR solo sobre las de los socios que tiene asignados; un SOCIO solo
/// puede consultar su propio plan.
/// </summary>
public class RutinaService : IRutinaService
{
    private readonly IRutinaRepository _rutinas;
    private readonly ISocioRepository _socios;
    private readonly IEntrenadorRepository _entrenadores;
    private readonly IEjercicioRepository _ejercicios;
    private readonly IAutorizacionRecursos _autorizacion;
    private readonly ICurrentUser _usuarioActual;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<RutinaService> _logger;

    public RutinaService(
        IRutinaRepository rutinas,
        ISocioRepository socios,
        IEntrenadorRepository entrenadores,
        IEjercicioRepository ejercicios,
        IAutorizacionRecursos autorizacion,
        ICurrentUser usuarioActual,
        IUnitOfWork unitOfWork,
        ILogger<RutinaService> logger)
    {
        _rutinas = rutinas;
        _socios = socios;
        _entrenadores = entrenadores;
        _ejercicios = ejercicios;
        _autorizacion = autorizacion;
        _usuarioActual = usuarioActual;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<RutinaDto> CrearAsync(
        CrearRutinaRequest request,
        CancellationToken cancellationToken = default)
    {
        await _autorizacion.AsegurarAccesoASocioAsync(request.SocioId, cancellationToken);

        var socio = await _socios.ObtenerPorIdAsync(request.SocioId)
            ?? throw NotFoundException.For("el socio", request.SocioId);

        if (!socio.IsActive)
        {
            throw new BusinessRuleException("No se puede crear una rutina para un socio desactivado.");
        }

        // Un entrenador siempre queda como responsable de las rutinas que crea.
        var entrenadorId = _usuarioActual.EsEntrenador && !_usuarioActual.EsAdmin
            ? _usuarioActual.RequerirEntrenadorId()
            : request.EntrenadorId;

        if (entrenadorId.HasValue)
        {
            var entrenador = await _entrenadores.ObtenerPorIdAsync(entrenadorId.Value)
                ?? throw NotFoundException.For("el entrenador", entrenadorId.Value);

            if (!entrenador.IsActive)
            {
                throw new BusinessRuleException("El entrenador indicado esta desactivado.");
            }
        }

        await ValidarEjerciciosAsync(request.Ejercicios.Select(e => e.EjercicioId).ToList(), cancellationToken);

        var inicio = request.FechaInicio ?? Fechas.Hoy;

        if (request.FechaFin.HasValue && request.FechaFin.Value < inicio)
        {
            throw new BusinessRuleException("La fecha de fin no puede ser anterior a la fecha de inicio.");
        }

        // La cabecera y su detalle se insertan dentro de una misma transaccion.
        await using var transaccion = await _unitOfWork.IniciarTransaccionAsync(cancellationToken);

        var rutina = new Rutinas
        {
            SocioId = request.SocioId,
            EntrenadorId = entrenadorId,
            Nombre = request.Nombre.Trim(),
            Objetivo = request.Objetivo?.Trim(),
            FechaInicio = inicio,
            FechaFin = request.FechaFin,
            Activa = true,
            CreatedAt = Fechas.Ahora
        };

        foreach (var detalle in request.Ejercicios.OrderBy(e => e.Orden))
        {
            rutina.RutinaEjercicios.Add(new RutinaEjercicios
            {
                EjercicioId = detalle.EjercicioId,
                Orden = detalle.Orden,
                Series = detalle.Series,
                Repeticiones = detalle.Repeticiones,
                PesoObjetivoKg = detalle.PesoObjetivoKg,
                DuracionSegundos = detalle.DuracionSegundos,
                DescansoSegundos = detalle.DescansoSegundos,
                Notas = detalle.Notas?.Trim()
            });
        }

        // Solo puede haber un plan activo por socio: los anteriores se cierran.
        var activasPrevias = await _rutinas.QueryTracked()
            .Where(r => r.SocioId == request.SocioId && r.Activa)
            .ToListAsync(cancellationToken);

        foreach (var previa in activasPrevias)
        {
            previa.Activa = false;
            previa.FechaFin ??= inicio;
        }

        await _rutinas.AgregarAsync(rutina, cancellationToken);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Se creo la rutina {RutinaId} para el socio {SocioId} con {Total} ejercicios.",
            rutina.RutinaId, request.SocioId, request.Ejercicios.Count);

        return await ObtenerDetalleObligatorioAsync(rutina.RutinaId, cancellationToken);
    }

    public async Task<RutinaDto> ObtenerAsync(int rutinaId, CancellationToken cancellationToken = default)
    {
        var rutina = await _rutinas.ObtenerDetalleAsync(rutinaId, cancellationToken)
            ?? throw NotFoundException.For("la rutina", rutinaId);

        await _autorizacion.AsegurarAccesoASocioAsync(rutina.SocioId, cancellationToken);

        return Mapear(rutina);
    }

    public async Task<PagedResult<RutinaListItemDto>> ListarDeSocioAsync(
        int socioId,
        RutinasQuery query,
        CancellationToken cancellationToken = default)
    {
        await _autorizacion.AsegurarAccesoASocioAsync(socioId, cancellationToken);

        var origen = _rutinas.QueryDeSocio(socioId, query.Activa);

        return await PaginarListadoAsync(origen, query, cancellationToken);
    }

    public async Task<RutinaDto> ObtenerMiPlanAsync(CancellationToken cancellationToken = default)
    {
        var socioId = _usuarioActual.RequerirSocioId();

        var rutina = await _rutinas.ObtenerActivaDeSocioAsync(socioId, cancellationToken)
            ?? throw new NotFoundException("Todavia no tiene un plan de entrenamiento activo asignado.");

        return Mapear(rutina);
    }

    public Task<PagedResult<RutinaListItemDto>> ListarMisRutinasComoEntrenadorAsync(
        RutinasQuery query,
        CancellationToken cancellationToken = default)
    {
        var entrenadorId = _usuarioActual.RequerirEntrenadorId();
        var origen = _rutinas.QueryDeEntrenador(entrenadorId, query.Activa);

        return PaginarListadoAsync(origen, query, cancellationToken);
    }

    public async Task<RutinaDto> ActualizarAsync(
        int rutinaId,
        ActualizarRutinaRequest request,
        CancellationToken cancellationToken = default)
    {
        var rutina = await _rutinas.ObtenerParaEditarAsync(rutinaId, cancellationToken)
            ?? throw NotFoundException.For("la rutina", rutinaId);

        await AsegurarPuedeEditarAsync(rutina, cancellationToken);

        if (request.FechaFin.HasValue && request.FechaFin.Value < rutina.FechaInicio)
        {
            throw new BusinessRuleException(
                $"La fecha de fin no puede ser anterior a la fecha de inicio ({rutina.FechaInicio:dd/MM/yyyy}).");
        }

        rutina.Nombre = request.Nombre.Trim();
        rutina.Objetivo = request.Objetivo?.Trim();
        rutina.FechaFin = request.FechaFin;
        rutina.Activa = request.Activa;

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation("Se actualizo la rutina {RutinaId}.", rutinaId);

        return await ObtenerDetalleObligatorioAsync(rutinaId, cancellationToken);
    }

    public async Task<RutinaDto> AgregarEjercicioAsync(
        int rutinaId,
        RutinaEjercicioRequest request,
        CancellationToken cancellationToken = default)
    {
        var rutina = await _rutinas.ObtenerParaEditarAsync(rutinaId, cancellationToken)
            ?? throw NotFoundException.For("la rutina", rutinaId);

        await AsegurarPuedeEditarAsync(rutina, cancellationToken);

        // La clave primaria de RutinaEjercicios es (RutinaId, EjercicioId).
        if (rutina.RutinaEjercicios.Any(re => re.EjercicioId == request.EjercicioId))
        {
            throw new ConflictException("El ejercicio ya forma parte de esta rutina.");
        }

        if (rutina.RutinaEjercicios.Any(re => re.Orden == request.Orden))
        {
            throw new ConflictException($"Ya existe un ejercicio con el orden {request.Orden} en esta rutina.");
        }

        await ValidarEjerciciosAsync(new[] { request.EjercicioId }, cancellationToken);

        await _rutinas.AgregarDetalleAsync(new RutinaEjercicios
        {
            RutinaId = rutinaId,
            EjercicioId = request.EjercicioId,
            Orden = request.Orden,
            Series = request.Series,
            Repeticiones = request.Repeticiones,
            PesoObjetivoKg = request.PesoObjetivoKg,
            DuracionSegundos = request.DuracionSegundos,
            DescansoSegundos = request.DescansoSegundos,
            Notas = request.Notas?.Trim()
        }, cancellationToken);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation(
            "Se agrego el ejercicio {EjercicioId} a la rutina {RutinaId}.", request.EjercicioId, rutinaId);

        return await ObtenerDetalleObligatorioAsync(rutinaId, cancellationToken);
    }

    public async Task<RutinaDto> QuitarEjercicioAsync(
        int rutinaId,
        int ejercicioId,
        CancellationToken cancellationToken = default)
    {
        var rutina = await _rutinas.ObtenerParaEditarAsync(rutinaId, cancellationToken)
            ?? throw NotFoundException.For("la rutina", rutinaId);

        await AsegurarPuedeEditarAsync(rutina, cancellationToken);

        var detalle = await _rutinas.ObtenerDetalleEjercicioAsync(rutinaId, ejercicioId, cancellationToken)
            ?? throw new NotFoundException(
                $"El ejercicio {ejercicioId} no forma parte de la rutina {rutinaId}.");

        _rutinas.EliminarDetalle(detalle);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation(
            "Se quito el ejercicio {EjercicioId} de la rutina {RutinaId}.", ejercicioId, rutinaId);

        return await ObtenerDetalleObligatorioAsync(rutinaId, cancellationToken);
    }

    public async Task DesactivarAsync(int rutinaId, CancellationToken cancellationToken = default)
    {
        var rutina = await _rutinas.ObtenerParaEditarAsync(rutinaId, cancellationToken)
            ?? throw NotFoundException.For("la rutina", rutinaId);

        await AsegurarPuedeEditarAsync(rutina, cancellationToken);

        if (!rutina.Activa)
        {
            throw new ConflictException("La rutina ya se encuentra desactivada.");
        }

        rutina.Activa = false;
        rutina.FechaFin ??= Fechas.Hoy;

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation("Se desactivo la rutina {RutinaId}.", rutinaId);
    }

    /// <summary>
    /// Un socio nunca puede modificar una rutina, solo consultarla. La edicion
    /// queda para ADMIN y para el entrenador que tenga asignado al socio.
    /// </summary>
    private async Task AsegurarPuedeEditarAsync(Rutinas rutina, CancellationToken cancellationToken)
    {
        if (_usuarioActual.EsAdmin)
        {
            return;
        }

        if (_usuarioActual.EsEntrenador)
        {
            await _autorizacion.AsegurarAccesoASocioAsync(rutina.SocioId, cancellationToken);
            return;
        }

        throw new ForbiddenException("Solo un administrador o un entrenador pueden modificar los planes de entrenamiento.");
    }

    /// <summary>Comprueba que todos los ejercicios existan y esten activos.</summary>
    private async Task ValidarEjerciciosAsync(
        IReadOnlyCollection<int> ejercicioIds,
        CancellationToken cancellationToken)
    {
        if (ejercicioIds.Count == 0)
        {
            return;
        }

        var validos = await _ejercicios.ObtenerIdsActivosAsync(ejercicioIds, cancellationToken);
        var invalidos = ejercicioIds.Except(validos).ToList();

        if (invalidos.Count > 0)
        {
            throw new BusinessRuleException(
                $"Los siguientes ejercicios no existen o estan desactivados: {string.Join(", ", invalidos)}.");
        }
    }

    private async Task<RutinaDto> ObtenerDetalleObligatorioAsync(
        int rutinaId,
        CancellationToken cancellationToken)
    {
        var rutina = await _rutinas.ObtenerDetalleAsync(rutinaId, cancellationToken)
            ?? throw NotFoundException.For("la rutina", rutinaId);

        return Mapear(rutina);
    }

    private static async Task<PagedResult<RutinaListItemDto>> PaginarListadoAsync(
        IQueryable<Rutinas> origen,
        RutinasQuery query,
        CancellationToken cancellationToken)
    {
        var total = await origen.CountAsync(cancellationToken);

        var items = await origen
            .Skip(query.Skip)
            .Take(query.PageSize)
            .Select(r => new RutinaListItemDto
            {
                RutinaId = r.RutinaId,
                SocioId = r.SocioId,
                Socio = r.Socio.User.UserName,
                Entrenador = r.Entrenador != null ? r.Entrenador.User.UserName : null,
                Nombre = r.Nombre,
                Objetivo = r.Objetivo,
                FechaInicio = r.FechaInicio,
                FechaFin = r.FechaFin,
                Activa = r.Activa,
                TotalEjercicios = r.RutinaEjercicios.Count
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<RutinaListItemDto>(items, total, query.Page, query.PageSize);
    }

    private static RutinaDto Mapear(Rutinas rutina) => new()
    {
        RutinaId = rutina.RutinaId,
        SocioId = rutina.SocioId,
        Socio = rutina.Socio.User.UserName,
        EntrenadorId = rutina.EntrenadorId,
        Entrenador = rutina.Entrenador?.User.UserName,
        Nombre = rutina.Nombre,
        Objetivo = rutina.Objetivo,
        FechaInicio = rutina.FechaInicio,
        FechaFin = rutina.FechaFin,
        Activa = rutina.Activa,
        CreatedAt = rutina.CreatedAt,
        Ejercicios = rutina.RutinaEjercicios
            .OrderBy(re => re.Orden)
            .Select(re => new RutinaEjercicioDto
            {
                EjercicioId = re.EjercicioId,
                Ejercicio = re.Ejercicio.Nombre,
                GrupoMuscular = re.Ejercicio.GrupoMuscular,
                Orden = re.Orden,
                Series = re.Series,
                Repeticiones = re.Repeticiones,
                PesoObjetivoKg = re.PesoObjetivoKg,
                DuracionSegundos = re.DuracionSegundos,
                DescansoSegundos = re.DescansoSegundos,
                Notas = re.Notas
            })
            .ToList()
    };
}
