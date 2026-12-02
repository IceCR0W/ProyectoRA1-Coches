using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Modelo.Dtos;

namespace BackendController.MCPClient;

/// <summary>
/// ENRUTADOR BASADO EN REGLAS.
/// Cada regla es una expresión regular escrita a mano + la herramienta MCP que le
/// corresponde + cómo sacar los argumentos de los grupos capturados.
///
/// Ventajas frente al LLM: instantáneo, gratis y 100% predecible.
/// Inconveniente: solo entiende las frases que hemos previsto.
/// </summary>
public sealed class EnrutadorReglas(ClienteMcp mcp) : IEnrutador
{
    public string Nombre => "Reglas";

    private sealed record Regla(Regex Patron, string Herramienta, Func<Match, Dictionary<string, object?>> Argumentos);

    private const RegexOptions Opciones = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    // Las preguntas se normalizan antes (minúsculas, sin tildes ni ¿?¡!), por eso los patrones no llevan tildes.
    private static readonly Regla[] Reglas =
    [
        // "¿Cuántos coches hay?"  /  "¿Cuántos coches hay de BMW?"  /  "número de coches de la marca Audi"
        new(new Regex(@"^(cuantos|numero de|total de) coches( hay)?( (de|del|de la marca) (?<marca>.+?))?( hay)?$", Opciones),
            "contar_coches",
            m => Args(("marca", Grupo(m, "marca")))),

        // "precio medio"  /  "¿cuál es el precio medio de los coches de Ferrari?"
        new(new Regex(@"^(cual es el )?precio (medio|promedio)( de (los )?(coches )?(de )?(la marca )?(?<marca>.+?))?$", Opciones),
            "estadisticas_precio",
            m => Args(("marca", Grupo(m, "marca")))),

        // "los 5 coches más caros de Porsche"  /  "el coche más potente"  /  "los coches más baratos"
        new(new Regex(@"^(cual es |cuales son |dame |muestrame )?(el|los) (?<n>\d+ )?coches? mas (?<criterio>caros?|baratos?|potentes?|populares?|eficientes?)( de (la marca )?(?<marca>.+?))?$", Opciones),
            "ranking_coches",
            m =>
            {
                var criterio = m.Groups["criterio"].Value;
                var (campo, ascendente) = criterio.StartsWith("barat") ? ("precio", true)
                    : criterio.StartsWith("potent") ? ("potencia", false)
                    : criterio.StartsWith("popular") ? ("popularidad", false)
                    : criterio.StartsWith("eficient") ? ("consumo", false)
                    : ("precio", false);
                var limite = int.TryParse(m.Groups["n"].Value.Trim(), out var n) ? n
                    : m.Value.Contains(" coches ") ? 5 : 1;   // "el coche" = 1; "los coches" = 5
                return Args(("criterio", campo), ("ascendente", ascendente), ("marca", Grupo(m, "marca")), ("limite", limite));
            }),

        // "busca coches de Tesla"  /  "muéstrame los coches de la marca Lamborghini"
        new(new Regex(@"^(busca|buscar|muestra|muestrame|lista|listar|ensename)( los)? coches (de )?(la marca )?(?<marca>.+?)$", Opciones),
            "buscar_coches",
            m => Args(("marca", Grupo(m, "marca")))),

        // "muéstrame el coche 23830"  /  "ver el coche con id 15"
        new(new Regex(@"^(dame|muestra|muestrame|ver|ensename|detalle de)( el)? coche (con id |numero |#)?(?<id>\d+)$", Opciones),
            "obtener_coche",
            m => Args(("id", int.Parse(m.Groups["id"].Value)))),

        // "elimina el coche 23830"  /  "borra el coche con id 15"
        new(new Regex(@"^(borra|elimina|borrar|eliminar)( el)? coche (con id |numero |#)?(?<id>\d+)$", Opciones),
            "eliminar_coche",
            m => Args(("id", int.Parse(m.Groups["id"].Value)))),

        // "cambia el precio del coche 23830 a 39999"
        new(new Regex(@"^(cambia|actualiza|pon|modifica) el precio del coche (con id |#)?(?<id>\d+) a (?<precio>[\d\.,]+)( ?(\$|dolares|euros))?$", Opciones),
            "actualizar_precio",
            m => Args(("id", int.Parse(m.Groups["id"].Value)), ("precio", Precio(m.Groups["precio"].Value))))
    ];

    // Las reglas no usan el historial: cada expresión regular mira solo la frase actual.
    public async Task<ResultadoEnrutador?> ResolverAsync(string pregunta, IReadOnlyList<MensajeChat> historial, CancellationToken ct = default)
    {
        var texto = Normalizar(pregunta);

        foreach (var regla in Reglas)
        {
            var coincidencia = regla.Patron.Match(texto);
            if (!coincidencia.Success) continue;

            var respuesta = await mcp.LlamarAsync(regla.Herramienta, regla.Argumentos(coincidencia), ct);
            return new ResultadoEnrutador(respuesta, [regla.Herramienta]);
        }

        return null;   // ninguna regla encaja -> que lo intente el siguiente enrutador (LLM)
    }

    // ------------------------------------------------------------------ utilidades

    /// <summary>"¿Cuántos coches hay de BMW?" -> "cuantos coches hay de bmw"</summary>
    public static string Normalizar(string texto)
    {
        var sinTildes = new StringBuilder();
        foreach (var c in texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sinTildes.Append(c);

        // Quitamos signos de interrogación/exclamación y el punto FINAL
        // (no los puntos internos, que pueden ser de un precio como 45.000).
        var limpio = Regex.Replace(sinTildes.ToString(), @"[¿?¡!]", " ");
        return Regex.Replace(limpio, @"\s+", " ").Trim().TrimEnd('.').Trim();
    }

    private static string? Grupo(Match m, string nombre) =>
        m.Groups[nombre].Success && !string.IsNullOrWhiteSpace(m.Groups[nombre].Value)
            ? m.Groups[nombre].Value.Trim()
            : null;

    private static decimal Precio(string texto) =>
        decimal.Parse(texto.Replace(".", "").Replace(",", "."), CultureInfo.InvariantCulture);

    // Solo enviamos los argumentos que tienen valor; los demás usan su valor por defecto en el servidor.
    private static Dictionary<string, object?> Args(params (string Clave, object? Valor)[] pares) =>
        pares.Where(p => p.Valor is not null).ToDictionary(p => p.Clave, p => p.Valor);
}
