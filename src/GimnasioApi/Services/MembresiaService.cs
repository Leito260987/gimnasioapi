using GimnasioApi.Common;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Dtos.Membresias;
using GimnasioApi.Models;
using GimnasioApi.Repositories;
using GimnasioApi.Security;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Services;

public interface IMembresiaService
{
    Task<PagedResult<MembresiaDto>> ListarCatalogoAsync(
        MembresiasQuery query,
        CancellationToken cancellationToken = default);

    Task<MembresiaDto> ObtenerAsync(int membresiaId, CancellationToken cancellationToken = default);

    Task<MembresiaDto> CrearAsync(CrearMembresiaRequest request, CancellationToken cancellationToken = default);

    Task<MembresiaDto> ActualizarAsync(
        int membresiaId,
        ActualizarMembresiaRequest request,
        CancellationToken cancellationToken = default);

    Task DesactivarAsync(int membresiaId, CancellationToken cancellationToken = default);

    /// <summary>Contrata un plan para un socio y vence las membresias activas previas.</summary>
    Task<SocioMembresiaDto> AsignarASocioAsync(
        AsignarMembresiaRequest request,
        CancellationToken cancellationToken = default);

    Task<PagedResult<SocioMembresiaDto>> ListarDeSocioAsync(
        int socioId,
        PaginacionQuery query,
        CancellationToken cancellationToken = default);

    Task<PagedResult<SocioMembresiaDto>> ListarMisMembresiasAsync(
        PaginacionQuery query,
        CancellationToken cancellationToken = default);

    Task<SocioMembresiaDto> CambiarEstadoAsync(
        int socioMembresiaId,
        CambiarEstadoMembresiaRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Membresias proximas a vencer (procedimiento almacenado).</summary>
    Task<IReadOnlyList<MembresiaPorVencerDto>> ObtenerPorVencerAsync(
        int diasAnticipacion,
        CancellationToken cancellationToken = default);
}

/// <summary>Catalogo de planes y contratacion de membresias por socio.</summary>
public class MembresiaService : IMembresiaService
{
    private const string EstadoActiva = "ACTIVA";
    private const string EstadoVencida = "VENCIDA";

    private readonly IMembresiaRepository _membresias;
    private readonly ISocioRepository _socios;
    private readonly IAutorizacionRecursos _autorizacion;
    private readonly ICurrentUser _usuarioActual;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<MembresiaService> _logger;

