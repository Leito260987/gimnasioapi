using GimnasioApi.Common;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Dtos.Entrenadores;
using GimnasioApi.Models;
using GimnasioApi.Repositories;
using GimnasioApi.Security;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Services;

public interface IEntrenadorService
{
    Task<PagedResult<EntrenadorDto>> ListarAsync(
        EntrenadoresQuery query,
        CancellationToken cancellationToken = default);

    Task<EntrenadorDto> ObtenerAsync(int entrenadorId, CancellationToken cancellationToken = default);

    Task<EntrenadorDto> ObtenerMiPerfilAsync(CancellationToken cancellationToken = default);

    Task<EntrenadorDto> CrearAsync(
        CrearEntrenadorRequest request,
        CancellationToken cancellationToken = default);

    Task<EntrenadorDto> ActualizarAsync(
        int entrenadorId,
        ActualizarEntrenadorRequest request,
        CancellationToken cancellationToken = default);

    Task DesactivarAsync(int entrenadorId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Administracion de entrenadores. El alta esta reservada al rol ADMIN, tal
/// como pide el enunciado.
/// </summary>
public class EntrenadorService : IEntrenadorService
{
    private readonly IEntrenadorRepository _entrenadores;
    private readonly ICuentaService _cuentas;
    private readonly ICurrentUser _usuarioActual;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<EntrenadorService> _logger;

    public EntrenadorService(
        IEntrenadorRepository entrenadores,
        ICuentaService cuentas,
        ICurrentUser usuarioActual,
        IUnitOfWork unitOfWork,
        ILogger<EntrenadorService> logger)
    {
        _entrenadores = entrenadores;
        _cuentas = cuentas;
        _usuarioActual = usuarioActual;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<PagedResult<EntrenadorDto>> ListarAsync(
        EntrenadoresQuery query,
        CancellationToken cancellationToken = default)
    {
        var origen = _entrenadores.Query().Include(e => e.User).AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Buscar))
        {
            var texto = query.Buscar.Trim();
            origen = origen.Where(e =>
                e.User.UserName.Contains(texto) || e.User.Email.Contains(texto));
        }

        if (!string.IsNullOrWhiteSpace(query.Especialidad))
        {
            var especialidad = query.Especialidad.Trim();
            origen = origen.Where(e => e.Especialidad != null && e.Especialidad.Contains(especialidad));
        }

        if (query.Activo.HasValue)
        {
            origen = origen.Where(e => e.IsActive == query.Activo.Value);
        }

        var total = await origen.CountAsync(cancellationToken);

        var entrenadores = await origen
            .OrderBy(e => e.User.UserName)
            .Skip(query.Skip)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        // Los socios asignados se cuentan en una sola consulta agrupada.
        var conteos = await _entrenadores.ContarSociosAsignadosAsync(
            entrenadores.Select(e => e.EntrenadorId).ToList(),
            cancellationToken);

        var items = entrenadores
            .Select(e => Mapear(e, conteos.GetValueOrDefault(e.EntrenadorId)))
            .ToList();

        return new PagedResult<EntrenadorDto>(items, total, query.Page, query.PageSize);
    }

    public async Task<EntrenadorDto> ObtenerAsync(
        int entrenadorId,
        CancellationToken cancellationToken = default)
    {
        var entrenador = await _entrenadores.ObtenerConUsuarioAsync(entrenadorId, cancellationToken)
            ?? throw NotFoundException.For("el entrenador", entrenadorId);

        var conteos = await _entrenadores.ContarSociosAsignadosAsync(
            new[] { entrenadorId },
            cancellationToken);

        return Mapear(entrenador, conteos.GetValueOrDefault(entrenadorId));
    }

    public Task<EntrenadorDto> ObtenerMiPerfilAsync(CancellationToken cancellationToken = default) =>
        ObtenerAsync(_usuarioActual.RequerirEntrenadorId(), cancellationToken);

    public async Task<EntrenadorDto> CrearAsync(
        CrearEntrenadorRequest request,
        CancellationToken cancellationToken = default)
    {
        var hoy = Fechas.Hoy;

        if (request.FechaIngreso.HasValue && request.FechaIngreso.Value > hoy)
        {
            throw new BusinessRuleException("La fecha de ingreso no puede ser posterior a la fecha actual.");
        }

        // Users + UserRoles + Entrenadores deben crearse juntos o no crearse.
        await using var transaccion = await _unitOfWork.IniciarTransaccionAsync(cancellationToken);

        var cuenta = await _cuentas.PrepararCuentaAsync(
            request.UserName,
            request.Email,
            request.Password,
            request.PhoneNumber,
            RolesApp.Entrenador,
            cancellationToken);

        var entrenador = new Entrenadores
        {
            User = cuenta,
            Especialidad = request.Especialidad?.Trim(),
            Certificaciones = request.Certificaciones?.Trim(),
            FechaIngreso = request.FechaIngreso ?? hoy,
            IsActive = true
        };

        await _entrenadores.AgregarAsync(entrenador, cancellationToken);

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Se registro el entrenador {EntrenadorId} con la cuenta {UserId}.",
            entrenador.EntrenadorId, cuenta.UserId);

        return Mapear(entrenador, 0);
    }

