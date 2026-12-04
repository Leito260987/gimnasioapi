using GimnasioApi.Common;
using GimnasioApi.Repositories;
using GimnasioApi.Security;

namespace GimnasioApi.Services;

/// <summary>
/// Reglas de acceso a los datos de un socio. Los atributos [Authorize] deciden
/// que rol puede llamar a un endpoint; esta clase decide, ademas, sobre que
/// filas concretas puede operar ese usuario.
///
/// Al estar centralizadas, las reglas se leen y se modifican en un unico sitio
/// en lugar de repetirse en cada controlador.
/// </summary>
public interface IAutorizacionRecursos
{
    /// <summary>
    /// Verifica que el usuario actual pueda consultar los datos del socio
    /// indicado. Lanza 403 cuando no corresponde.
    ///
    /// ADMIN: cualquier socio.
    /// ENTRENADOR: solo los socios que tiene asignados y activos.
    /// SOCIO: unicamente su propio perfil.
    /// </summary>
    Task AsegurarAccesoASocioAsync(int socioId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resuelve el socio sobre el que se va a trabajar. Si el usuario es SOCIO
    /// se ignora el identificador recibido y se fuerza el del token, de modo
    /// que no pueda consultar a otro socio manipulando la URL.
    /// </summary>
    Task<int> ResolverSocioAsync(int? socioIdSolicitado, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public class AutorizacionRecursos : IAutorizacionRecursos
{
    private readonly ICurrentUser _usuarioActual;
    private readonly ISocioRepository _socios;
    private readonly ILogger<AutorizacionRecursos> _logger;

    public AutorizacionRecursos(
        ICurrentUser usuarioActual,
        ISocioRepository socios,
        ILogger<AutorizacionRecursos> logger)
    {
        _usuarioActual = usuarioActual;
        _socios = socios;
        _logger = logger;
    }

    public async Task AsegurarAccesoASocioAsync(int socioId, CancellationToken cancellationToken = default)
    {
        if (_usuarioActual.EsAdmin)
        {
            return;
        }

        if (_usuarioActual.EsSocio)
        {
            var propio = _usuarioActual.RequerirSocioId();

            if (propio == socioId)
            {
                return;
            }

            _logger.LogWarning(
                "El socio {SocioPropio} intento acceder a los datos del socio {SocioSolicitado}.",
                propio, socioId);

            throw new ForbiddenException("Solo puede consultar su propia informacion.");
        }

        if (_usuarioActual.EsEntrenador)
        {
            var entrenadorId = _usuarioActual.RequerirEntrenadorId();

            if (await _socios.EstaAsignadoAEntrenadorAsync(socioId, entrenadorId, cancellationToken))
            {
                return;
            }

            _logger.LogWarning(
                "El entrenador {EntrenadorId} intento acceder al socio {SocioId}, que no tiene asignado.",
                entrenadorId, socioId);

            throw new ForbiddenException(
                "Solo puede consultar la informacion de los socios que tiene asignados.");
        }

        throw new ForbiddenException("No cuenta con permisos para acceder a la informacion de los socios.");
    }

    public async Task<int> ResolverSocioAsync(
        int? socioIdSolicitado,
        CancellationToken cancellationToken = default)
    {
        // Un socio siempre trabaja sobre si mismo, sin importar lo que pida.
        if (_usuarioActual.EsSocio && !_usuarioActual.EsAdmin)
        {
            return _usuarioActual.RequerirSocioId();
        }

        if (!socioIdSolicitado.HasValue)
        {
            throw new BusinessRuleException("Debe indicar el socio sobre el que desea consultar.");
        }

        await AsegurarAccesoASocioAsync(socioIdSolicitado.Value, cancellationToken);

        return socioIdSolicitado.Value;
    }
}