    public MembresiaService(
        IMembresiaRepository membresias,
        ISocioRepository socios,
        IAutorizacionRecursos autorizacion,
        ICurrentUser usuarioActual,
        IUnitOfWork unitOfWork,
        ILogger<MembresiaService> logger)
    {
        _membresias = membresias;
        _socios = socios;
        _autorizacion = autorizacion;
        _usuarioActual = usuarioActual;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<PagedResult<MembresiaDto>> ListarCatalogoAsync(
        MembresiasQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.PrecioMinimo.HasValue && query.PrecioMaximo.HasValue &&
            query.PrecioMinimo > query.PrecioMaximo)
        {
            throw new BusinessRuleException("El precio minimo no puede ser mayor que el precio maximo.");
        }

        var origen = _membresias.Query();

        if (!string.IsNullOrWhiteSpace(query.Buscar))
        {
            var texto = query.Buscar.Trim();
            origen = origen.Where(m =>
                m.Nombre.Contains(texto) ||
                (m.Descripcion != null && m.Descripcion.Contains(texto)));
        }

        if (query.Activo.HasValue)
        {
            origen = origen.Where(m => m.IsActive == query.Activo.Value);
        }

        if (query.PrecioMinimo.HasValue)
        {
            origen = origen.Where(m => m.Precio >= query.PrecioMinimo.Value);
        }

        if (query.PrecioMaximo.HasValue)
        {
            origen = origen.Where(m => m.Precio <= query.PrecioMaximo.Value);
        }

        var total = await origen.CountAsync(cancellationToken);

        var items = await origen
            .OrderBy(m => m.Precio)
            .Skip(query.Skip)
            .Take(query.PageSize)
            .Select(m => new MembresiaDto
            {
                MembresiaId = m.MembresiaId,
                Nombre = m.Nombre,
                Descripcion = m.Descripcion,
                DuracionDias = m.DuracionDias,
                Precio = m.Precio,
                EsRenovable = m.EsRenovable,
                IsActive = m.IsActive,
                CreatedAt = m.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<MembresiaDto>(items, total, query.Page, query.PageSize);
    }

    public async Task<MembresiaDto> ObtenerAsync(
        int membresiaId,
        CancellationToken cancellationToken = default)
    {
        var membresia = await _membresias.ObtenerPorIdAsync(membresiaId)
            ?? throw NotFoundException.For("la membresia", membresiaId);

        return Mapear(membresia);
    }

    public async Task<MembresiaDto> CrearAsync(
        CrearMembresiaRequest request,
        CancellationToken cancellationToken = default)
    {
        if (await _membresias.ExisteNombreAsync(request.Nombre, null, cancellationToken))
        {
            throw new ConflictException($"Ya existe un plan de membresia con el nombre '{request.Nombre.Trim()}'.");
        }

        var membresia = new Membresias
        {
            Nombre = request.Nombre.Trim(),
            Descripcion = request.Descripcion?.Trim(),
            DuracionDias = request.DuracionDias,
            Precio = request.Precio,
            EsRenovable = request.EsRenovable,
            IsActive = true,
            CreatedAt = Fechas.Ahora
        };

        await _membresias.AgregarAsync(membresia, cancellationToken);
        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation("Se creo el plan de membresia {MembresiaId}.", membresia.MembresiaId);

        return Mapear(membresia);
    }

    public async Task<MembresiaDto> ActualizarAsync(
        int membresiaId,
        ActualizarMembresiaRequest request,
        CancellationToken cancellationToken = default)
    {
        var membresia = await _membresias.ObtenerPorIdAsync(membresiaId)
            ?? throw NotFoundException.For("la membresia", membresiaId);

        if (await _membresias.ExisteNombreAsync(request.Nombre, membresiaId, cancellationToken))
        {
            throw new ConflictException($"Ya existe otro plan con el nombre '{request.Nombre.Trim()}'.");
        }

        membresia.Nombre = request.Nombre.Trim();
        membresia.Descripcion = request.Descripcion?.Trim();
        membresia.DuracionDias = request.DuracionDias;
        membresia.Precio = request.Precio;
        membresia.EsRenovable = request.EsRenovable;
        membresia.IsActive = request.IsActive;

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation("Se actualizo el plan de membresia {MembresiaId}.", membresiaId);

        return Mapear(membresia);
    }

    public async Task DesactivarAsync(int membresiaId, CancellationToken cancellationToken = default)
    {
        var membresia = await _membresias.ObtenerPorIdAsync(membresiaId)
            ?? throw NotFoundException.For("la membresia", membresiaId);

        if (!membresia.IsActive)
        {
            throw new ConflictException("El plan de membresia ya se encuentra desactivado.");
        }

        // Nunca se borra: hay contrataciones que lo referencian y la FK
        // FK_SocioMembresia_Membresia no tiene borrado en cascada.
        membresia.IsActive = false;

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation("Se desactivo el plan de membresia {MembresiaId}.", membresiaId);
    }

    public async Task<SocioMembresiaDto> AsignarASocioAsync(
        AsignarMembresiaRequest request,
        CancellationToken cancellationToken = default)
    {
        var socio = await _socios.ObtenerPorIdAsync(request.SocioId)
            ?? throw NotFoundException.For("el socio", request.SocioId);

        if (!socio.IsActive)
        {
            throw new BusinessRuleException("No se puede contratar una membresia para un socio desactivado.");
        }

        var plan = await _membresias.ObtenerPorIdAsync(request.MembresiaId)
            ?? throw NotFoundException.For("la membresia", request.MembresiaId);

        if (!plan.IsActive)
        {
            throw new BusinessRuleException($"El plan '{plan.Nombre}' esta desactivado y no puede contratarse.");
        }

        var inicio = request.FechaInicio ?? Fechas.Hoy;
        var fin = inicio.AddDays(plan.DuracionDias);

        // Vencer las activas anteriores e insertar la nueva es una sola unidad
        // de trabajo: si falla algo, el socio no puede quedar con dos membresias
        // ACTIVA ni con ninguna.
        await using var transaccion = await _unitOfWork.IniciarTransaccionAsync(cancellationToken);

        var activasPrevias = await _membresias.ObtenerActivasDeSocioAsync(request.SocioId, cancellationToken);

        foreach (var previa in activasPrevias)
        {
            previa.Estado = EstadoVencida;
            previa.Notas = string.IsNullOrWhiteSpace(previa.Notas)
                ? "Vencida al contratar un nuevo plan"
                : $"{previa.Notas} | Vencida al contratar un nuevo plan";
        }

        var contratacion = new SocioMembresia
        {
            SocioId = request.SocioId,
            MembresiaId = request.MembresiaId,
            FechaInicio = inicio,
            FechaFin = fin,
            Estado = EstadoActiva,
            MontoPagado = request.MontoPagado ?? plan.Precio,
            Notas = request.Notas?.Trim(),
            CreatedAt = Fechas.Ahora
        };

        await _membresias.AgregarContratacionAsync(contratacion, cancellationToken);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Se contrato el plan {MembresiaId} para el socio {SocioId}; se vencieron {Previas} membresias activas.",
            request.MembresiaId, request.SocioId, activasPrevias.Count);

        return Mapear(contratacion, plan.Nombre);
    }

    public async Task<PagedResult<SocioMembresiaDto>> ListarDeSocioAsync(
        int socioId,
        PaginacionQuery query,
        CancellationToken cancellationToken = default)
    {
        await _autorizacion.AsegurarAccesoASocioAsync(socioId, cancellationToken);

        var origen = _membresias.QueryMembresiasDeSocio(socioId);

        var total = await origen.CountAsync(cancellationToken);

        var items = await origen
            .Skip(query.Skip)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<SocioMembresiaDto>(
            items.Select(sm => Mapear(sm, sm.Membresia.Nombre)).ToList(),
            total,
            query.Page,
            query.PageSize);
    }

    public Task<PagedResult<SocioMembresiaDto>> ListarMisMembresiasAsync(
        PaginacionQuery query,
        CancellationToken cancellationToken = default) =>
        ListarDeSocioAsync(_usuarioActual.RequerirSocioId(), query, cancellationToken);

    public async Task<SocioMembresiaDto> CambiarEstadoAsync(
        int socioMembresiaId,
        CambiarEstadoMembresiaRequest request,
        CancellationToken cancellationToken = default)
    {
        var contratacion = await _membresias.ObtenerContratacionAsync(socioMembresiaId, cancellationToken)
            ?? throw NotFoundException.For("la membresia contratada", socioMembresiaId);

        var nuevoEstado = request.Estado.Trim().ToUpperInvariant();

        if (contratacion.Estado == nuevoEstado)
        {
            throw new ConflictException($"La membresia ya se encuentra en estado {nuevoEstado}.");
        }

        if (contratacion.Estado == "CANCELADA")
        {
            throw new BusinessRuleException("Una membresia cancelada no puede cambiar de estado.");
        }

        // Solo puede haber una membresia ACTIVA por socio a la vez.
        if (nuevoEstado == EstadoActiva)
        {
            var yaTieneActiva = await _membresias.ObtenerActivasDeSocioAsync(
                contratacion.SocioId, cancellationToken);

            if (yaTieneActiva.Any(sm => sm.SocioMembresiaId != socioMembresiaId))
            {
                throw new ConflictException(
                    "El socio ya tiene otra membresia activa. Vencela o pausala antes de activar esta.");
            }
        }

        contratacion.Estado = nuevoEstado;

        if (!string.IsNullOrWhiteSpace(request.Notas))
        {
            contratacion.Notas = request.Notas.Trim();
        }

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation(
            "La membresia contratada {SocioMembresiaId} paso al estado {Estado}.",
            socioMembresiaId, nuevoEstado);

        return Mapear(contratacion, contratacion.Membresia.Nombre);
    }

    public async Task<IReadOnlyList<MembresiaPorVencerDto>> ObtenerPorVencerAsync(
        int diasAnticipacion,
        CancellationToken cancellationToken = default)
    {
        if (diasAnticipacion < 0 || diasAnticipacion > 365)
        {
            throw new BusinessRuleException("Los dias de anticipacion deben estar entre 0 y 365.");
        }

        var filas = await _membresias.ObtenerPorVencerAsync(diasAnticipacion, cancellationToken);

        return filas.Select(f => new MembresiaPorVencerDto
        {
            SocioMembresiaId = f.SocioMembresiaId,
            SocioId = f.SocioId,
            Socio = f.Socio,
            Correo = f.Correo,
            Membresia = f.Membresia,
            FechaInicio = f.FechaInicio,
            FechaFin = f.FechaFin,
            DiasRestantes = f.DiasRestantes,
            Estado = f.Estado,
            MontoPagado = f.MontoPagado
        }).ToList();
    }

    private static MembresiaDto Mapear(Membresias membresia) => new()
    {
        MembresiaId = membresia.MembresiaId,
        Nombre = membresia.Nombre,
        Descripcion = membresia.Descripcion,
        DuracionDias = membresia.DuracionDias,
        Precio = membresia.Precio,
        EsRenovable = membresia.EsRenovable,
        IsActive = membresia.IsActive,
        CreatedAt = membresia.CreatedAt
    };

    private static SocioMembresiaDto Mapear(SocioMembresia contratacion, string nombrePlan)
    {
        var hoy = Fechas.Hoy;

        return new SocioMembresiaDto
        {
            SocioMembresiaId = contratacion.SocioMembresiaId,
            SocioId = contratacion.SocioId,
            MembresiaId = contratacion.MembresiaId,
            Membresia = nombrePlan,
            FechaInicio = contratacion.FechaInicio,
            FechaFin = contratacion.FechaFin,
            Estado = contratacion.Estado,
            MontoPagado = contratacion.MontoPagado,
            Notas = contratacion.Notas,
            CreatedAt = contratacion.CreatedAt,
            Vigente = contratacion.Estado == EstadoActiva
                      && contratacion.FechaInicio <= hoy
                      && contratacion.FechaFin >= hoy,
            DiasRestantes = contratacion.FechaFin.DayNumber - hoy.DayNumber
        };
    }
}
