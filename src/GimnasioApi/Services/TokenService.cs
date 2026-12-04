using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GimnasioApi.Common;
using GimnasioApi.Configurations;
using GimnasioApi.Models;
using GimnasioApi.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace GimnasioApi.Services;

/// <summary>Datos de un access token recien emitido.</summary>
public record AccessTokenGenerado(string Token, string JwtId, DateTime ExpiraEn);

/// <summary>
/// Datos de un refresh token recien emitido. El valor en claro solo se
/// devuelve una vez, al cliente; en la base de datos queda unicamente el hash.
/// </summary>
public record RefreshTokenGenerado(string TokenPlano, RefreshTokens Entidad);

/// <summary>
/// Emision de tokens. Se concentra aqui toda la criptografia para que los
/// demas servicios no manipulen claves ni algoritmos.
/// </summary>
public interface ITokenService
{
    /// <summary>Firma un JWT de acceso con los claims del usuario.</summary>
    AccessTokenGenerado GenerarAccessToken(
        Users usuario,
        IReadOnlyList<string> roles,
        int? socioId,
        int? entrenadorId);

    /// <summary>Genera un refresh token aleatorio y su registro para persistir.</summary>
    RefreshTokenGenerado GenerarRefreshToken(int userId, string jwtId, string? ip);

    /// <summary>Calcula el hash SHA-256 con el que se busca un refresh token.</summary>
    string CalcularHash(string tokenPlano);

    /// <summary>Minutos de vigencia configurados para el access token.</summary>
    int MinutosAccessToken { get; }
}

/// <inheritdoc />
public class TokenService : ITokenService
{
    private readonly JwtSettings _jwt;

    public TokenService(IOptions<JwtSettings> jwt) => _jwt = jwt.Value;

    public int MinutosAccessToken => _jwt.AccessTokenMinutes;

    public AccessTokenGenerado GenerarAccessToken(
        Users usuario,
        IReadOnlyList<string> roles,
        int? socioId,
        int? entrenadorId)
    {
        var jwtId = Guid.NewGuid().ToString("N");
        var emitidoEn = Fechas.AhoraUtc;
        var expiraEn = emitidoEn.AddMinutes(_jwt.AccessTokenMinutes);

        // Se usan los nombres cortos estandar (sub, unique_name, email, role).
        // El middleware de autenticacion los traduce a los ClaimTypes de .NET,
        // de modo que User.IsInRole y ClaimTypes.NameIdentifier funcionan.
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, usuario.UserId.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, usuario.UserName),
            new(JwtRegisteredClaimNames.Email, usuario.Email),
            new(JwtRegisteredClaimNames.Jti, jwtId),
            new(JwtRegisteredClaimNames.Iat,
                new DateTimeOffset(emitidoEn).ToUnixTimeSeconds().ToString(),
                ClaimValueTypes.Integer64)
        };

        foreach (var rol in roles)
        {
            claims.Add(new Claim("role", rol));
        }

        // Llevar el perfil dentro del token permite validar la propiedad de un
        // recurso sin ir a la base de datos en cada peticion.
        if (socioId.HasValue)
        {
            claims.Add(new Claim(ClaimsApp.SocioId, socioId.Value.ToString()));
        }

        if (entrenadorId.HasValue)
        {
            claims.Add(new Claim(ClaimsApp.EntrenadorId, entrenadorId.Value.ToString()));
        }

        var credenciales = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            notBefore: emitidoEn,
            expires: expiraEn,
            signingCredentials: credenciales);

        return new AccessTokenGenerado(
            new JwtSecurityTokenHandler().WriteToken(token),
            jwtId,
            expiraEn);
    }

    public RefreshTokenGenerado GenerarRefreshToken(int userId, string jwtId, string? ip)
    {
        // 64 bytes de entropia criptografica: no es adivinable por fuerza bruta.
        var bytes = RandomNumberGenerator.GetBytes(64);
        var tokenPlano = Base64UrlEncoder.Encode(bytes);

        var entidad = new RefreshTokens
        {
            UserId = userId,
            TokenHash = CalcularHash(tokenPlano),
            JwtId = jwtId,
            ExpiresAt = Fechas.AhoraUtc.AddDays(_jwt.RefreshTokenDays),
            CreatedAt = Fechas.AhoraUtc,
            CreatedByIp = ip
        };

        return new RefreshTokenGenerado(tokenPlano, entidad);
    }

    public string CalcularHash(string tokenPlano) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tokenPlano)));
}
