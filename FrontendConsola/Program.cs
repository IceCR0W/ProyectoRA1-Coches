using System.Globalization;
using System.Text;
using ClienteApi;
using Modelo.Dtos;
using Modelo.Entidades;

// ===========================================================================
//  FRONTEND CONSOLA
//  Toda la comunicación pasa por ApiCliente (HTTP + JWT). La consola no sabe
//  nada de MySQL, EF ni DataSet: solo habla con la API REST.
// ===========================================================================

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

var opciones = ApiOptions.Cargar();
using var api = new ApiCliente(opciones);

Cabecera($"PROYECTO RA1 · Coches  —  API: {api.UrlBase}");
await IniciarSesionAsync();

while (true)
{
    Console.WriteLine();
    Titulo("MENÚ PRINCIPAL");
    Console.WriteLine("  1. Listar / buscar coches");
    Console.WriteLine("  2. Ver un coche");
    Console.WriteLine("  3. Crear coche");
    Console.WriteLine("  4. Actualizar coche");
    Console.WriteLine("  5. Eliminar coche");
    Console.WriteLine("  6. Importar dataset de Kaggle");
    Console.WriteLine("  7. Configuración (modo de persistencia)");
    Console.WriteLine("  8. Chatbot en lenguaje natural (MCP)");
    Console.WriteLine("  9. Cerrar sesión");
    Console.WriteLine("  0. Salir");

    var opcion = Leer("Opción");
    if (opcion == "0") break;

    try
    {
        switch (opcion)
        {
            case "1": await ListarAsync(); break;
            case "2": await VerAsync(); break;
            case "3": await CrearAsync(); break;
            case "4": await ActualizarAsync(); break;
            case "5": await EliminarAsync(); break;
            case "6": await ImportarAsync(); break;
            case "7": await ConfiguracionAsync(); break;
            case "8": await ChatAsync(); break;
            case "9": api.CerrarSesion(); await IniciarSesionAsync(); break;
            default: Aviso("Opción no válida."); break;
        }
    }
    catch (ApiException ex) when (ex.EsNoAutorizado)
    {
        Error(ex.Message);
        await IniciarSesionAsync();        // token caducado -> volvemos al login
    }
    catch (ApiException ex)
    {
        Error(ex.Message);
    }
}

Console.WriteLine("¡Hasta luego!");

// ===========================================================================
//  OPCIONES DEL MENÚ
// ===========================================================================

async Task IniciarSesionAsync()
{
    while (true)
    {
        Console.WriteLine();
        Titulo("LOGIN  (1 = Entrar · 2 = Registrarse)");
        var modo = Leer("Opción", "1");
        var usuario = Leer("Usuario", "admin");
        var password = LeerPassword("Contraseña");

        try
        {
            var token = modo == "2"
                ? await api.RegistrarAsync(usuario, password)
                : await api.LoginAsync(usuario, password);

            Ok($"Bienvenido, {token.NombreUsuario}. Token JWT válido hasta las {token.ExpiraUtc.ToLocalTime():HH:mm:ss}.");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine($"  Token: {token.Token[..Math.Min(40, token.Token.Length)]}...");
            Console.ResetColor();
            return;
        }
        catch (ApiException ex)
        {
            Error(ex.Message);
        }
    }
}

