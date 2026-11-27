using System.Diagnostics;
using BackendController.Configuracion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Modelo.Dtos;
using Repositorio.Importacion;
using Repositorio.RepositorioDataSet;
using Repositorio.RepositorioEF;

namespace BackendController.Controllers;

/// <summary>
/// Importación del dataset de Kaggle desde la aplicación (no a mano durante el desarrollo).
///
///   POST api/importacion?destino=Memoria&amp;reemplazar=true   -> DataSet desconectado
///   POST api/importacion?destino=MySql&amp;reemplazar=true     -> Entity Framework
///
/// Aquí SÍ pedimos las clases concretas, porque el usuario elige explícitamente
/// el destino en la pantalla de configuración ("importar a memoria o a MySQL").
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ImportacionController(
    CocheRepositorioEF repositorioEf,
    CocheRepositorioDataSet repositorioDataSet,
    IOptions<DatasetOptions> dataset,
    ILogger<ImportacionController> log) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ResultadoImportacion>> Importar(
        [FromQuery] DestinoImportacion destino = DestinoImportacion.MySql,
        [FromQuery] bool reemplazar = true,
        CancellationToken ct = default)
    {
        var ruta = dataset.Value.RutaAbsoluta;
        if (!System.IO.File.Exists(ruta))
            return NotFound(new ProblemDetails
            {
                Title = "No se encuentra el CSV de Kaggle",
                Detail = $"Copia data.csv en la carpeta Datos del proyecto BackendController. Ruta buscada: {ruta}"
            });

        var cronometro = Stopwatch.StartNew();
        var coches = await LectorCsvCoches.LeerAsync(ruta, ct);
        log.LogInformation("Leídos {Total} coches del CSV. Importando a {Destino}...", coches.Count, destino);

        var importados = destino switch
        {
            DestinoImportacion.Memoria => await repositorioDataSet.ImportarAsync(coches, reemplazar, ct),
            _ => await repositorioEf.ImportarAsync(coches, reemplazar, ct)
        };

        // EF ha cambiado la tabla por su cuenta: la copia en memoria del DataSet ya no es válida.
        if (destino == DestinoImportacion.MySql)
            repositorioDataSet.Invalidar();

        return Ok(new ResultadoImportacion(importados, destino.ToString(), Math.Round(cronometro.Elapsed.TotalSeconds, 2)));
    }
}
