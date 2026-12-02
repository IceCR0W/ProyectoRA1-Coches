using System.ComponentModel;
using ModelContextProtocol.Server;
using Modelo.Entidades;
using Repositorio.Interfaces;

namespace MCPServer.Tools;

/// <summary>
/// TOOLS del servidor MCP: el CRUD y las consultas sobre los coches.
///
/// - [McpServerToolType] marca la clase; [McpServerTool] cada herramienta.
/// - Name es el nombre que ve el cliente; Description es CLAVE: el LLM la lee
///   para decidir qué herramienta usar y con qué argumentos.
/// - Los parámetros con [Description] se convierten en el JSON Schema de la herramienta.
/// - ICocheRepositorio NO es un argumento: el SDK lo inyecta desde el contenedor de DI.
///
/// Todas las consultas se hacen con LINQ sobre la lista de coches.
/// </summary>
[McpServerToolType]
public static class HerramientasCoches
{
    // ------------------------------------------------------------------ R (Read)

    [McpServerTool(Name = "contar_coches"),
     Description("Cuenta cuántos coches hay en la base de datos. Se puede filtrar por marca y/o tipo de carrocería.")]
    public static async Task<string> ContarCoches(
        ICocheRepositorio repositorio,
        [Description("Marca, por ejemplo BMW, Toyota o Ferrari. Vacío para todas.")] string? marca = null,
        [Description("Carrocería en inglés, por ejemplo Sedan, Coupe, Convertible, 4dr SUV.")] string? carroceria = null,
        CancellationToken ct = default)
    {
        var coches = await repositorio.ObtenerTodosAsync(ct);
        var total = coches.Count(c => Formato.CoincideMarca(c, marca) && Formato.CoincideTexto(c.Carroceria, carroceria));

        var detalle = string.Join(" ", new[]
        {
            string.IsNullOrWhiteSpace(marca) ? null : $"de la marca {marca}",
            string.IsNullOrWhiteSpace(carroceria) ? null : $"con carrocería {carroceria}"
        }.Where(t => t is not null));

        return $"Hay {total} coches {detalle}".Trim() + ".";
    }

    [McpServerTool(Name = "listar_marcas"),
     Description("Lista TODAS las marcas que hay en la base de datos con su número de coches. " +
                 "Úsala para preguntas como '¿qué marcas hay?', '¿hay marcas españolas/europeas?' o '¿hay algún Seat?'.")]
    public static async Task<string> ListarMarcas(ICocheRepositorio repositorio, CancellationToken ct = default)
    {
        var marcas = (await repositorio.ObtenerTodosAsync(ct))
            .GroupBy(c => c.Marca)
            .OrderBy(g => g.Key)
            .Select(g => $"{g.Key} ({g.Count()})")
            .ToList();
        return $"Hay {marcas.Count} marcas en la base de datos: {string.Join(", ", marcas)}.";
    }

    [McpServerTool(Name = "buscar_coches"),
     Description("Busca coches con filtros combinables y devuelve una lista (Id, marca, modelo, año, CV, carrocería, consumo, precio). " +
                 "Usa solo los filtros que pida el usuario. Para ver UN coche concreto por su Id es mejor obtener_coche.")]
    public static async Task<string> BuscarCoches(
        ICocheRepositorio repositorio,
        [Description("Id exacto del coche, si se conoce.")] int? id = null,
        [Description("Texto a buscar en marca o modelo, por ejemplo 'Mustang'.")] string? texto = null,
        [Description("Marca exacta o parcial, por ejemplo 'BMW'.")] string? marca = null,
        [Description("Año mínimo, por ejemplo 2015.")] int? anioMin = null,
        [Description("Año máximo.")] int? anioMax = null,
        [Description("Precio máximo en dólares.")] decimal? precioMax = null,
        [Description("Potencia mínima en caballos (CV).")] int? potenciaMin = null,
        [Description("Número máximo de resultados (por defecto 10).")] int limite = 10,
        CancellationToken ct = default)
    {
        var coches = await repositorio.ObtenerTodosAsync(ct);

        var consulta = coches
            .Where(c => id is null || c.Id == id)
            .Where(c => Formato.CoincideMarca(c, marca))
            .Where(c => Formato.CoincideTexto(c.Marca + " " + c.ModeloCoche, texto))
            .Where(c => anioMin is null || c.Anio >= anioMin)
            .Where(c => anioMax is null || c.Anio <= anioMax)
            .Where(c => precioMax is null || c.Precio <= precioMax)
            .Where(c => potenciaMin is null || c.PotenciaHp >= potenciaMin)
            .OrderByDescending(c => c.Anio).ThenBy(c => c.Precio)
            .ToList();

        return Formato.Lista(consulta.Take(Math.Clamp(limite, 1, 50)), consulta.Count);
    }

