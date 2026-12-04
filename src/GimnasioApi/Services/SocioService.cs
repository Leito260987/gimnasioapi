using GimnasioApi.Common;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Dtos.Socios;
using GimnasioApi.Models;
using GimnasioApi.Repositories;
using GimnasioApi.Security;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Services;

public interface ISocioService
{
    Task<PagedResult<SocioListItemDto>> ListarAsync(
        SociosQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Socios con asignacion activa al entrenador autenticado.</summary>
    Task<PagedResult<SocioListItemDto>> ListarAsignadosAlEntrenadorAsync(
        SociosQuery query,
        CancellationToken cancellationToken = default);

    Task<SocioDetalleDto> ObtenerDetalleAsync(int socioId, CancellationToken cancellationToken = default);

    Task<SocioDetalleDto> ObtenerMiPerfilAsync(CancellationToken cancellationToken = default);

    Task<SocioDetalleDto> CrearAsync(CrearSocioRequest request, CancellationToken cancellationToken = default);

    Task<SocioDetalleDto> ActualizarAsync(
        int socioId,
        ActualizarSocioRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Baja logica del socio y de su cuenta de acceso.</summary>
    Task DesactivarAsync(int socioId, CancellationToken cancellationToken = default);

    Task ReactivarAsync(int socioId, CancellationToken cancellationToken = default);

    Task AsignarEntrenadorAsync(
        int socioId,
        int entrenadorId,
        CancellationToken cancellationToken = default);

    Task QuitarEntrenadorAsync(
        int socioId,
        int entrenadorId,
        CancellationToken cancellationToken = default);
}

/// <summary>Administracion de socios.</summary>
public class SocioService : ISocioService
{
    private readonly ISocioRepository _socios;
    private readonly IEntrenadorRepository _entrenadores;
    private readonly IMembresiaRepository _membresias;
    private readonly IUserRepository _usuarios;
    private readonly ICuentaService _cuentas;
    private readonly IAutorizacionRecursos _autorizacion;
    private readonly ICurrentUser _usuarioActual;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<SocioService> _logger;

    public SocioService(
        ISocioRepository socios,
        IEntrenadorRepository entrenadores,
        IMembresiaRepository membresias,
        IUserRepository usuarios,
        ICuentaService cuentas,
        IAutorizacionRecursos autorizacion,
        ICurrentUser usuarioActual,
        IUnitOfWork unitOfWork,
        ILogger<SocioService> logger)
    {
        _socios = socios;
        _entrenadores = entrenadores;
        _membresias = membresias;
        _usuarios = usuarios;
        _cuentas = cuentas;
        _autorizacion = autorizacion;
        _usuarioActual = usuarioActual;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public Task<PagedResult<SocioListItemDto>> ListarAsync(
        SociosQuery query,
        CancellationToken cancellationToken = default) =>
        ListarDesdeQueryAsync(_socios.Query().Include(s => s.User), query, cancellationToken);

    public Task<PagedResult<SocioListItemDto>> ListarAsignadosAlEntrenadorAsync(
        SociosQuery query,
        CancellationToken cancellationToken = default)
    {
        var entrenadorId = _usuarioActual.RequerirEntrenadorId();
        return ListarDesdeQueryAsync(_socios.QueryAsignadosAEntrenador(entrenadorId), query, cancellationToken);
    }

    public async Task<SocioDetalleDto> ObtenerDetalleAsync(
        int socioId,
        CancellationToken cancellationToken = default)
    {
        await _autorizacion.AsegurarAccesoASocioAsync(socioId, cancellationToken);

        var socio = await _socios.ObtenerDetalleCompletoAsync(socioId, cancellationToken)
            ?? throw NotFoundException.For("el socio", socioId);

        return MapearDetalle(socio);
    }

    public Task<SocioDetalleDto> ObtenerMiPerfilAsync(CancellationToken cancellationToken = default) =>
        ObtenerDetalleAsync(_usuarioActual.RequerirSocioId(), cancellationToken);

    public async Task<SocioDetalleDto> CrearAsync(
        CrearSocioRequest request,
        CancellationToken cancellationToken = default)
    {
        var hoy = Fechas.Hoy;

        if (request.FechaNacimiento.HasValue && request.FechaNacimiento.Value >= hoy)
        {
            throw new BusinessRuleException("La fecha de nacimiento debe ser anterior a la fecha actual.");
        }

        // El alta toca tres o cuatro tablas (Users, UserRoles, Socios y
        // opcionalmente SocioMembresia). La transaccion garantiza que no quede
        // una cuenta creada sin su perfil de socio.
        await using var transaccion = await _unitOfWork.IniciarTransaccionAsync(cancellationToken);

        Membresias? plan = null;

        if (request.MembresiaId.HasValue)
        {
            plan = await _membresias.ObtenerPorIdAsync(request.MembresiaId.Value)
                ?? throw NotFoundException.For("la membresia", request.MembresiaId.Value);

            if (!plan.IsActive)
            {
                throw new BusinessRuleException(
                    $"El plan '{plan.Nombre}' esta desactivado y no puede contratarse.");
            }
        }

        var cuenta = await _cuentas.PrepararCuentaAsync(
            request.UserName,
            request.Email,
            request.Password,
            request.PhoneNumber,
            RolesApp.Socio,
            cancellationToken);

        var socio = new Socios
        {
            User = cuenta,
            FechaNacimiento = request.FechaNacimiento,
            Genero = request.Genero?.ToUpperInvariant(),
            AlturaCm = request.AlturaCm,
            PesoKg = request.PesoKg,
            EmergenciaNombre = request.EmergenciaNombre?.Trim(),
            EmergenciaTelefono = request.EmergenciaTelefono?.Trim(),
            FechaRegistro = hoy,
            IsActive = true
        };

        await _socios.AgregarAsync(socio, cancellationToken);

        if (plan is not null)
        {
            socio.SocioMembresia.Add(new SocioMembresia
            {
                Membresia = plan,
                FechaInicio = hoy,
                FechaFin = hoy.AddDays(plan.DuracionDias),
                Estado = "ACTIVA",
                MontoPagado = plan.Precio,
                Notas = "Membresia contratada en el alta del socio",
                CreatedAt = Fechas.Ahora
            });
        }

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Se registro el socio {SocioId} con la cuenta {UserId}.", socio.SocioId, cuenta.UserId);

        var creado = await _socios.ObtenerDetalleCompletoAsync(socio.SocioId, cancellationToken);

        return MapearDetalle(creado!);
    }

    public async Task<SocioDetalleDto> ActualizarAsync(
        int socioId,
        ActualizarSocioRequest request,
        CancellationToken cancellationToken = default)
    {
        // Un socio puede actualizar su propia ficha; un entrenador no.
        if (!_usuarioActual.EsAdmin)
        {
            if (!_usuarioActual.EsSocio || _usuarioActual.RequerirSocioId() != socioId)
            {
                throw new ForbiddenException("Solo puede modificar su propia informacion.");
            }
        }

        var socio = await _socios.QueryTracked()
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.SocioId == socioId, cancellationToken)
            ?? throw NotFoundException.For("el socio", socioId);

        if (request.FechaNacimiento.HasValue &&
            request.FechaNacimiento.Value >= Fechas.Hoy)
        {
            throw new BusinessRuleException("La fecha de nacimiento debe ser anterior a la fecha actual.");
        }

        socio.FechaNacimiento = request.FechaNacimiento ?? socio.FechaNacimiento;
        socio.Genero = request.Genero?.ToUpperInvariant() ?? socio.Genero;
        socio.AlturaCm = request.AlturaCm ?? socio.AlturaCm;
        socio.PesoKg = request.PesoKg ?? socio.PesoKg;
        socio.EmergenciaNombre = request.EmergenciaNombre?.Trim() ?? socio.EmergenciaNombre;
        socio.EmergenciaTelefono = request.EmergenciaTelefono?.Trim() ?? socio.EmergenciaTelefono;

        if (!string.IsNullOrWhiteSpace(request.PhoneNumber))
        {
            socio.User.PhoneNumber = request.PhoneNumber.Trim();
            socio.User.UpdatedAt = Fechas.Ahora;
        }

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        var actualizado = await _socios.ObtenerDetalleCompletoAsync(socioId, cancellationToken);

        return MapearDetalle(actualizado!);
    }

    public async Task DesactivarAsync(int socioId, CancellationToken cancellationToken = default)
    {
        var socio = await _socios.QueryTracked()
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.SocioId == socioId, cancellationToken)
            ?? throw NotFoundException.For("el socio", socioId);

        if (!socio.IsActive)
        {
            throw new ConflictException("El socio ya se encuentra desactivado.");
        }

        // Baja logica: el historial de asistencias y membresias se conserva.
        // Se desactiva tambien la cuenta para impedir el acceso a la API.
        await using var transaccion = await _unitOfWork.IniciarTransaccionAsync(cancellationToken);

        socio.IsActive = false;
        socio.User.IsActive = false;
        socio.User.UpdatedAt = Fechas.Ahora;

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);

        _logger.LogInformation("Se desactivo el socio {SocioId} y su cuenta {UserId}.", socioId, socio.UserId);
    }

