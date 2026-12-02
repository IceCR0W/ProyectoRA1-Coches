using System.Globalization;
using Modelo.Entidades;
using Modelo.Utilidades;

namespace MCPServer.Tools;

/// <summary>
/// Las herramientas devuelven TEXTO legible: lo puede mostrar directamente
/// el enrutador de reglas, y el LLM lo entiende sin problema para redactar su respuesta.
/// </summary>
internal static class Formato
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>
    /// Euros por dólar (sección "Unidades" de appsettings.json). Los datos del dataset están en
    /// dólares y MPG (mercado de EE. UU.); NO se modifican: solo se muestran también en unidades españolas.
    /// </summary>
    public static decimal EurPorUsd
    {
        get => Unidades.EurPorUsd;
        set => Unidades.EurPorUsd = value;
    }

    // Las unidades españolas van PRIMERO: el LLM tiende a copiar la primera cifra que ve.

    /// <summary>"30.100 € (35.000 $)"</summary>
    public static string Dinero(decimal dolares) =>
        $"{Unidades.UsdAEur(dolares).ToString("N0", Es)} € ({dolares.ToString("N0", Es)} $)";

    /// <summary>"5,2 L/100 km (45 MPG)"</summary>
    public static string Consumo(int mpg) =>
        mpg <= 0 ? "consumo desconocido" : $"{Unidades.MpgAL100(mpg).ToString("0.0", Es)} L/100 km ({mpg} MPG)";

    public static string Coche(Coche c) =>
        $"#{c.Id} {c.Marca} {c.ModeloCoche} ({c.Anio}) · " +
        $"{(c.PotenciaHp is null ? "potencia desconocida" : c.PotenciaHp + " CV")} · " +
        $"{c.Carroceria ?? "-"} · carretera {Consumo(c.ConsumoCarretera)} · {Dinero(c.Precio)}";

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
