using System.ComponentModel.DataAnnotations;

namespace Repositorio.Configuracion;

/// <summary>
/// PATRÓN OPTIONS.
/// En vez de leer la configuración "a mano" (config["Persistencia:Modo"]),
/// la sección "Persistencia" de appsettings.json se convierte en este objeto
/// fuertemente tipado, y se inyecta donde haga falta con IOptions&lt;PersistenciaOptions&gt;.
///
/// Ventajas: errores de tipo detectados en compilación, validación al arrancar
/// y un solo sitio donde se define qué se puede configurar.
/// </summary>
public class PersistenciaOptions
{
    public const string Seccion = "Persistencia";

    /// <summary>Sistema de persistencia INICIAL (luego se puede cambiar en caliente).</summary>
    public ModoPersistencia Modo { get; set; } = ModoPersistencia.Conectado;

    /// <summary>Cadena de conexión a MySQL (la usan los dos modos).</summary>
    [Required]
    public string CadenaConexion { get; set; } = string.Empty;

    /// <summary>Filas por lote al importar con EF (SaveChanges cada N filas).</summary>
    [Range(1, 100_000)]
    public int TamanioLoteImportacion { get; set; } = 1000;

    /// <summary>Si es true, al arrancar la API se aplican las migraciones pendientes.</summary>
    public bool AplicarMigracionesAlArrancar { get; set; } = true;
}

public enum ModoPersistencia
{
    /// <summary>Entity Framework Core: cada operación habla con MySQL.</summary>
    Conectado,
    /// <summary>DataSet: se trabaja en memoria y solo se conecta para cargar o guardar.</summary>
    Desconectado
}