    [McpServerTool(Name = "estadisticas_precio"),
     Description("Calcula estadísticas de precio (número de coches, precio medio, mínimo y máximo). " +
                 "Se puede filtrar por marca y/o por carrocería (SUV, Sedan, Coupe... son carrocerías, NO marcas).")]
    public static async Task<string> EstadisticasPrecio(
        ICocheRepositorio repositorio,
        [Description("Marca, por ejemplo Audi. Vacío para todas.")] string? marca = null,
        [Description("Carrocería, por ejemplo 'SUV', 'Sedan', 'Coupe', 'Convertible', 'Pickup'. Vacío para todas.")] string? carroceria = null,
        CancellationToken ct = default)
    {
        var precios = (await repositorio.ObtenerTodosAsync(ct))
            .Where(c => Formato.CoincideMarca(c, marca) && Formato.CoincideTexto(c.Carroceria, carroceria) && c.Precio > 0)
            .Select(c => c.Precio)
            .ToList();

        if (precios.Count == 0) return "No hay coches que cumplan esos filtros.";

        var ambito = string.Join(" ", new[]
        {
            string.IsNullOrWhiteSpace(marca) ? null : $"marca {marca}",
            string.IsNullOrWhiteSpace(carroceria) ? null : $"carrocería {carroceria}"
        }.Where(t => t is not null));
        if (ambito.Length == 0) ambito = "todos los coches";

        return $"Para {ambito} ({precios.Count} coches): precio medio {Formato.Dinero(precios.Average())}, " +
               $"mínimo {Formato.Dinero(precios.Min())}, máximo {Formato.Dinero(precios.Max())}.";
    }

    [McpServerTool(Name = "precio_medio_por_marca"),
     Description("Agrupa los coches POR MARCA y calcula el precio medio de cada una, ordenado de más barata a más cara (o al revés). " +
                 "Úsala para preguntas como '¿qué marca tiene los SUV más baratos de media?' o '¿qué marca es la más cara?'.")]
    public static async Task<string> PrecioMedioPorMarca(
        ICocheRepositorio repositorio,
        [Description("Carrocería para filtrar antes de agrupar: 'SUV', 'Sedan', 'Coupe', 'Convertible', 'Pickup'... Vacío para todas.")] string? carroceria = null,
        [Description("true = de la marca más barata a la más cara; false = de la más cara a la más barata.")] bool ascendente = true,
        [Description("Cuántas marcas mostrar (por defecto 5).")] int limite = 5,
        CancellationToken ct = default)
    {
        // LINQ: filtrar -> agrupar por marca -> proyectar la media -> ordenar -> tomar N.
        var grupos = (await repositorio.ObtenerTodosAsync(ct))
            .Where(c => c.Precio > 0 && Formato.CoincideTexto(c.Carroceria, carroceria))
            .GroupBy(c => c.Marca)
            .Select(g => new { Marca = g.Key, Media = g.Average(c => c.Precio), Total = g.Count() })
            .ToList();

        if (grupos.Count == 0) return "No hay coches que cumplan ese filtro.";

        var ordenados = (ascendente ? grupos.OrderBy(g => g.Media) : grupos.OrderByDescending(g => g.Media))
            .Take(Math.Clamp(limite, 1, 50));

        var titulo = string.IsNullOrWhiteSpace(carroceria)
            ? "Precio medio por marca"
            : $"Precio medio por marca (carrocería {carroceria})";
        return titulo + ":" + Environment.NewLine + string.Join(Environment.NewLine,
            ordenados.Select((g, i) => $"{i + 1}. {g.Marca}: {Formato.Dinero(g.Media)} ({g.Total} coches)"));
    }

