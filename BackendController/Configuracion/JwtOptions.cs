using System.ComponentModel.DataAnnotations;

namespace BackendController.Configuracion;

/// <summary>Sección "Jwt" de appsettings.json (patrón Options).</summary>
public class JwtOptions
{
    public const string Seccion = "Jwt";

    /// <summary>Clave secreta para FIRMAR los tokens (HMAC-SHA256 exige 32+ bytes).</summary>
    [Required, MinLength(32)]
    public string Clave { get; set; } = string.Empty;

    /// <summary>Quién emite el token (claim "iss").</summary>
    [Required]
    public string Emisor { get; set; } = string.Empty;

    /// <summary>Para quién es el token (claim "aud").</summary>
    [Required]
    public string Audiencia { get; set; } = string.Empty;

    /// <summary>Caducidad del token (claim "exp").</summary>
    [Range(1, 1440)]
    public int MinutosExpiracion { get; set; } = 60;
}

/// <summary>Sección "Dataset": dónde está el CSV de Kaggle.</summary>
public class DatasetOptions
{
    public const string Seccion = "Dataset";

    [Required]
    public string RutaCsv { get; set; } = "Datos/data.csv";

    /// <summary>Ruta absoluta (las relativas se resuelven junto al ejecutable).</summary>
    public string RutaAbsoluta =>
        Path.IsPathRooted(RutaCsv) ? RutaCsv : Path.Combine(AppContext.BaseDirectory, RutaCsv);
}

/// <summary>
/// Sección "Mcp": chatbot en lenguaje natural.
/// El enunciado pide que el mecanismo de enrutamiento se elija en el fichero de configuración.
/// </summary>
public class McpOptions
{
    public const string Seccion = "Mcp";

    /// <summary>Reglas | Llm | Hibrido (reglas primero y, si ninguna encaja, LLM).</summary>
    public ModoEnrutador Enrutador { get; set; } = ModoEnrutador.Hibrido;

    /// <summary>Ruta al MCPServer.dll compilado (relativa a la carpeta del proyecto BackendController).</summary>
    [Required]
    public string RutaServidor { get; set; } = "../MCPServer/bin/Debug/net10.0/MCPServer.dll";

    public LlmOptions Llm { get; set; } = new();
}

public enum ModoEnrutador { Reglas, Llm, Hibrido }

/// <summary>Sección "Mcp:Llm": dónde está el modelo de lenguaje (Ollama).</summary>
public class LlmOptions
{
    public string Url { get; set; } = "http://localhost:11434";
    public string Modelo { get; set; } = "qwen2.5:7b";

    /// <summary>Un modelo local puede tardar: damos margen.</summary>
    [Range(5, 600)]
    public int TimeoutSegundos { get; set; } = 120;
}
