namespace GimnasioApi.Security;

/// <summary>
/// Claims propios que la API agrega al JWT. Llevar el SocioId y el
/// EntrenadorId dentro del token permite validar la propiedad de un recurso
/// sin consultar la base de datos en cada peticion.
/// </summary>
public static class ClaimsApp
{
    /// <summary>Identificador del perfil de socio asociado al usuario.</summary>
    public const string SocioId = "socioId";

    /// <summary>Identificador del perfil de entrenador asociado al usuario.</summary>
    public const string EntrenadorId = "entrenadorId";
}
