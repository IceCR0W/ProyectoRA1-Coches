using Microsoft.Extensions.Options;

namespace Repositorio.Configuracion;

/// <summary>
/// Guarda el modo de persistencia ACTIVO.
/// Arranca con el valor de appsettings.json (el modo "inicial" que pide el enunciado)
/// y la pantalla de configuración puede cambiarlo sin reiniciar la API.
/// Se registra como Singleton: hay un único selector para toda la aplicación.
/// </summary>
public sealed class SelectorPersistencia(IOptions<PersistenciaOptions> opciones)
{
    public ModoPersistencia ModoActual { get; set; } = opciones.Value.Modo;
}
