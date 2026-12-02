using System.ComponentModel.DataAnnotations;

namespace Modelo.Dtos;

/// <summary>
/// Cuerpo de POST /api/mcp/preguntar (pantalla Chatbot).
/// Historial = mensajes anteriores de la conversación. La API es STATELESS (no guarda
/// conversaciones): es el CLIENTE quien guarda el historial y lo envía en cada pregunta,
/// igual que funcionan las APIs de los grandes modelos de lenguaje.
/// </summary>
public record PreguntaChat(
    [Required, StringLength(500)] string Pregunta,
    IReadOnlyList<MensajeChat>? Historial = null);

/// <summary>Un mensaje anterior. Rol: "user" (usuario) o "assistant" (chatbot).</summary>
public record MensajeChat(string Rol, string Texto);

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