async Task ListarAsync()
{
    var filtro = new FiltroCoches
    {
        Texto = LeerOpcional("Texto a buscar (marca, modelo o Id) [Enter = todos]"),
        Marca = LeerOpcional("Marca exacta [Enter = todas]"),
        Tamanio = 15,
        Pagina = 1
    };

    while (true)
    {
        var pagina = await api.BuscarCochesAsync(filtro);
        Console.WriteLine();
        Console.WriteLine($"{"ID",6}  {"MARCA",-14} {"MODELO",-26} {"AÑO",4}  {"CV",4}  {"CARROCERÍA",-18} {"PRECIO",12}");
        Console.WriteLine(new string('─', 94));
        foreach (var c in pagina.Elementos)
            Console.WriteLine($"{c.Id,6}  {Corta(c.Marca, 14),-14} {Corta(c.ModeloCoche, 26),-26} {c.Anio,4}  {c.PotenciaHp,4}  {Corta(c.Carroceria, 18),-18} {Dinero(c.Precio),12}");
        Console.WriteLine(new string('─', 94));
        Console.WriteLine($"{pagina.Total} registros · Página {pagina.Pagina} de {Math.Max(1, pagina.TotalPaginas)}");

        var accion = Leer("[S]iguiente · [A]nterior · [Enter] volver al menú", "").ToUpperInvariant();
        if (accion == "S" && filtro.Pagina < pagina.TotalPaginas) filtro.Pagina++;
        else if (accion == "A" && filtro.Pagina > 1) filtro.Pagina--;
        else if (accion is "S" or "A") Aviso("No hay más páginas en esa dirección.");
        else return;
    }
}

async Task VerAsync()
{
    var coche = await api.ObtenerCocheAsync(LeerEntero("Id del coche"));
    MostrarFicha(coche);
}

async Task CrearAsync()
{
    Titulo("NUEVO COCHE (los campos con * son obligatorios)");
    var coche = PedirDatos(new Coche());
    var creado = await api.CrearCocheAsync(coche);
    Ok($"Coche creado con Id {creado.Id}.");
}

async Task ActualizarAsync()
{
    var coche = await api.ObtenerCocheAsync(LeerEntero("Id del coche a modificar"));
    MostrarFicha(coche);
    Titulo("Escribe el nuevo valor o pulsa Enter para dejar el actual");
    await api.ActualizarCocheAsync(PedirDatos(coche));
    Ok("Coche actualizado.");
}

async Task EliminarAsync()
{
    var coche = await api.ObtenerCocheAsync(LeerEntero("Id del coche a eliminar"));
    MostrarFicha(coche);
    if (Leer("¿Seguro que quieres eliminarlo? (s/n)", "n").Equals("s", StringComparison.OrdinalIgnoreCase))
    {
        await api.EliminarCocheAsync(coche.Id);
        Ok("Coche eliminado.");
    }
}

async Task ImportarAsync()
{
    Titulo("IMPORTAR DATASET DE KAGGLE (Car Features and MSRP)");
    Console.WriteLine("  1. A memoria  -> DataSet desconectado (se sincroniza con MySQL por lotes)");
    Console.WriteLine("  2. A MySQL    -> Entity Framework (modo conectado)");
    var destino = Leer("Destino", "2") == "1" ? DestinoImportacion.Memoria : DestinoImportacion.MySql;
    var reemplazar = !Leer("¿Borrar antes los datos existentes? (s/n)", "s").Equals("n", StringComparison.OrdinalIgnoreCase);

    Console.Write("  Importando");
    // El "spinner" sigue girando mientras esperamos: la importación es async y no bloquea el hilo.
    var tarea = api.ImportarAsync(destino, reemplazar);
    while (!tarea.IsCompleted)
    {
        Console.Write(".");
        await Task.Delay(300);
    }
    var resultado = await tarea;
    Console.WriteLine();
    Ok($"{resultado.Importados} coches importados a {resultado.Destino} en {resultado.Segundos} s.");
}

async Task ConfiguracionAsync()
{
    var estado = await api.ObtenerConfiguracionAsync();
    Titulo("CONFIGURACIÓN");
    Console.WriteLine($"  Persistencia activa : {estado.ModoPersistencia}");
    Console.WriteLine($"  Enrutador MCP       : {estado.Enrutador}  (se cambia en appsettings.json de la API)");
    Console.WriteLine("  1. Cambiar a Conectado (Entity Framework)");
    Console.WriteLine("  2. Cambiar a Desconectado (DataSet)");
    var opcion = Leer("Opción [Enter = volver]", "");
    if (opcion is not ("1" or "2")) return;

    estado = await api.CambiarPersistenciaAsync(opcion == "1" ? "Conectado" : "Desconectado");
    Ok($"Modo de persistencia cambiado a {estado.ModoPersistencia}.");
}

