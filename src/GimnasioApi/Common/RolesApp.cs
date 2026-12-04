namespace GimnasioApi.Common;

/// <summary>
/// Nombres de los roles tal como estan sembrados en la tabla dbo.Roles.
/// Se centralizan como constantes para que los atributos [Authorize] no
/// dependan de cadenas escritas a mano en cada controlador.
/// </summary>
public static class RolesApp
{
    public const string Admin = "ADMIN";
    public const string Entrenador = "ENTRENADOR";
    public const string Socio = "SOCIO";

    /// <summary>Roles del personal del gimnasio (pueden operar sobre varios socios).</summary>
    public const string AdminOEntrenador = Admin + "," + Entrenador;
}