    public async Task ReactivarAsync(int socioId, CancellationToken cancellationToken = default)
    {
        var socio = await _socios.QueryTracked()
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.SocioId == socioId, cancellationToken)
            ?? throw NotFoundException.For("el socio", socioId);

        if (socio.IsActive)
        {
            throw new ConflictException("El socio ya se encuentra activo.");
        }

        await using var transaccion = await _unitOfWork.IniciarTransaccionAsync(cancellationToken);

        socio.IsActive = true;
        socio.User.IsActive = true;
        socio.User.UpdatedAt = Fechas.Ahora;

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);
        await transaccion.CommitAsync(cancellationToken);

        _logger.LogInformation("Se reactivo el socio {SocioId}.", socioId);
    }

    public async Task AsignarEntrenadorAsync(
        int socioId,
        int entrenadorId,
        CancellationToken cancellationToken = default)
    {
        var socio = await _socios.ObtenerPorIdAsync(socioId)
            ?? throw NotFoundException.For("el socio", socioId);

        if (!socio.IsActive)
        {
            throw new BusinessRuleException("No se puede asignar un entrenador a un socio desactivado.");
        }

        var entrenador = await _entrenadores.ObtenerPorIdAsync(entrenadorId)
            ?? throw NotFoundException.For("el entrenador", entrenadorId);

        if (!entrenador.IsActive)
        {
            throw new BusinessRuleException("El entrenador indicado esta desactivado.");
        }

        var asignacion = await _entrenadores.ObtenerAsignacionAsync(socioId, entrenadorId, cancellationToken);

        if (asignacion is not null)
        {
            if (asignacion.Activo)
            {
                throw new ConflictException("El socio ya tiene asignado a este entrenador.");
            }

            // La clave primaria es (SocioId, EntrenadorId): no se puede insertar
            // otra fila, asi que se reactiva la asignacion existente.
            asignacion.Activo = true;
            asignacion.FechaAsignacion = Fechas.Hoy;
        }
        else
        {
            await _entrenadores.AgregarAsignacionAsync(new SocioEntrenador
            {
                SocioId = socioId,
                EntrenadorId = entrenadorId,
                FechaAsignacion = Fechas.Hoy,
                Activo = true
            }, cancellationToken);
        }

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation(
            "Se asigno el entrenador {EntrenadorId} al socio {SocioId}.", entrenadorId, socioId);
    }

    public async Task QuitarEntrenadorAsync(
        int socioId,
        int entrenadorId,
        CancellationToken cancellationToken = default)
    {
        var asignacion = await _entrenadores.ObtenerAsignacionAsync(socioId, entrenadorId, cancellationToken)
            ?? throw new NotFoundException(
                $"El socio {socioId} no tiene registrada una asignacion con el entrenador {entrenadorId}.");

        if (!asignacion.Activo)
        {
            throw new ConflictException("La asignacion ya estaba dada de baja.");
        }

        // Se desactiva en lugar de borrar, para conservar el historial.
        asignacion.Activo = false;

        await _unitOfWork.GuardarCambiosAsync(cancellationToken);

        _logger.LogInformation(
            "Se dio de baja la asignacion del entrenador {EntrenadorId} sobre el socio {SocioId}.",
            entrenadorId, socioId);
    }

    /// <summary>Aplica filtros, pagina y proyecta el listado de socios.</summary>
    private async Task<PagedResult<SocioListItemDto>> ListarDesdeQueryAsync(
        IQueryable<Socios> origen,
        SociosQuery query,
        CancellationToken cancellationToken)
    {
        var hoy = Fechas.Hoy;

        if (!string.IsNullOrWhiteSpace(query.Buscar))
        {
            var texto = query.Buscar.Trim();
            origen = origen.Where(s =>
                s.User.UserName.Contains(texto) || s.User.Email.Contains(texto));
        }

        if (query.Activo.HasValue)
        {
            origen = origen.Where(s => s.IsActive == query.Activo.Value);
        }

        if (query.ConMembresiaVigente == true)
        {
            origen = origen.Where(s => s.SocioMembresia.Any(sm =>
                sm.Estado == "ACTIVA" && sm.FechaInicio <= hoy && sm.FechaFin >= hoy));
        }

        var total = await origen.CountAsync(cancellationToken);

        // La membresia vigente se resuelve con una subconsulta correlacionada
        // dentro de la misma sentencia SQL, evitando el problema N+1.
        var items = await origen
            .OrderBy(s => s.User.UserName)
            .Skip(query.Skip)
            .Take(query.PageSize)
            .Select(s => new SocioListItemDto
            {
                SocioId = s.SocioId,
                UserId = s.UserId,
                UserName = s.User.UserName,
                Email = s.User.Email,
                PhoneNumber = s.User.PhoneNumber,
                FechaRegistro = s.FechaRegistro,
                IsActive = s.IsActive,
                MembresiaVigente = s.SocioMembresia
                    .Where(sm => sm.Estado == "ACTIVA" && sm.FechaInicio <= hoy && sm.FechaFin >= hoy)
                    .OrderByDescending(sm => sm.FechaFin)
                    .Select(sm => sm.Membresia.Nombre)
                    .FirstOrDefault(),
                EstadoMembresia = s.SocioMembresia
                    .OrderByDescending(sm => sm.FechaFin)
                    .Select(sm => sm.Estado)
                    .FirstOrDefault(),
                MembresiaVenceEl = s.SocioMembresia
                    .Where(sm => sm.Estado == "ACTIVA" && sm.FechaInicio <= hoy && sm.FechaFin >= hoy)
                    .OrderByDescending(sm => sm.FechaFin)
                    .Select(sm => (DateOnly?)sm.FechaFin)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<SocioListItemDto>(items, total, query.Page, query.PageSize);
    }

    /// <summary>Convierte la entidad y sus relaciones en el DTO de detalle.</summary>
    private static SocioDetalleDto MapearDetalle(Socios socio)
    {
        var hoy = Fechas.Hoy;

        return new SocioDetalleDto
        {
            SocioId = socio.SocioId,
            UserId = socio.UserId,
            UserName = socio.User.UserName,
            Email = socio.User.Email,
            PhoneNumber = socio.User.PhoneNumber,
            FechaNacimiento = socio.FechaNacimiento,
            Edad = CalcularEdad(socio.FechaNacimiento, hoy),
            Genero = socio.Genero,
            AlturaCm = socio.AlturaCm,
            PesoKg = socio.PesoKg,
            Imc = CalcularImc(socio.AlturaCm, socio.PesoKg),
            EmergenciaNombre = socio.EmergenciaNombre,
            EmergenciaTelefono = socio.EmergenciaTelefono,
            FechaRegistro = socio.FechaRegistro,
            IsActive = socio.IsActive,
            Entrenadores = socio.SocioEntrenador
                .Where(se => se.Activo)
                .Select(se => new EntrenadorAsignadoDto
                {
                    EntrenadorId = se.EntrenadorId,
                    UserName = se.Entrenador.User.UserName,
                    Especialidad = se.Entrenador.Especialidad,
                    FechaAsignacion = se.FechaAsignacion
                })
                .ToList(),
            Membresias = socio.SocioMembresia
                .OrderByDescending(sm => sm.FechaFin)
                .Select(sm => new MembresiaResumenDto
                {
                    SocioMembresiaId = sm.SocioMembresiaId,
                    MembresiaId = sm.MembresiaId,
                    Membresia = sm.Membresia.Nombre,
                    FechaInicio = sm.FechaInicio,
                    FechaFin = sm.FechaFin,
                    Estado = sm.Estado,
                    MontoPagado = sm.MontoPagado,
                    Vigente = sm.Estado == "ACTIVA" && sm.FechaInicio <= hoy && sm.FechaFin >= hoy
                })
                .ToList()
        };
    }

    private static int? CalcularEdad(DateOnly? nacimiento, DateOnly hoy)
    {
        if (!nacimiento.HasValue)
        {
            return null;
        }

        var edad = hoy.Year - nacimiento.Value.Year;

        if (nacimiento.Value.AddYears(edad) > hoy)
        {
            edad--;
        }

        return edad < 0 ? null : edad;
    }

    private static decimal? CalcularImc(decimal? alturaCm, decimal? pesoKg)
    {
        if (!alturaCm.HasValue || !pesoKg.HasValue || alturaCm.Value <= 0)
        {
            return null;
        }

        var metros = alturaCm.Value / 100m;

        return Math.Round(pesoKg.Value / (metros * metros), 2);
    }
}
