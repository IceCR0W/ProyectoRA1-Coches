using System.Text.Json;
using System.Text.Json.Nodes;
using BackendController.Configuracion;
using Microsoft.Extensions.Options;

namespace BackendController.MCPClient;

/// <summary>
/// ENRUTADOR BASADO EN UN LLM (Ollama en local, modelo qwen2.5:7b por defecto).
///
/// Bucle de "tool calling":
///   1. Enviamos al LLM la pregunta + la lista de herramientas MCP (nombre, descripción, JSON Schema).
///   2. El LLM responde pidiendo llamar a una herramienta con ciertos argumentos.
///   3. Nosotros la ejecutamos a través del CLIENTE MCP y le devolvemos el resultado.
///   4. Se repite hasta que el LLM responde con texto final (máximo 5 vueltas).
///
/// El LLM nunca toca la base de datos: solo DECIDE qué herramienta usar.
/// Quien ejecuta es siempre el servidor MCP.
/// </summary>
public sealed class EnrutadorLlm(
    HttpClient http,
    ClienteMcp mcp,
    IOptionsMonitor<McpOptions> opciones,
    ILogger<EnrutadorLlm> log) : IEnrutador
{
    private const int MaxVueltas = 5;

    public string Nombre => "LLM";

    public async Task<ResultadoEnrutador?> ResolverAsync(string pregunta, CancellationToken ct = default)
    {
        var llm = opciones.CurrentValue.Llm;

        // 1) Herramientas del servidor MCP traducidas al formato "tools" de la API de Ollama.
        var herramientas = await mcp.ListarHerramientasAsync(ct);
        var tools = new JsonArray(herramientas.Select(h => (JsonNode)new JsonObject
        {
            ["type"] = "function",
            ["function"] = new JsonObject
            {
                ["name"] = h.Name,
                ["description"] = h.Description,
                ["parameters"] = JsonNode.Parse(h.JsonSchema.GetRawText())
            }
        }).ToArray());

        // 2) Mensaje de sistema: lo pedimos al propio servidor MCP (primitiva "prompt").
        var instrucciones = await mcp.ObtenerPromptAsync("asistente_coches", ct);

        var mensajes = new JsonArray
        {
            new JsonObject { ["role"] = "system", ["content"] = instrucciones },
            new JsonObject { ["role"] = "user", ["content"] = pregunta }
        };
        var usadas = new List<string>();

        for (var vuelta = 0; vuelta < MaxVueltas; vuelta++)
        {
            var peticion = new JsonObject
            {
                ["model"] = llm.Modelo,
                ["messages"] = mensajes.DeepClone(),
                ["tools"] = tools.DeepClone(),
                ["stream"] = false,
                ["keep_alive"] = "30m",
                ["options"] = new JsonObject { ["temperature"] = 0 }   // respuestas lo más deterministas posible
            };

            using var respuesta = await http.PostAsJsonAsync("api/chat", peticion, ct);
            if (!respuesta.IsSuccessStatusCode)
                throw new InvalidOperationException(
                    $"Ollama respondió {(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync(ct)}");

            var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonObject>(ct)
                         ?? throw new InvalidOperationException("Respuesta vacía de Ollama.");
            var mensaje = cuerpo["message"]?.AsObject()
                          ?? throw new InvalidOperationException("La respuesta de Ollama no tiene 'message'.");

            var llamadas = mensaje["tool_calls"]?.AsArray();
            if (llamadas is null || llamadas.Count == 0)
            {
                // 4) Sin más llamadas: es la respuesta final en lenguaje natural.
                var texto = mensaje["content"]?.GetValue<string>() ?? string.Empty;
                return new ResultadoEnrutador(texto.Trim(), usadas);
            }

            // 3) El LLM quiere usar herramientas: las ejecutamos vía MCP y le pasamos los resultados.
            mensajes.Add(mensaje.DeepClone());
            foreach (var llamada in llamadas)
            {
                var funcion = llamada?["function"];
                var nombre = funcion?["name"]?.GetValue<string>() ?? string.Empty;
                var argumentos = ConvertirArgumentos(funcion?["arguments"]);

                log.LogInformation("LLM -> herramienta {Herramienta} {Argumentos}", nombre, funcion?["arguments"]?.ToJsonString());

                string resultado;
                try
                {
                    resultado = await mcp.LlamarAsync(nombre, argumentos, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    resultado = $"Error al ejecutar {nombre}: {ex.Message}";
                }

                usadas.Add(nombre);
                mensajes.Add(new JsonObject { ["role"] = "tool", ["tool_name"] = nombre, ["content"] = resultado });
            }
        }

        return new ResultadoEnrutador("No he podido completar la respuesta en un número razonable de pasos.", usadas);
    }

    /// <summary>
    /// Los argumentos llegan como objeto JSON (o, con algunos modelos, como texto con JSON).
    /// Los convertimos a diccionario para el cliente MCP.
    /// </summary>
    private static Dictionary<string, object?> ConvertirArgumentos(JsonNode? nodo)
    {
        if (nodo is JsonValue valor && valor.TryGetValue<string>(out var texto))
            nodo = string.IsNullOrWhiteSpace(texto) ? null : JsonNode.Parse(texto);

        var resultado = new Dictionary<string, object?>();
        if (nodo is not JsonObject objeto) return resultado;

        foreach (var (clave, contenido) in objeto)
            resultado[clave] = contenido is null ? null : JsonSerializer.Deserialize<JsonElement>(contenido.ToJsonString());

        return resultado;
    }
}
