using Modelo.Dtos;
using Modelo.Entidades;

namespace Repositorio.Interfaces;

/// <summary>
/// La caja "INTERFAZ" del diagrama del profesor.
///
/// PRINCIPIO ABIERTO/CERRADO (Open/Closed):
///   - Los controladores y el servidor MCP solo conocen ESTA interfaz.
///   - Hoy hay dos implementaciones (EF conectado y DataSet desconectado).
///   - Para añadir una tercera (MongoDB, un fichero JSON...) se crea una clase
///     nueva que implemente la interfaz: el código que la usa NO se modifica.
///
/// Todo es async (Task) para no bloquear hilos mientras se espera a MySQL.
/// </summary>
public interface ICocheRepositorio
{
    /// <summary>Búsqueda filtrada y paginada (vista Master).</summary>
    Task<PaginaResultado<Coche>> BuscarAsync(FiltroCoches filtro, CancellationToken ct = default);

    /// <summary>Todos los coches (lo usan las consultas en lenguaje natural).</summary>
    Task<IReadOnlyList<Coche>> ObtenerTodosAsync(CancellationToken ct = default);

    Task<Coche?> ObtenerPorIdAsync(int id, CancellationToken ct = default);

    /// <summary>Marcas distintas, ordenadas (para el combo de filtro).</summary>
    Task<IReadOnlyList<string>> ObtenerMarcasAsync(CancellationToken ct = default);

    Task<Coche> CrearAsync(Coche coche, CancellationToken ct = default);

    /// <returns>false si el coche no existe.</returns>
    Task<bool> ActualizarAsync(Coche coche, CancellationToken ct = default);

    /// <returns>false si el coche no existe.</returns>
    Task<bool> EliminarAsync(int id, CancellationToken ct = default);

    /// <summary>Carga masiva desde el CSV de Kaggle.</summary>
    /// <param name="reemplazar">true = borra antes los datos existentes (evita duplicados).</param>
    /// <returns>Número de coches importados.</returns>
    Task<int> ImportarAsync(IEnumerable<Coche> coches, bool reemplazar, CancellationToken ct = default);
}
