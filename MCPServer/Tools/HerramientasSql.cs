using System.ComponentModel;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;
using MySqlConnector;
using Repositorio.Configuracion;

namespace MCPServer.Tools;

/// <summary>
/// Herramientas para preguntas "libres" que no cubren las herramientas de HerramientasCoches.
///
/// Es lo que el profesor anotó como "information_schema":
///   1. obtener_esquema  -> el LLM lee de INFORMATION_SCHEMA qué columnas y tipos tiene la tabla.
///   2. consulta_sql     -> con ese conocimiento, el LLM escribe un SELECT y lo ejecuta.
///
/// SEGURIDAD (dejar que un LLM escriba SQL es peligroso):
///   - Solo una sentencia, que empiece por SELECT o WITH.
///   - Lista negra de palabras (INSERT, DROP, SLEEP...) y prohibida la tabla usuarios (hashes).
///   - Transacción READ ONLY: aunque algo se colara, MySQL rechazaría cualquier escritura.
///   - Máximo 50 filas y 10 segundos.
/// </summary>
[McpServerToolType]
public static partial class HerramientasSql
{
    private const int MaxFilas = 50;

    [McpServerTool(Name = "obtener_esquema"),
     Description("Devuelve las columnas de la tabla 'coches' (nombre, tipo y significado) leídas de INFORMATION_SCHEMA. Úsala antes de consulta_sql.")]
    public static async Task<string> ObtenerEsquema(IOptions<PersistenciaOptions> opciones, CancellationToken ct = default)
    {
        await using var cn = new MySqlConnection(opciones.Value.CadenaConexion);
        await cn.OpenAsync(ct);

        const string sql = """
            SELECT COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE
            FROM information_schema.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE() AND LOWER(TABLE_NAME) = 'coches'
            ORDER BY ORDINAL_POSITION
            """;

        await using var cmd = new MySqlCommand(sql, cn);
        await using var lector = await cmd.ExecuteReaderAsync(ct);

        var sb = new StringBuilder("Tabla coches (MySQL). Columnas:\n");
        while (await lector.ReadAsync(ct))
        {
            var columna = lector.GetString(0);
            sb.AppendLine($"- {columna} {lector.GetString(1)}{(lector.GetString(2) == "YES" ? " NULL" : "")}{Significado(columna)}");
        }
        sb.AppendLine("Precio en dólares (MSRP). Consumo en millas por galón (más alto = más eficiente). Textos en inglés (p. ej. Carroceria 'Sedan').");
        return sb.ToString();
    }

    [McpServerTool(Name = "consulta_sql"),
     Description("Ejecuta UNA consulta SELECT de MySQL de solo lectura sobre la tabla 'coches' y devuelve como máximo 50 filas. " +
                 "Úsala solo si ninguna otra herramienta sirve, y consulta antes obtener_esquema.")]
    public static async Task<string> ConsultaSql(
        IOptions<PersistenciaOptions> opciones,
        [Description("Una única sentencia SELECT de MySQL, por ejemplo: SELECT Marca, AVG(Precio) FROM coches GROUP BY Marca")] string sql,
        CancellationToken ct = default)
    {
        var (valida, motivo) = Validar(sql);
        if (valida is null) return $"Consulta rechazada: {motivo}";

        // Pooling=false: la sesión READ ONLY no debe "contagiar" a una conexión del pool
        // que luego reutilizaría EF para escribir (crear_coche, eliminar_coche...).
        var cadena = new MySqlConnectionStringBuilder(opciones.Value.CadenaConexion) { Pooling = false }.ConnectionString;
        await using var cn = new MySqlConnection(cadena);
        await cn.OpenAsync(ct);

        await using (var soloLectura = new MySqlCommand("SET SESSION TRANSACTION READ ONLY", cn))
            await soloLectura.ExecuteNonQueryAsync(ct);
        await using var transaccion = await cn.BeginTransactionAsync(ct);

        // La envolvemos en una subconsulta para imponer el LIMIT sin tocar la del LLM.
        await using var cmd = new MySqlCommand($"SELECT * FROM ({valida}) AS consulta LIMIT {MaxFilas}", cn, transaccion)
        {
            CommandTimeout = 10
        };

        try
        {
            await using var lector = await cmd.ExecuteReaderAsync(ct);
            var columnas = Enumerable.Range(0, lector.FieldCount).Select(lector.GetName).ToList();

            var sb = new StringBuilder(string.Join(" | ", columnas)).AppendLine();
            var filas = 0;
            while (await lector.ReadAsync(ct))
            {
                var valores = Enumerable.Range(0, lector.FieldCount)
                    .Select(i => lector.IsDBNull(i) ? "NULL" : Convert.ToString(lector.GetValue(i)));
                sb.AppendLine(string.Join(" | ", valores));
                filas++;
            }
            return filas == 0 ? "La consulta no devuelve filas." : $"{filas} fila(s):\n{sb}";
        }
        catch (MySqlException ex)
        {
            // Devolvemos el error como texto para que el LLM pueda corregir su SQL y reintentar.
            return $"Error de MySQL: {ex.Message}";
        }
    }

    /// <summary>Devuelve la consulta limpia, o null y el motivo si no es aceptable.</summary>
    internal static (string? Sql, string Motivo) Validar(string sql)
    {
        var limpia = sql.Trim().TrimEnd(';').Trim();

        if (limpia.Contains(';'))
            return (null, "solo se permite una sentencia.");
        if (!EmpiezaPorSelect().IsMatch(limpia))
            return (null, "solo se permiten consultas SELECT.");
        if (PalabrasProhibidas().IsMatch(limpia))
            return (null, "contiene operaciones o tablas no permitidas.");

        return (limpia, string.Empty);
    }

    // [GeneratedRegex]: el compilador genera el código de la regex (más rápida, sin reflexión).
    [GeneratedRegex(@"^\s*(select|with)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EmpiezaPorSelect();

    [GeneratedRegex(@"\b(insert|update|delete|drop|alter|create|truncate|replace|grant|revoke|rename|call|handler|lock|load_file|outfile|dumpfile|sleep|benchmark|usuarios|mysql|information_schema|performance_schema)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex PalabrasProhibidas();

    private static string Significado(string columna) => columna switch
    {
        "PotenciaHp" => "  (caballos)",
        "ConsumoCarretera" => "  (MPG carretera)",
        "ConsumoCiudad" => "  (MPG ciudad)",
        "Precio" => "  (dólares)",
        "Anio" => "  (año del modelo)",
        "Tamanio" => "  (Compact, Midsize, Large)",
        "Carroceria" => "  (Sedan, Coupe, 4dr SUV...)",
        _ => string.Empty
    };
}
