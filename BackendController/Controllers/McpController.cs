using BackendController.MCPClient;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Modelo.Dtos;

namespace BackendController.Controllers;

/// <summary>
/// "Controlador MCP" del diagrama: la puerta de entrada del chatbot.
///   POST api/mcp/preguntar      { "pregunta": "¿Cuántos coches hay de BMW?" }
///   GET  api/mcp/herramientas   lista de tools que ofrece el servidor MCP
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class McpController(ServicioChat chat, ClienteMcp mcp) : ControllerBase
{
    [HttpPost("preguntar")]
    public async Task<ActionResult<RespuestaChat>> Preguntar(PreguntaChat peticion, CancellationToken ct) =>
        Ok(await chat.PreguntarAsync(peticion.Pregunta, peticion.Historial, ct));

    [HttpGet("herramientas")]
    public async Task<IActionResult> Herramientas(CancellationToken ct)
    {
        var herramientas = await mcp.ListarHerramientasAsync(ct);
        return Ok(herramientas.Select(h => new { nombre = h.Name, descripcion = h.Description }));
    }
}
