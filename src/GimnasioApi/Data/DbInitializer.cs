using GimnasioApi.Common;
using GimnasioApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GimnasioApi.Data;

/// <summary>
/// Puesta a punto de los datos de demostracion que trae el script del docente.
///
/// El script inserta los usuarios de ejemplo con el texto literal '**HASH**' en
/// la columna PasswordHash, porque -tal como indica su propio comentario- el
/// hash real lo debe generar el backend. Esta clase recorre esas cuentas y
/// graba el hash verdadero (PBKDF2 de .NET Core Identity), de modo que el login
/// funcione sin tener que modificar el script original.
///
/// Tambien deja asignado el socio de demostracion a su entrenador, para que se
/// puedan probar de inmediato los permisos del rol ENTRENADOR.
///
/// Es idempotente: si los hashes ya fueron generados, no hace nada.
/// </summary>
public class DbInitializer
{
    /// <summary>Marcador que deja el script del docente en lugar del hash.</summary>
    private const string HashPendiente = "**HASH**";

    /// <summary>Contraseña que se asigna a una cuenta de demo no prevista.</summary>
    private const string PasswordPorDefecto = "Cambiar123$";

    /// <summary>Contraseñas de las tres cuentas de demostracion del script.</summary>
    private static readonly Dictionary<string, string> PasswordsDemo = new(StringComparer.OrdinalIgnoreCase)
    {
        ["admin"] = "Admin123$",
        ["entrenador"] = "Entrenador123$",
        ["socio"] = "Socio123$"
    };

    private readonly GimnasioDbContext _context;
    private readonly IPasswordHasher<Users> _hasher;
    private readonly ILogger<DbInitializer> _logger;

    public DbInitializer(
        GimnasioDbContext context,
        IPasswordHasher<Users> hasher,
        ILogger<DbInitializer> logger)
    {
        _context = context;
        _hasher = hasher;
        _logger = logger;
    }

    public async Task EjecutarAsync(CancellationToken cancellationToken = default)
    {
        // Falla rapido y con un mensaje claro si la base no esta creada.
        if (!await _context.Database.CanConnectAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "No se pudo conectar con la base de datos GimnasioDB. " +
                "Ejecute database/script-bdgym.sql y database/script-extension-api.sql antes de iniciar la API.");
        }

        await VerificarObjetosRequeridosAsync(cancellationToken);
        await GenerarHashesPendientesAsync(cancellationToken);
        await AsegurarAsignacionDemoAsync(cancellationToken);
    }

    /// <summary>
    /// Comprueba que existan los objetos que agrega el script de extension. Si
    /// faltan, el error sale al arrancar y no en mitad de una peticion.
    /// </summary>
    private async Task VerificarObjetosRequeridosAsync(CancellationToken cancellationToken)
    {
        var faltantes = new List<string>();

        foreach (var (nombre, tipo) in new[]
                 {
                     ("dbo.RefreshTokens", "U"),
                     ("dbo.usp_MembresiasPorVencer", "P"),
                     ("dbo.usp_ResumenAsistenciasPorSocio", "P")
                 })
        {
            var existe = await _context.Database
                .SqlQueryRaw<int>(
                    "SELECT CASE WHEN OBJECT_ID({0}, {1}) IS NULL THEN 0 ELSE 1 END AS Value",
                    nombre, tipo)
                .SingleAsync(cancellationToken);

            if (existe == 0)
            {
                faltantes.Add(nombre);
            }
        }

        if (faltantes.Count > 0)
        {
            throw new InvalidOperationException(
                $"Faltan objetos en la base de datos: {string.Join(", ", faltantes)}. " +
                "Ejecute database/script-extension-api.sql.");
        }
    }

    /// <summary>Reemplaza los '**HASH**' del script por hashes reales.</summary>
    private async Task GenerarHashesPendientesAsync(CancellationToken cancellationToken)
    {
        var pendientes = await _context.Users
            .Where(u => u.PasswordHash == HashPendiente)
            .ToListAsync(cancellationToken);

        if (pendientes.Count == 0)
        {
            return;
        }

        foreach (var usuario in pendientes)
        {
            var password = PasswordsDemo.TryGetValue(usuario.UserName, out var conocida)
                ? conocida
                : PasswordPorDefecto;

            usuario.PasswordHash = _hasher.HashPassword(usuario, password);
            usuario.UpdatedAt = Fechas.Ahora;

            _logger.LogInformation(
                "Se genero el hash de la contraseña de la cuenta de demostracion '{UserName}'.",
                usuario.UserName);
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Se actualizaron {Total} cuentas que tenian el marcador '**HASH**' del script del docente.",
            pendientes.Count);
    }

    /// <summary>
    /// Asigna el socio de demostracion a su entrenador si todavia no lo esta.
    /// Sin esta asignacion, el rol ENTRENADOR no tendria ningun socio que
    /// consultar en una base recien creada.
    /// </summary>
    private async Task AsegurarAsignacionDemoAsync(CancellationToken cancellationToken)
    {
        var socioDemo = await _context.Socios
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.User.NormalizedUserName == "SOCIO", cancellationToken);

        var entrenadorDemo = await _context.Entrenadores
            .Include(e => e.User)
            .FirstOrDefaultAsync(e => e.User.NormalizedUserName == "ENTRENADOR", cancellationToken);

        if (socioDemo is null || entrenadorDemo is null)
        {
            return;
        }

        var yaAsignado = await _context.SocioEntrenador.AnyAsync(
            se => se.SocioId == socioDemo.SocioId && se.EntrenadorId == entrenadorDemo.EntrenadorId,
            cancellationToken);

        if (yaAsignado)
        {
            return;
        }

        _context.SocioEntrenador.Add(new SocioEntrenador
        {
            SocioId = socioDemo.SocioId,
            EntrenadorId = entrenadorDemo.EntrenadorId,
            FechaAsignacion = Fechas.Hoy,
            Activo = true
        });

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Se asigno el socio de demostracion {SocioId} al entrenador {EntrenadorId}.",
            socioDemo.SocioId, entrenadorDemo.EntrenadorId);
    }

    /// <summary>Contraseñas de demostracion, para mostrarlas en el log de arranque.</summary>
    public static IReadOnlyDictionary<string, string> CredencialesDemo => PasswordsDemo;
}
