using GimnasioApi.Common;
using GimnasioApi.Dtos.Asistencias;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Models;
using GimnasioApi.Repositories;
using GimnasioApi.Security;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Services;

public interface IAsistenciaService
{
    Task<AsistenciaDto> RegistrarEntradaAsync(
        RegistrarEntradaRequest request,
        CancellationToken cancellationToken = default);

    Task<AsistenciaDto> RegistrarSalidaAsync(
        int asistenciaId,
        RegistrarSalidaRequest request,
        CancellationToken cancellationToken = default);

    Task<PagedResult<AsistenciaDto>> ListarAsync(
        AsistenciasQuery query,
        CancellationToken cancellationToken = default);

    Task<PagedResult<AsistenciaDto>> ListarDeSocioAsync(
        int socioId,
        AsistenciasQuery query,
        CancellationToken cancellationToken = default);

    Task<PagedResult<AsistenciaDto>> ListarMiHistorialAsync(
        AsistenciasQuery query,
        CancellationToken cancellationToken = default);

    Task<ResumenAsistenciasDto> ObtenerResumenAsync(
        int socioId,
        DateOnly? desde,
        DateOnly? hasta,
        CancellationToken cancellationToken = default);

    Task<ResumenAsistenciasDto> ObtenerMiResumenAsync(
        DateOnly? desde,
        DateOnly? hasta,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Control de asistencias. Registra la entrada y la salida del socio y aplica
/// las reglas que evitan registros inconsistentes o duplicados.
/// </summary>
public class AsistenciaService : IAsistenciaService
{
    private readonly IAsistenciaRepository _asistencias;
    private readonly ISocioRepository _socios;
    private readonly IAutorizacionRecursos _autorizacion;
    private readonly ICurrentUser _usuarioActual;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<AsistenciaService> _logger;

    public AsistenciaService(
        IAsistenciaRepository asistencias,
        ISocioRepository socios,
        IAutorizacionRecursos autorizacion,
        ICurrentUser usuarioActual,
        IUnitOfWork unitOfWork,
        ILogger<AsistenciaService> logger)
    {
        _asistencias = asistencias;
        _socios = socios;
        _autorizacion = autorizacion;
        _usuarioActual = usuarioActual;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<AsistenciaDto> RegistrarEntradaAsync(
        RegistrarEntradaRequest request,
        CancellationToken cancellationToken = default)
    {
        // Un entrenador solo puede registrar la asistencia de sus propios socios.
        await _autorizacion.AsegurarAccesoASocioAsync(request.SocioId, cancellationToken);

        var socio = await _socios.ObtenerConUsuarioAsync(request.SocioId, cancellationToken)
            ?? throw NotFoundException.For("el socio", request.SocioId);

        if (!socio.IsActive)
        {
            throw new BusinessRuleException(
                "No se puede registrar la asistencia de un socio desactivado.");
        }

        // Hora local, igual que el DEFAULT SYSDATETIME() de las demas columnas,
        // y truncada a segundos porque la columna es DATETIME2(0).
        var ahora = Fechas.Ahora;
        var entrada = Fechas.TruncarASegundos(request.FechaHoraEntrada ?? ahora);

        if (entrada > ahora.AddMinutes(5))
        {
            throw new BusinessRuleException("La fecha y hora de entrada no puede ser futura.");
        }

        var fechaEntrada = DateOnly.FromDateTime(entrada);

        // Regla de negocio: sin membresia vigente no hay acceso al gimnasio.
        if (!await _socios.TieneMembresiaVigenteAsync(request.SocioId, fechaEntrada, cancellationToken))
        {
            throw new BusinessRuleException(
                "El socio no cuenta con una membresia vigente para la fecha indicada.");
        }

        // Regla de negocio: no puede haber dos visitas abiertas a la vez.
        var abierta = await _asistencias.ObtenerAbiertaDeSocioAsync(request.SocioId, cancellationToken);

        if (abierta is not null)
        {
            throw new ConflictException(
                $"El socio ya tiene una visita en curso (asistencia {abierta.AsistenciaId}) " +
                $"iniciada el {abierta.FechaHoraEntrada:dd/MM/yyyy HH:mm}. Registre primero su salida.");
        }

        // Regla de negocio: una sola entrada por dia.
        if (await _asistencias.ExisteEnFechaAsync(request.SocioId, fechaEntrada, cancellationToken))
        {
            throw new ConflictException(
                $"El socio ya tiene una asistencia registrada el {fechaEntrada:dd/MM/yyyy}.");
        }

        var asistencia = new Asistencias
        {
            SocioId = request.SocioId,
            FechaHoraEntrada = entrada,
            Observaciones = request.Observaciones?.Trim(),
            RegistradaPorUserId = _usuarioActual.UserId
        };

        await _asistencias.AgregarAsync(asistencia, cancellationToken);
        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation(
            "Entrada registrada para el socio {SocioId} por el usuario {UserId}.",
            request.SocioId, _usuarioActual.UserId);

        return new AsistenciaDto
        {
            AsistenciaId = asistencia.AsistenciaId,
            SocioId = asistencia.SocioId,
            Socio = socio.User.UserName,
            FechaHoraEntrada = asistencia.FechaHoraEntrada,
            FechaHoraSalida = null,
            DuracionMinutos = null,
            EnCurso = true,
            Observaciones = asistencia.Observaciones,
            RegistradaPorUserId = asistencia.RegistradaPorUserId,
            RegistradaPor = _usuarioActual.UserName
        };
    }

    public async Task<AsistenciaDto> RegistrarSalidaAsync(
        int asistenciaId,
        RegistrarSalidaRequest request,
        CancellationToken cancellationToken = default)
    {
        var asistencia = await _asistencias.ObtenerConSocioAsync(asistenciaId, cancellationToken)
            ?? throw NotFoundException.For("la asistencia", asistenciaId);

        await _autorizacion.AsegurarAccesoASocioAsync(asistencia.SocioId, cancellationToken);

        if (asistencia.FechaHoraSalida is not null)
        {
            throw new ConflictException(
                $"La asistencia {asistenciaId} ya tiene registrada su salida " +
                $"el {asistencia.FechaHoraSalida:dd/MM/yyyy HH:mm}.");
        }

        var ahora = Fechas.Ahora;
        var salida = Fechas.TruncarASegundos(request.FechaHoraSalida ?? ahora);

        if (salida > ahora.AddMinutes(5))
        {
            throw new BusinessRuleException("La fecha y hora de salida no puede ser futura.");
        }

        // Coincide con el CHECK CK_Asistencias_Rango de la base de datos.
        if (salida < asistencia.FechaHoraEntrada)
        {
            throw new BusinessRuleException(
                $"La salida ({salida:dd/MM/yyyy HH:mm}) no puede ser anterior a la entrada " +
                $"({asistencia.FechaHoraEntrada:dd/MM/yyyy HH:mm}).");
        }

        asistencia.FechaHoraSalida = salida;

        if (!string.IsNullOrWhiteSpace(request.Observaciones))
        {
            asistencia.Observaciones = request.Observaciones.Trim();
        }

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation("Salida registrada para la asistencia {AsistenciaId}.", asistenciaId);

        return Mapear(asistencia, asistencia.Socio.User?.UserName);
    }

    public async Task<PagedResult<AsistenciaDto>> ListarAsync(
        AsistenciasQuery query,
        CancellationToken cancellationToken = default)
    {
        // Si se filtra por un socio concreto hay que validar el acceso a ese socio.
        if (query.SocioId.HasValue)
        {
            await _autorizacion.AsegurarAccesoASocioAsync(query.SocioId.Value, cancellationToken);
        }

        return await PaginarAsync(query, query.SocioId, cancellationToken);
    }

    public async Task<PagedResult<AsistenciaDto>> ListarDeSocioAsync(
        int socioId,
        AsistenciasQuery query,
        CancellationToken cancellationToken = default)
    {
        await _autorizacion.AsegurarAccesoASocioAsync(socioId, cancellationToken);

        return await PaginarAsync(query, socioId, cancellationToken);
    }

    public Task<PagedResult<AsistenciaDto>> ListarMiHistorialAsync(
        AsistenciasQuery query,
        CancellationToken cancellationToken = default) =>
        // Se fuerza el socio del token: el parametro SocioId del query se ignora.
        PaginarAsync(query, _usuarioActual.RequerirSocioId(), cancellationToken);

    public async Task<ResumenAsistenciasDto> ObtenerResumenAsync(
        int socioId,
        DateOnly? desde,
        DateOnly? hasta,
        CancellationToken cancellationToken = default)
    {
        await _autorizacion.AsegurarAccesoASocioAsync(socioId, cancellationToken);

        if (desde.HasValue && hasta.HasValue && desde > hasta)
        {
            throw new BusinessRuleException("La fecha inicial no puede ser posterior a la fecha final.");
        }

        var resumen = await _asistencias.ObtenerResumenAsync(socioId, desde, hasta, cancellationToken)
            ?? throw new NotFoundException(
                $"No se pudo calcular el resumen de asistencias del socio {socioId}.");

        return new ResumenAsistenciasDto
        {
            SocioId = resumen.SocioId,
            FechaInicio = resumen.FechaInicio,
            FechaFin = resumen.FechaFin,
            TotalVisitas = resumen.TotalVisitas,
            VisitasCerradas = resumen.VisitasCerradas,
            VisitasSinSalida = resumen.VisitasSinSalida,
            PromedioMinutos = resumen.PromedioMinutos,
            PrimeraVisita = resumen.PrimeraVisita,
            UltimaVisita = resumen.UltimaVisita,
            DiasDistintos = resumen.DiasDistintos
        };
    }

    public Task<ResumenAsistenciasDto> ObtenerMiResumenAsync(
        DateOnly? desde,
        DateOnly? hasta,
        CancellationToken cancellationToken = default) =>
        ObtenerResumenAsync(_usuarioActual.RequerirSocioId(), desde, hasta, cancellationToken);

    private async Task<PagedResult<AsistenciaDto>> PaginarAsync(
        AsistenciasQuery query,
        int? socioId,
        CancellationToken cancellationToken)
    {
        if (query.Desde.HasValue && query.Hasta.HasValue && query.Desde > query.Hasta)
        {
            throw new BusinessRuleException("La fecha inicial no puede ser posterior a la fecha final.");
        }

        var origen = _asistencias.QueryHistorial(socioId, query.Desde, query.Hasta, query.SoloEnCurso);

        var total = await origen.CountAsync(cancellationToken);

        var items = await origen
            .Skip(query.Skip)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<AsistenciaDto>(
            items.Select(a => Mapear(a, a.Socio.User?.UserName)).ToList(),
            total,
            query.Page,
            query.PageSize);
    }

    private static AsistenciaDto Mapear(Asistencias asistencia, string? nombreSocio) => new()
    {
        AsistenciaId = asistencia.AsistenciaId,
        SocioId = asistencia.SocioId,
        Socio = nombreSocio ?? string.Empty,
        FechaHoraEntrada = asistencia.FechaHoraEntrada,
        FechaHoraSalida = asistencia.FechaHoraSalida,
        DuracionMinutos = asistencia.FechaHoraSalida is null
            ? null
            : (int)(asistencia.FechaHoraSalida.Value - asistencia.FechaHoraEntrada).TotalMinutes,
        EnCurso = asistencia.FechaHoraSalida is null,
        Observaciones = asistencia.Observaciones,
        RegistradaPorUserId = asistencia.RegistradaPorUserId,
        RegistradaPor = asistencia.RegistradaPorUser?.UserName
    };
}
