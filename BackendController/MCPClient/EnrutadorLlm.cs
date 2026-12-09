using System.Text.Json;
using System.Text.Json.Nodes;
using BackendController.Configuracion;
using Microsoft.Extensions.Options;
using Modelo.Dtos;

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
    private const int MaxMensajesHistorial = 10;

    // Herramientas que cambian datos y palabras con las que el LLM "afirma" haber cambiado algo.
    private static readonly HashSet<string> HerramientasDeEscritura =
        ["crear_coche", "actualizar_coche", "actualizar_precio", "eliminar_coche"];
    private static readonly string[] VerbosDeCambio =
        ["he creado", "se ha creado", "creado correctamente", "he actualizado", "se ha actualizado",
         "actualizado correctamente", "he modificado", "se ha modificado", "he cambiado", "se ha cambiado",
         "he eliminado", "se ha eliminado", "eliminado correctamente", "he borrado", "se ha borrado"];   // últimos 10 mensajes: contexto suficiente sin alargar mucho el prompt

    public string Nombre => "LLM";

    public async Task<ResultadoEnrutador?> ResolverAsync(string pregunta, IReadOnlyList<MensajeChat> historial, CancellationToken ct = default)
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

        // Memoria de la conversación: sistema + mensajes anteriores + pregunta actual.
        // Así, si el usuario responde "sí" a una pregunta del chatbot, el LLM sabe a qué se refiere.
        var mensajes = new JsonArray { new JsonObject { ["role"] = "system", ["content"] = instrucciones } };
        foreach (var anterior in historial.TakeLast(MaxMensajesHistorial))
        {
            var rol = anterior.Rol == "assistant" ? "assistant" : "user";
            var texto = anterior.Texto.Length > 1500 ? anterior.Texto[..1500] : anterior.Texto;
            mensajes.Add(new JsonObject { ["role"] = rol, ["content"] = texto });
        }
        mensajes.Add(new JsonObject { ["role"] = "user", ["content"] = pregunta });
        var usadas = new List<string>();
        var yaInsistido = false;   // solo se insiste una vez en que use herramientas

        for (var vuelta = 0; vuelta < MaxVueltas; vuelta++)
        {
            var peticion = new JsonObject
            {
                ["model"] = llm.Modelo,
                ["messages"] = mensajes.DeepClone(),
                ["tools"] = tools.DeepClone(),
                ["stream"] = false,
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

            // A veces el modelo devuelve un mensaje VACÍO (ni texto ni herramientas): le pedimos que conteste.
            if ((llamadas is null || llamadas.Count == 0) &&
                string.IsNullOrWhiteSpace(mensaje["content"]?.GetValue<string>()) &&
                vuelta < MaxVueltas - 1)
            {
                log.LogWarning("Respuesta vacía del LLM; se reintenta.");
                mensajes.Add(new JsonObject
                {
                    ["role"] = "user",
                    ["content"] = "No has respondido. Usa la herramienta adecuada si hace falta y contesta a mi última petición."
                });
                continue;
            }

            if (llamadas is null || llamadas.Count == 0)
            {
                // 4) Sin más llamadas: es la respuesta final en lenguaje natural.
                var texto = (mensaje["content"]?.GetValue<string>() ?? string.Empty).Trim();

                // Da cifras sin haber consultado NADA: casi seguro que se las ha inventado.
                // Le insistimos una vez en que use una herramienta antes de responder.
                if (usadas.Count == 0 && DaDatos(texto) && !yaInsistido && vuelta < MaxVueltas - 1)
                {
                    yaInsistido = true;
                    log.LogWarning("El LLM dio datos sin usar herramientas; se le pide que consulte la BD: {Texto}", texto);
                    mensajes.Add(new JsonObject
                    {
                        ["role"] = "user",
                        ["content"] = "No has consultado la base de datos. Usa ahora la herramienta MCP adecuada para mi última " +
                                      "pregunta y responde SOLO con los datos que te devuelva."
                    });
                    continue;
                }

                texto = texto.Replace("**", "");   // el WPF muestra texto plano, no Markdown
                if (texto.Length == 0)
                    texto = "No he podido procesar la petición. Prueba a reformularla o a pulsar \"Nueva conversación\".";
                return new ResultadoEnrutador(VerificarAfirmaciones(texto, usadas), usadas);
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
    /// VIGILANTE ANTI-ALUCINACIONES. Un LLM puede "decir" que ha guardado un cambio sin haber
    /// llamado a ninguna herramienta (nos pasó en las pruebas). Si la respuesta afirma un cambio
    /// pero no se ejecutó ninguna herramienta de escritura, avisamos al usuario: los datos NO cambiaron.
    /// </summary>
    private string VerificarAfirmaciones(string texto, IReadOnlyList<string> usadas)
    {
        // Ni siquiera tras insistir ha consultado la BD: avisamos de que las cifras no están comprobadas.
        if (usadas.Count == 0 && DaDatos(texto))
            texto = "⚠ Aviso: esta respuesta no se ha comprobado con ninguna herramienta MCP; " +
                    "las cifras pueden no ser correctas.\n\n" + texto;

        var afirmaCambio = VerbosDeCambio.Any(v => texto.Contains(v, StringComparison.OrdinalIgnoreCase));
        var escribio = usadas.Any(HerramientasDeEscritura.Contains);
        if (!afirmaCambio || escribio) return texto;

        log.LogWarning("El LLM afirmó un cambio sin usar herramientas de escritura: {Texto}", texto);
        return "⚠ Aviso: en esta respuesta no se ha ejecutado ninguna herramienta de escritura. " +
               "Si se refiere a un cambio de un mensaje anterior, compruébalo en el Master; " +
               "si no, los datos NO se han modificado.\n\n" + texto;
    }

    /// <summary>¿La respuesta contiene cifras (precios, cantidades...)? Entonces deberían venir de una herramienta.</summary>
    private static bool DaDatos(string texto) => texto.Any(char.IsDigit);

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
