namespace GimnasioApi.Common;

/// <summary>
/// Origen unico de la fecha y hora del sistema.
///
/// Existe para no mezclar husos horarios dentro de una misma columna. El
/// script del docente declara los valores por defecto de las columnas de
/// dominio con <c>SYSDATETIME()</c>, que devuelve la hora **local** del
/// servidor. Si la aplicacion escribiera en esas mismas columnas usando
/// <c>DateTime.UtcNow</c>, las filas creadas por el script y las creadas por
/// la API quedarian desfasadas (cinco horas en Peru).
///
/// Por eso se distingue de forma explicita:
///   - <see cref="Ahora"/>    para las columnas cuyo DEFAULT es SYSDATETIME().
///   - <see cref="AhoraUtc"/> para los refresh tokens y los claims del JWT,
///     donde el estandar exige UTC.
///
/// Ademas se truncan los milisegundos, porque las columnas son DATETIME2(0):
/// asi el valor que queda en memoria es el mismo que el que guarda SQL Server,
/// que de otro modo redondearia al segundo mas proximo.
/// </summary>
public static class Fechas
{
    /// <summary>Hora local del servidor, equivalente a <c>SYSDATETIME()</c>.</summary>
    public static DateTime Ahora => TruncarASegundos(DateTime.Now);

    /// <summary>Hora UTC, equivalente a <c>SYSUTCDATETIME()</c>.</summary>
    public static DateTime AhoraUtc => TruncarASegundos(DateTime.UtcNow);

    /// <summary>Fecha local de hoy, equivalente a <c>CONVERT(date, SYSDATETIME())</c>.</summary>
    public static DateOnly Hoy => DateOnly.FromDateTime(DateTime.Today);

    /// <summary>Descarta los milisegundos para encajar con DATETIME2(0).</summary>
    public static DateTime TruncarASegundos(DateTime valor) =>
        new(valor.Year, valor.Month, valor.Day, valor.Hour, valor.Minute, valor.Second, valor.Kind);
}