    public async Task<EntrenadorDto> ActualizarAsync(
        int entrenadorId,
        ActualizarEntrenadorRequest request,
        CancellationToken cancellationToken = default)
    {
        var entrenador = await _entrenadores.QueryTracked()
            .Include(e => e.User)
            .FirstOrDefaultAsync(e => e.EntrenadorId == entrenadorId, cancellationToken)
            ?? throw NotFoundException.For("el entrenador", entrenadorId);

        entrenador.Especialidad = request.Especialidad?.Trim() ?? entrenador.Especialidad;
        entrenador.Certificaciones = request.Certificaciones?.Trim() ?? entrenador.Certificaciones;

        if (!string.IsNullOrWhiteSpace(request.PhoneNumber))
        {
            entrenador.User.PhoneNumber = request.PhoneNumber.Trim();
            entrenador.User.UpdatedAt = Fechas.Ahora;
        }

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        var conteos = await _entrenadores.ContarSociosAsignadosAsync(
            new[] { entrenadorId },
            cancellationToken);

        return Mapear(entrenador, conteos.GetValueOrDefault(entrenadorId));
    }

    public async Task DesactivarAsync(int entrenadorId, CancellationToken cancellationToken = default)
    {
        var entrenador = await _entrenadores.QueryTracked()
            .Include(e => e.User)
            .Include(e => e.SocioEntrenador)
            .FirstOrDefaultAsync(e => e.EntrenadorId == entrenadorId, cancellationToken)
            ?? throw NotFoundException.For("el entrenador", entrenadorId);

        if (!entrenador.IsActive)
        {
            throw new ConflictException("El entrenador ya se encuentra desactivado.");
        }

        // Al dar de baja al entrenador se liberan sus asignaciones, para que los
        // socios puedan reasignarse a otro profesional.
        await using var transaccion = await _unitOfWork.IniciarTransaccionAsync(cancellationToken);

        entrenador.IsActive = false;
        entrenador.User.IsActive = false;
        entrenador.User.UpdatedAt = Fechas.Ahora;

        foreach (var asignacion in entrenador.SocioEntrenador.Where(se => se.Activo))
        {
            asignacion.Activo = false;
        }

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Se desactivo el entrenador {EntrenadorId} y se liberaron sus asignaciones.", entrenadorId);
    }

    private static EntrenadorDto Mapear(Entrenadores entrenador, int sociosAsignados) => new()
    {
        EntrenadorId = entrenador.EntrenadorId,
        UserId = entrenador.UserId,
        UserName = entrenador.User.UserName,
        Email = entrenador.User.Email,
        PhoneNumber = entrenador.User.PhoneNumber,
        Especialidad = entrenador.Especialidad,
        Certificaciones = entrenador.Certificaciones,
        FechaIngreso = entrenador.FechaIngreso,
        IsActive = entrenador.IsActive,
        SociosAsignados = sociosAsignados
    };
}
