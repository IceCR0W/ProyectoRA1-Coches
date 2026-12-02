using System.Diagnostics;
using BackendController.Configuracion;
using Microsoft.Extensions.Options;
using Modelo.Dtos;

namespace BackendController.MCPClient;

/// <summary>
/// Orquesta la pregunta del chatbot: monta la cadena de enrutadores según
/// "Mcp:Enrutador" en appsettings.json y devuelve la primera respuesta.
///
///   Reglas  -> [Reglas]
///   Llm     -> [LLM]
///   Hibrido -> [Reglas, LLM]: lo que encaja en una regla va por reglas; el resto, al LLM.
///
/// Usa IOptionsMonitor: si editas appsettings.json con la API arrancada,
/// el cambio de enrutador se aplica en la siguiente pregunta, sin reiniciar.
/// </summary>
public sealed class ServicioChat(
    EnrutadorReglas reglas,
    EnrutadorLlm llm,
    IOptionsMonitor<McpOptions> opciones,
    ILogger<ServicioChat> log)
{
    public async Task<RespuestaChat> PreguntarAsync(string pregunta, IReadOnlyList<MensajeChat>? historial = null, CancellationToken ct = default)
    {
        historial ??= [];
        var cronometro = Stopwatch.StartNew();
        var modo = opciones.CurrentValue.Enrutador;

        IEnrutador[] cadena = modo switch
        {
            ModoEnrutador.Reglas => [reglas],
            ModoEnrutador.Llm => [llm],
            _ => [reglas, llm]
        };

        foreach (var enrutador in cadena)
        {
            var resultado = await enrutador.ResolverAsync(pregunta, historial, ct);
            if (resultado is null) continue;

            log.LogInformation("Pregunta '{Pregunta}' resuelta por {Ruta} con {Herramientas}",
                pregunta, enrutador.Nombre, string.Join(", ", resultado.Herramientas));

            return new RespuestaChat(resultado.Texto, enrutador.Nombre, resultado.Herramientas, cronometro.ElapsedMilliseconds);
        }

        return new RespuestaChat(
            "No he entendido la pregunta con las reglas definidas. Prueba con frases como " +
            "'¿Cuántos coches hay de BMW?' o activa el enrutador Llm o Hibrido en appsettings.json.",
            "Ninguna", [], cronometro.ElapsedMilliseconds);
    }
}
