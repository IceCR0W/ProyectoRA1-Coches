using Microsoft.Extensions.Configuration;

namespace ClienteApi;

/// <summary>
/// Configuración de los clientes (sección "Api" de su appsettings.json),
/// con el mismo patrón Options que el backend: JSON -> clase tipada.
/// </summary>
public class ApiOptions
{
    public const string Seccion = "Api";

    /// <summary>Dirección del BackendController.</summary>
    public string Url { get; set; } = "http://localhost:5080";

    /// <summary>Euros por dólar, para mostrar precios en euros en el editor.</summary>
    public decimal EurPorUsd { get; set; } = 0.86m;

    /// <summary>Lee appsettings.json de la carpeta del ejecutable.</summary>
    public static ApiOptions Cargar()
    {
        var configuracion = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .Build();

        return configuracion.GetSection(Seccion).Get<ApiOptions>() ?? new ApiOptions();
    }
}
