using System.ComponentModel.DataAnnotations;

namespace GimnasioApi.Dtos.Common;

/// <summary>
/// Parametros de paginacion comunes a los listados.
///
/// Los valores fuera de rango se rechazan con 400 y un mensaje por campo, en
/// lugar de corregirse en silencio: si el cliente pide una pagina 0 o 5000
/// registros, conviene que sepa que su peticion era incorrecta.
/// </summary>
public class PaginacionQuery
{
    /// <summary>Tamaño maximo de pagina admitido, para no devolver tablas completas.</summary>
    public const int TamanoMaximo = 100;

    /// <summary>Numero de pagina, empezando en 1.</summary>
    [Range(1, int.MaxValue, ErrorMessage = "La pagina debe ser mayor o igual a 1.")]
    public int Page { get; set; } = 1;

    /// <summary>Cantidad de registros por pagina (entre 1 y 100).</summary>
    [Range(1, TamanoMaximo, ErrorMessage = "El tamaño de pagina debe estar entre 1 y 100.")]
    public int PageSize { get; set; } = 20;

    /// <summary>Registros que se deben omitir para llegar a la pagina pedida.</summary>
    public int Skip => (Page - 1) * PageSize;
}