    [McpServerTool(Name = "ranking_coches"),
     Description("Devuelve los coches con el valor más alto o más bajo de un criterio: precio, potencia, consumo (eficiencia, MPG en carretera) o popularidad.")]
    public static async Task<string> RankingCoches(
        ICocheRepositorio repositorio,
        [Description("Criterio: 'precio', 'potencia', 'consumo' o 'popularidad'.")] string criterio,
        [Description("true = de menor a mayor (p. ej. los más baratos); false = de mayor a menor (p. ej. los más caros).")] bool ascendente = false,
        [Description("Marca para filtrar. Vacío para todas.")] string? marca = null,
        [Description("Cuántos coches devolver (por defecto 5).")] int limite = 5,
        CancellationToken ct = default)
    {
        var coches = (await repositorio.ObtenerTodosAsync(ct)).Where(c => Formato.CoincideMarca(c, marca));

        // Elegimos la "clave de ordenación" según el criterio (un delegado Func<Coche, decimal>).
        Func<Coche, decimal> clave = criterio.Trim().ToLowerInvariant() switch
        {
            "potencia" => c => c.PotenciaHp ?? (ascendente ? decimal.MaxValue : -1),
            "consumo" or "eficiencia" => c => c.ConsumoCarretera,
            "popularidad" => c => c.Popularidad,
            _ => c => c.Precio
        };

        var ordenados = (ascendente ? coches.OrderBy(clave) : coches.OrderByDescending(clave))
            .Take(Math.Clamp(limite, 1, 20))
            .ToList();

        return Formato.Lista(ordenados, ordenados.Count);
    }

    [McpServerTool(Name = "obtener_coche"), Description("Devuelve todos los datos de un coche a partir de su Id.")]
    public static async Task<string> ObtenerCoche(
        ICocheRepositorio repositorio,
        [Description("Id del coche.")] int id,
        CancellationToken ct = default)
    {
        var c = await repositorio.ObtenerPorIdAsync(id, ct);
        return c is null
            ? $"No existe ningún coche con Id {id}."
            : $"{Formato.Coche(c)} · combustible: {c.Combustible ?? "-"} · cilindros: {c.Cilindros?.ToString() ?? "-"} · " +
              $"transmisión: {c.Transmision ?? "-"} · tracción: {c.Traccion ?? "-"} · puertas: {c.Puertas?.ToString() ?? "-"} · " +
              $"ciudad {Formato.Consumo(c.ConsumoCiudad)} · categoría: {c.CategoriaMercado ?? "-"}";
    }

    // ------------------------------------------------------------------ C (Create)

    [McpServerTool(Name = "crear_coche"), Description("Da de alta un coche nuevo. Devuelve el Id asignado.")]
    public static async Task<string> CrearCoche(
        ICocheRepositorio repositorio,
        [Description("Marca, por ejemplo Seat.")] string marca,
        [Description("Modelo, por ejemplo Leon.")] string modelo,
        [Description("Año de fabricación.")] int anio,
        [Description("Precio en DÓLARES. Si te lo dan en euros, conviértelo a dólares.")] decimal precio,
        [Description("Potencia en CV (caballos). 1 CV ≈ 1 hp: NO convertir a kW.")] int? potenciaHp = null,
        [Description("Carrocería en inglés: Sedan, Coupe, 4dr Hatchback, 4dr SUV...")] string? carroceria = null,
        [Description("Combustible, por ejemplo 'regular unleaded' o 'electric'.")] string? combustible = null,
        [Description("Consumo en carretera en MPG. Si te lo dan en L/100 km: MPG = 235,21 / (L/100 km).")] int consumoCarretera = 0,
        [Description("Consumo en ciudad (MPG).")] int consumoCiudad = 0,
        CancellationToken ct = default)
    {
        var creado = await repositorio.CrearAsync(new Coche
        {
            Marca = marca.Trim(),
            ModeloCoche = modelo.Trim(),
            Anio = anio,
            Precio = precio,
            PotenciaHp = potenciaHp,
            Carroceria = carroceria,
            Combustible = combustible,
            ConsumoCarretera = consumoCarretera,
            ConsumoCiudad = consumoCiudad
        }, ct);

        return $"Coche creado correctamente: {Formato.Coche(creado)}";
    }

    // ------------------------------------------------------------------ U (Update)