async Task ChatAsync()
{
    Titulo("CHATBOT MCP  (línea vacía para volver al menú · recuerda la conversación hasta que salgas)");
    var historial = new List<MensajeChat>();   // la memoria la guarda el cliente, no la API
    Console.WriteLine("  Ejemplos con REGLAS : ¿Cuántos coches hay de BMW? · Los 3 coches más caros de Porsche");
    Console.WriteLine("  Ejemplos con LLM    : ¿Qué marca tiene los SUV más baratos de media? · Da de alta un Seat Ibiza de 2023 que cuesta 18000 dólares");

    while (true)
    {
        Console.WriteLine();
        var pregunta = Leer("Tú", "");
        if (string.IsNullOrWhiteSpace(pregunta)) return;

        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine("  (pensando... las preguntas que van al LLM pueden tardar)");
        Console.ResetColor();

        var respuesta = await api.PreguntarAsync(pregunta, historial);
        historial.Add(new MensajeChat("user", pregunta));
        historial.Add(new MensajeChat("assistant", respuesta.Respuesta));

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"  Bot: {respuesta.Respuesta.Replace("\n", "\n       ")}");
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"  [ruta: {respuesta.Ruta} · herramientas: {string.Join(", ", respuesta.Herramientas)} · {respuesta.Milisegundos} ms]");
        Console.ResetColor();
    }
}

// ===========================================================================
//  FORMULARIO DE COCHE
// ===========================================================================

Coche PedirDatos(Coche c)
{
    c.Marca = Leer("Marca *", c.Marca.Length > 0 ? c.Marca : null);
    c.ModeloCoche = Leer("Modelo *", c.ModeloCoche.Length > 0 ? c.ModeloCoche : null);
    c.Anio = LeerEntero("Año *", c.Anio == 0 ? DateTime.Now.Year : c.Anio);
    c.Precio = LeerDecimal("Precio en $ *", c.Precio);
    c.PotenciaHp = LeerEnteroOpcional("Potencia (CV)", c.PotenciaHp);
    c.Cilindros = LeerEnteroOpcional("Cilindros", c.Cilindros);
    c.Puertas = LeerEnteroOpcional("Puertas", c.Puertas);
    c.Combustible = LeerOpcional("Combustible", c.Combustible);
    c.Transmision = LeerOpcional("Transmisión (MANUAL / AUTOMATIC)", c.Transmision);
    c.Traccion = LeerOpcional("Tracción", c.Traccion);
    c.Carroceria = LeerOpcional("Carrocería (Sedan, Coupe, 4dr SUV...)", c.Carroceria);
    c.Tamanio = LeerOpcional("Tamaño (Compact, Midsize, Large)", c.Tamanio);
    c.ConsumoCarretera = LeerEntero("Consumo carretera (MPG)", c.ConsumoCarretera);
    c.ConsumoCiudad = LeerEntero("Consumo ciudad (MPG)", c.ConsumoCiudad);
    return c;
}

void MostrarFicha(Coche c)
{
    Titulo($"COCHE #{c.Id}");
    Console.WriteLine($"  {c.Marca} {c.ModeloCoche} ({c.Anio})");
    Console.WriteLine($"  Precio: {Dinero(c.Precio)} · Potencia: {c.PotenciaHp?.ToString() ?? "-"} CV · Cilindros: {c.Cilindros?.ToString() ?? "-"}");
    Console.WriteLine($"  Combustible: {c.Combustible ?? "-"} · Transmisión: {c.Transmision ?? "-"} · Tracción: {c.Traccion ?? "-"}");
    Console.WriteLine($"  Carrocería: {c.Carroceria ?? "-"} · Tamaño: {c.Tamanio ?? "-"} · Puertas: {c.Puertas?.ToString() ?? "-"}");
    Console.WriteLine($"  Consumo: {c.ConsumoCarretera} MPG carretera / {c.ConsumoCiudad} MPG ciudad · Popularidad: {c.Popularidad}");
    Console.WriteLine($"  Categoría: {c.CategoriaMercado ?? "-"}");
}

