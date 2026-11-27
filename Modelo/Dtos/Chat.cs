using System.ComponentModel.DataAnnotations;

namespace Modelo.Dtos;

/// <summary>Cuerpo de POST /api/mcp/preguntar (pantalla Chatbot).</summary>
public record PreguntaChat([Required, StringLength(500)] string Pregunta);

/// <summary>
/// Respuesta del chatbot.
/// Ruta = qué enrutador la resolvió ("Reglas" o "LLM"): así se ve en la demo
/// qué preguntas van por reglas y cuáles pasan al modelo de lenguaje.
/// </summary>
public record RespuestaChat(
    string Respuesta,
    string Ruta,
    IReadOnlyList<string> Herramientas,
    long Milisegundos);