    [McpServerTool(Name = "actualizar_precio"), Description("Cambia el precio (en dólares) de un coche existente.")]
    public static async Task<string> ActualizarPrecio(
        ICocheRepositorio repositorio,
        [Description("Id del coche.")] int id,
        [Description("Nuevo precio en dólares.")] decimal precio,
        CancellationToken ct = default)
    {
        var coche = await repositorio.ObtenerPorIdAsync(id, ct);
        if (coche is null) return $"No existe ningún coche con Id {id}.";

        var anterior = coche.Precio;
        coche.Precio = precio;
        await repositorio.ActualizarAsync(coche, ct);
        return $"Precio del coche #{id} ({coche.Marca} {coche.ModeloCoche}) cambiado de {Formato.Dinero(anterior)} a {Formato.Dinero(precio)}.";
    }

    [McpServerTool(Name = "actualizar_coche"),
     Description("Modifica uno o varios datos de un coche existente (potencia, consumo, combustible, carrocería, año, precio...). " +
                 "Solo cambia los parámetros que se indiquen; el resto se queda igual. Unidades: precio en DÓLARES, potencia en CV, consumo en MPG.")]
    public static async Task<string> ActualizarCoche(
        ICocheRepositorio repositorio,
        [Description("Id del coche.")] int id,
        [Description("Nuevo modelo.")] string? modelo = null,
        [Description("Nuevo año.")] int? anio = null,
        [Description("Nuevo precio en dólares.")] decimal? precio = null,
        [Description("Nueva potencia en CV (caballos). 1 CV ≈ 1 hp: NO convertir a kW.")] int? potenciaHp = null,
        [Description("Nuevo consumo en carretera en MPG. Si te lo dan en L/100 km: MPG = 235,21 / (L/100 km).")] int? consumoCarretera = null,
        [Description("Nuevo consumo en ciudad en MPG.")] int? consumoCiudad = null,
        [Description("Nuevo combustible, por ejemplo 'regular unleaded', 'electric' o 'hybrid'.")] string? combustible = null,
        [Description("Nueva carrocería: Sedan, Coupe, 4dr SUV, 4dr Hatchback...")] string? carroceria = null,
        CancellationToken ct = default)
    {
        var coche = await repositorio.ObtenerPorIdAsync(id, ct);
        if (coche is null) return $"No existe ningún coche con Id {id}. No se ha modificado nada.";

        var cambios = new List<string>();
        if (modelo is not null) { coche.ModeloCoche = modelo.Trim(); cambios.Add("modelo"); }
        if (anio is not null) { coche.Anio = anio.Value; cambios.Add("año"); }
        if (precio is not null) { coche.Precio = precio.Value; cambios.Add("precio"); }
        if (potenciaHp is not null) { coche.PotenciaHp = potenciaHp; cambios.Add("potencia"); }
        if (consumoCarretera is not null) { coche.ConsumoCarretera = consumoCarretera.Value; cambios.Add("consumo en carretera"); }
        if (consumoCiudad is not null) { coche.ConsumoCiudad = consumoCiudad.Value; cambios.Add("consumo en ciudad"); }
        if (combustible is not null) { coche.Combustible = combustible.Trim(); cambios.Add("combustible"); }
        if (carroceria is not null) { coche.Carroceria = carroceria.Trim(); cambios.Add("carrocería"); }

        if (cambios.Count == 0) return "No se ha indicado ningún dato que cambiar. No se ha modificado nada.";

        await repositorio.ActualizarAsync(coche, ct);
        return $"Coche actualizado ({string.Join(", ", cambios)}): {Formato.Coche(coche)}";
    }

    // ------------------------------------------------------------------ D (Delete)

    [McpServerTool(Name = "eliminar_coche"), Description("Elimina un coche a partir de su Id.")]
    public static async Task<string> EliminarCoche(
        ICocheRepositorio repositorio,
        [Description("Id del coche a eliminar.")] int id,
        CancellationToken ct = default)
    {
        var coche = await repositorio.ObtenerPorIdAsync(id, ct);
        if (coche is null) return $"No existe ningún coche con Id {id}.";

        await repositorio.EliminarAsync(id, ct);
        return $"Coche eliminado: {Formato.Coche(coche)}";
    }
}
