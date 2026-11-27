using System.Globalization;
using System.Text;
using Modelo.Entidades;

namespace Repositorio.Importacion;

/// <summary>
/// Lee el CSV de Kaggle "Car Features and MSRP" (data.csv) y lo convierte en objetos Coche.
///
/// Cabecera original:
///   Make,Model,Year,Engine Fuel Type,Engine HP,Engine Cylinders,Transmission Type,
///   Driven_Wheels,Number of Doors,Market Category,Vehicle Size,Vehicle Style,
///   highway MPG,city mpg,Popularity,MSRP
///
/// Ojo: "Market Category" puede contener comas dentro de comillas
/// ("Factory Tuner,Luxury,High-Performance"), por eso no basta con Split(',').
/// </summary>
public static class LectorCsvCoches
{
    public static async Task<List<Coche>> LeerAsync(string ruta, CancellationToken ct = default)
    {
        using var lector = new StreamReader(ruta, Encoding.UTF8);

        var cabecera = await lector.ReadLineAsync(ct)
                       ?? throw new InvalidDataException("El CSV está vacío.");

        // Nombre de columna -> posición. Así no dependemos del orden de las columnas.
        var indices = DividirLinea(cabecera)
            .Select((nombre, i) => (nombre: nombre.Trim(), i))
            .ToDictionary(x => x.nombre, x => x.i, StringComparer.OrdinalIgnoreCase);

        int Col(string nombre) => indices.TryGetValue(nombre, out var i)
            ? i
            : throw new InvalidDataException($"Falta la columna '{nombre}' en el CSV.");

        int make = Col("Make"), model = Col("Model"), year = Col("Year"), fuel = Col("Engine Fuel Type"),
            hp = Col("Engine HP"), cyl = Col("Engine Cylinders"), trans = Col("Transmission Type"),
            wheels = Col("Driven_Wheels"), doors = Col("Number of Doors"), market = Col("Market Category"),
            size = Col("Vehicle Size"), style = Col("Vehicle Style"), hwy = Col("highway MPG"),
            city = Col("city mpg"), pop = Col("Popularity"), msrp = Col("MSRP");

        var coches = new List<Coche>();
        string? linea;
        while ((linea = await lector.ReadLineAsync(ct)) is not null)
        {
            if (string.IsNullOrWhiteSpace(linea)) continue;
            var v = DividirLinea(linea);

            coches.Add(new Coche
            {
                Marca = Recortar(v[make], 50) ?? "Desconocida",
                ModeloCoche = Recortar(v[model], 100) ?? "Desconocido",
                Anio = Entero(v[year]) ?? 0,
                Combustible = Recortar(v[fuel], 60),
                PotenciaHp = Entero(v[hp]),
                Cilindros = Entero(v[cyl]),
                Transmision = Recortar(v[trans], 30),
                Traccion = Recortar(v[wheels], 30),
                Puertas = Entero(v[doors]),
                CategoriaMercado = Recortar(v[market], 120),
                Tamanio = Recortar(v[size], 20),
                Carroceria = Recortar(v[style], 40),
                ConsumoCarretera = Entero(v[hwy]) ?? 0,
                ConsumoCiudad = Entero(v[city]) ?? 0,
                Popularidad = Entero(v[pop]) ?? 0,
                Precio = decimal.TryParse(v[msrp], NumberStyles.Any, CultureInfo.InvariantCulture, out var p) ? p : 0m
            });
        }

        return coches;
    }

    /// <summary>Divide una línea CSV respetando los campos entre comillas.</summary>
    private static List<string> DividirLinea(string linea)
    {
        var campos = new List<string>();
        var actual = new StringBuilder();
        var entreComillas = false;

        for (var i = 0; i < linea.Length; i++)
        {
            var c = linea[i];
            if (c == '"')
            {
                // "" dentro de comillas = una comilla literal
                if (entreComillas && i + 1 < linea.Length && linea[i + 1] == '"') { actual.Append('"'); i++; }
                else entreComillas = !entreComillas;
            }
            else if (c == ',' && !entreComillas)
            {
                campos.Add(actual.ToString());
                actual.Clear();
            }
            else actual.Append(c);
        }
        campos.Add(actual.ToString());
        return campos;
    }

    // En el CSV los enteros vienen como "335.0"; vacío o "N/A" = sin dato (null).
    private static int? Entero(string texto) =>
        double.TryParse(texto, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? (int)Math.Round(d) : null;

    private static string? Recortar(string texto, int max)
    {
        texto = texto.Trim();
        if (texto.Length == 0 || texto.Equals("N/A", StringComparison.OrdinalIgnoreCase)) return null;
        return texto.Length <= max ? texto : texto[..max];
    }
}
