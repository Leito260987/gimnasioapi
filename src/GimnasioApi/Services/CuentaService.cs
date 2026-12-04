using GimnasioApi.Common;
using GimnasioApi.Models;
using GimnasioApi.Repositories;
using Microsoft.AspNetCore.Identity;

namespace GimnasioApi.Services;

/// <summary>
/// Alta de cuentas en dbo.Users. Lo usan el alta de socios y la de
/// entrenadores, que comparten exactamente los mismos pasos: validar que el
/// usuario y el correo no existan, calcular el hash de la contraseña y asignar
/// el rol correspondiente.
/// </summary>
public interface ICuentaService
{
    /// <summary>
    /// Prepara la cuenta y su rol en el contexto, sin confirmarlos. El servicio
    /// que la llama es el responsable de guardar dentro de su transaccion.
    /// </summary>
    Task<Users> PrepararCuentaAsync(
        string userName,
        string email,
        string password,
        string? telefono,
        string rol,
        CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public class CuentaService : ICuentaService
{
    private readonly IUserRepository _usuarios;
    private readonly IPasswordHasher<Users> _hasher;

    public CuentaService(IUserRepository usuarios, IPasswordHasher<Users> hasher)
    {
        _usuarios = usuarios;
        _hasher = hasher;
    }

    public async Task<Users> PrepararCuentaAsync(
        string userName,
        string email,
        string password,
        string? telefono,
        string rol,
        CancellationToken cancellationToken = default)
    {
        var usuarioLimpio = userName.Trim();
        var emailLimpio = email.Trim();

        // Se valida antes de insertar para poder devolver un 409 con un mensaje
        // claro, en lugar de dejar que explote el indice unico de la tabla.
        if (await _usuarios.ExisteUserNameAsync(usuarioLimpio, cancellationToken))
        {
            throw new ConflictException($"Ya existe una cuenta con el nombre de usuario '{usuarioLimpio}'.");
        }

        if (await _usuarios.ExisteEmailAsync(emailLimpio, cancellationToken))
        {
            throw new ConflictException($"Ya existe una cuenta registrada con el correo '{emailLimpio}'.");
        }

        var rolEntidad = await _usuarios.ObtenerRolPorNombreAsync(rol, cancellationToken)
            ?? throw new BusinessRuleException(
                $"El rol '{rol}' no existe o no esta activo en la tabla dbo.Roles.");

        var cuenta = new Users
        {
            UserName = usuarioLimpio,
            NormalizedUserName = usuarioLimpio.ToUpperInvariant(),
            Email = emailLimpio,
            NormalizedEmail = emailLimpio.ToUpperInvariant(),
            PhoneNumber = string.IsNullOrWhiteSpace(telefono) ? null : telefono.Trim(),
            IsActive = true,
            CreatedAt = Fechas.Ahora
        };

        // El hash se calcula con PasswordHasher de .NET Core Identity (PBKDF2).
        cuenta.PasswordHash = _hasher.HashPassword(cuenta, password);

        cuenta.UserRoles.Add(new UserRoles
        {
            Role = rolEntidad,
            AssignedAt = Fechas.Ahora
        });

        await _usuarios.AgregarAsync(cuenta, cancellationToken);

        return cuenta;
    }
}
