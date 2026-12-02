using Modelo.Dtos;

namespace BackendController.MCPClient;

/// <summary>
/// Un enrutador decide QUÉ herramienta MCP usar para una pregunta en lenguaje natural.
/// Devuelve null si no sabe resolverla, y entonces se prueba el siguiente de la cadena.
///
/// Patrón CADENA DE RESPONSABILIDAD: con "Hibrido" la cadena es [Reglas, LLM];
/// con "Reglas" solo [Reglas]; con "Llm" solo [LLM]. Añadir un tercer enrutador
/// es crear otra clase que implemente esta interfaz (Open/Closed otra vez).
/// </summary>
public interface IEnrutador
{
    string Nombre { get; }
    /// <param name="historial">Mensajes anteriores de la conversación (puede estar vacío).</param>
    Task<ResultadoEnrutador?> ResolverAsync(string pregunta, IReadOnlyList<MensajeChat> historial, CancellationToken ct = default);
}

public record ResultadoEnrutador(string Texto, IReadOnlyList<string> Herramientas);
