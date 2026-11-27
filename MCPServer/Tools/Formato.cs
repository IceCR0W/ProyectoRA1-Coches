using System.Globalization;
using Modelo.Entidades;

namespace MCPServer.Tools;

/// <summary>
/// Las herramientas devuelven TEXTO legible: lo puede mostrar directamente
/// el enrutador de reglas, y el LLM lo entiende sin problema para redactar su respuesta.
/// </summary>
internal static class Formato
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    public static string Dinero(decimal valor) => valor.ToString("N0", Es) + " $";

    public static string Coche(Coche c) =>
        $"#{c.Id} {c.Marca} {c.ModeloCoche} ({c.Anio}) · " +
        $"{(c.PotenciaHp is null ? "potencia desconocida" : c.PotenciaHp + " CV")} · " +
        $"{c.Carroceria ?? "-"} · {c.ConsumoCarretera} MPG carretera · {Dinero(c.Precio)}";

    public static string Lista(IEnumerable<Coche> coches, int total)
    {
        var lineas = coches.Select(Coche).ToList();
        if (lineas.Count == 0) return "No hay coches que cumplan esas condiciones.";

        var cabecera = total > lineas.Count
            ? $"Mostrando {lineas.Count} de {total} coches:"
            : $"{total} coche(s):";
        return cabecera + Environment.NewLine + string.Join(Environment.NewLine, lineas);
    }

    /// <summary>Comparación "amable" de marcas: "mercedes" encuentra "Mercedes-Benz".</summary>
    public static bool CoincideMarca(Coche c, string? marca) =>
        string.IsNullOrWhiteSpace(marca) ||
        c.Marca.Contains(marca.Trim(), StringComparison.OrdinalIgnoreCase);

    public static bool CoincideTexto(string? valor, string? filtro) =>
        string.IsNullOrWhiteSpace(filtro) ||
        (valor ?? string.Empty).Contains(filtro.Trim(), StringComparison.OrdinalIgnoreCase);
}
