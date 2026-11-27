using BackendController.Configuracion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Modelo.Dtos;
using Repositorio.Configuracion;
using Repositorio.RepositorioDataSet;

namespace BackendController.Controllers;

/// <summary>
/// Pantalla de configuración de los clientes.
///   GET api/configuracion                               -> modo de persistencia y enrutador activos
///   PUT api/configuracion/persistencia?modo=Desconectado -> cambia el modo sin reiniciar
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ConfiguracionController(
    SelectorPersistencia selector,
    CocheRepositorioDataSet repositorioDataSet,
    IOptionsMonitor<McpOptions> mcp) : ControllerBase
{
    [HttpGet]
    public ActionResult<EstadoConfiguracion> Obtener() =>
        Ok(new EstadoConfiguracion(selector.ModoActual.ToString(), mcp.CurrentValue.Enrutador.ToString()));

    [HttpPut("persistencia")]
    public ActionResult<EstadoConfiguracion> CambiarPersistencia([FromQuery] ModoPersistencia modo)
    {
        selector.ModoActual = modo;

        // Al pasar a desconectado, recargamos el DataSet para partir de datos frescos.
        if (modo == ModoPersistencia.Desconectado)
            repositorioDataSet.Invalidar();

        return Obtener();
    }
}
