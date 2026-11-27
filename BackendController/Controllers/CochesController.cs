using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Modelo.Dtos;
using Modelo.Entidades;
using Repositorio.Interfaces;

namespace BackendController.Controllers;

/// <summary>
/// "Controlador Modelo" del diagrama: CRUD REST de coches.
///
///   GET    api/coches?texto=&amp;marca=&amp;pagina=&amp;tamanio=   listar (Master)
///   GET    api/coches/5                                   uno (Detail)
///   GET    api/coches/marcas                              combo de marcas
///   POST   api/coches                                     crear
///   PUT    api/coches/5                                   actualizar
///   DELETE api/coches/5                                   borrar
///
/// [Authorize]: sin un JWT válido en "Authorization: Bearer ..." responde 401.
///
/// Fíjate en que recibe ICocheRepositorio: NO sabe si detrás está EF o el DataSet.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CochesController(ICocheRepositorio repositorio) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PaginaResultado<Coche>>> Buscar([FromQuery] FiltroCoches filtro, CancellationToken ct) =>
        Ok(await repositorio.BuscarAsync(filtro, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Coche>> Obtener(int id, CancellationToken ct)
    {
        var coche = await repositorio.ObtenerPorIdAsync(id, ct);
        return coche is null ? NotFound() : Ok(coche);
    }

    [HttpGet("marcas")]
    public async Task<ActionResult<IReadOnlyList<string>>> Marcas(CancellationToken ct) =>
        Ok(await repositorio.ObtenerMarcasAsync(ct));

    [HttpPost]
    public async Task<ActionResult<Coche>> Crear(Coche coche, CancellationToken ct)
    {
        // [ApiController] ya ha validado los [Required], [Range]... y devuelto 400 si fallan.
        var creado = await repositorio.CrearAsync(coche, ct);
        return CreatedAtAction(nameof(Obtener), new { id = creado.Id }, creado);   // 201 + cabecera Location
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Actualizar(int id, Coche coche, CancellationToken ct)
    {
        coche.Id = id;   // manda el Id de la URL
        return await repositorio.ActualizarAsync(coche, ct) ? NoContent() : NotFound();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id, CancellationToken ct) =>
        await repositorio.EliminarAsync(id, ct) ? NoContent() : NotFound();
}
