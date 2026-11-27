using System.ComponentModel;
using ModelContextProtocol.Server;
using Repositorio.Interfaces;

namespace MCPServer.Resources;

/// <summary>
/// RESOURCES: datos de SOLO LECTURA que el cliente puede leer por URI,
/// como si fueran ficheros. A diferencia de las tools, no ejecutan acciones.
/// </summary>
[McpServerResourceType]
public static class RecursosCoches
{
    [McpServerResource(UriTemplate = "coches://resumen", Name = "resumen_dataset", MimeType = "text/plain"),
     Description("Resumen del dataset de coches: total, marcas y rango de años.")]
    public static async Task<string> ResumenDataset(ICocheRepositorio repositorio, CancellationToken ct = default)
    {
        var coches = await repositorio.ObtenerTodosAsync(ct);
        if (coches.Count == 0) return "La base de datos está vacía. Importa el CSV de Kaggle.";

        var marcas = coches.Select(c => c.Marca).Distinct().OrderBy(m => m).ToList();
        return $"Dataset 'Car Features and MSRP' (Kaggle): {coches.Count} coches, {marcas.Count} marcas, " +
               $"años {coches.Min(c => c.Anio)}-{coches.Max(c => c.Anio)}.\nMarcas: {string.Join(", ", marcas)}";
    }
}