// ===========================================================================
//  UTILIDADES DE ENTRADA / SALIDA
// ===========================================================================

static string Leer(string etiqueta, string? porDefecto = null)
{
    while (true)
    {
        Console.Write(porDefecto is { Length: > 0 } ? $"  {etiqueta} [{porDefecto}]: " : $"  {etiqueta}: ");
        var texto = Console.ReadLine()?.Trim() ?? string.Empty;
        if (texto.Length > 0) return texto;
        if (porDefecto is not null) return porDefecto;
    }
}

static string? LeerOpcional(string etiqueta, string? actual = null)
{
    Console.Write(actual is null ? $"  {etiqueta}: " : $"  {etiqueta} [{actual}]: ");
    var texto = Console.ReadLine()?.Trim();
    return string.IsNullOrEmpty(texto) ? actual : texto;
}

static int LeerEntero(string etiqueta, int? porDefecto = null)
{
    while (true)
    {
        var texto = Leer(etiqueta, porDefecto?.ToString());
        if (int.TryParse(texto, out var valor)) return valor;
        Error("Escribe un número entero.");
    }
}

static int? LeerEnteroOpcional(string etiqueta, int? actual)
{
    while (true)
    {
        var texto = LeerOpcional(etiqueta, actual?.ToString());
        if (string.IsNullOrEmpty(texto)) return null;
        if (int.TryParse(texto, out var valor)) return valor;
        Error("Escribe un número entero o deja el campo vacío.");
    }
}

static decimal LeerDecimal(string etiqueta, decimal porDefecto)
{
    while (true)
    {
        var texto = Leer(etiqueta, porDefecto == 0 ? null : porDefecto.ToString(CultureInfo.InvariantCulture));
        if (decimal.TryParse(texto.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var valor)) return valor;
        Error("Escribe un número (por ejemplo 25999.99).");
    }
}

static string LeerPassword(string etiqueta)
{
    Console.Write($"  {etiqueta}: ");
    var sb = new StringBuilder();
    while (true)
    {
        var tecla = Console.ReadKey(intercept: true);       // intercept: no se muestra lo que escribes
        if (tecla.Key == ConsoleKey.Enter) break;
        if (tecla.Key == ConsoleKey.Backspace && sb.Length > 0) { sb.Length--; Console.Write("\b \b"); }
        else if (!char.IsControl(tecla.KeyChar)) { sb.Append(tecla.KeyChar); Console.Write('*'); }
    }
    Console.WriteLine();
    return sb.ToString();
}

static string Dinero(decimal valor) => valor.ToString("N0", CultureInfo.GetCultureInfo("es-ES")) + " $";

static string Corta(string? texto, int max) =>
    string.IsNullOrEmpty(texto) ? "-" : texto.Length <= max ? texto : texto[..(max - 1)] + "…";

static void Cabecera(string texto)
{
    Console.ForegroundColor = ConsoleColor.White;
    Console.BackgroundColor = ConsoleColor.DarkBlue;
    Console.WriteLine($" {texto} ".PadRight(94));
    Console.ResetColor();
}

static void Titulo(string texto)
{
    Console.ForegroundColor = ConsoleColor.Yellow;
    Console.WriteLine($"── {texto} ──");
    Console.ResetColor();
}

static void Ok(string texto) { Console.ForegroundColor = ConsoleColor.Green; Console.WriteLine($"  ✔ {texto}"); Console.ResetColor(); }
static void Aviso(string texto) { Console.ForegroundColor = ConsoleColor.DarkYellow; Console.WriteLine($"  ! {texto}"); Console.ResetColor(); }
static void Error(string texto) { Console.ForegroundColor = ConsoleColor.Red; Console.WriteLine($"  ✖ {texto}"); Console.ResetColor(); }
