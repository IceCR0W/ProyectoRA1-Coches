using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Modelo.Dtos;
using Modelo.Entidades;

namespace ClienteApi;

/// <summary>
/// Cliente HTTP de la API REST. Sigue el diagrama de JWT del enunciado:
///   1. Envía usuario y contraseña          (LoginAsync)
///   2. Recibe el token                      (TokenResponse)
///   3. Lo guarda en MEMORIA (caché)         (propiedad Token)
///   4. Envía cada petición + token          (cabecera Authorization: Bearer ...)
///   5. El servidor valida y devuelve datos
///
/// Todos los métodos son async: la interfaz nunca se bloquea esperando a la red.
/// </summary>
public sealed class ApiCliente : IDisposable
{
    // Mismas convenciones JSON que la API: camelCase y enums como texto.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _http;

    public ApiCliente(string urlBase)
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(urlBase.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromMinutes(5)   // el chatbot con LLM puede tardar
        };
    }

    public ApiCliente(ApiOptions opciones) : this(opciones.Url) { }

    public string UrlBase => _http.BaseAddress!.ToString();

    // ------------------------------------------------------------------ sesión (token en memoria)

    public string? Token { get; private set; }
    public DateTime? ExpiraUtc { get; private set; }
    public string? Usuario { get; private set; }

    /// <summary>Hay token y todavía no ha caducado.</summary>
    public bool Autenticado => Token is not null && ExpiraUtc > DateTime.UtcNow;

    public void CerrarSesion()
    {
        Token = null;
        ExpiraUtc = null;
        Usuario = null;
    }

    // ------------------------------------------------------------------ autenticación

    public async Task<TokenResponse> LoginAsync(string usuario, string password, CancellationToken ct = default) =>
        GuardarSesion(await EnviarAsync<TokenResponse>(HttpMethod.Post, "api/auth/login",
            new LoginRequest(usuario, password), autenticar: false, ct));

    public async Task<TokenResponse> RegistrarAsync(string usuario, string password, CancellationToken ct = default) =>
        GuardarSesion(await EnviarAsync<TokenResponse>(HttpMethod.Post, "api/auth/registro",
            new RegistroRequest(usuario, password), autenticar: false, ct));

    private TokenResponse GuardarSesion(TokenResponse respuesta)
    {
        Token = respuesta.Token;
        ExpiraUtc = respuesta.ExpiraUtc;
        Usuario = respuesta.NombreUsuario;
        return respuesta;
    }

    // ------------------------------------------------------------------ CRUD de coches

    public Task<PaginaResultado<Coche>> BuscarCochesAsync(FiltroCoches filtro, CancellationToken ct = default)
    {
        var query = new List<string> { $"pagina={filtro.Pagina}", $"tamanio={filtro.Tamanio}" };
        if (!string.IsNullOrWhiteSpace(filtro.Texto)) query.Add("texto=" + Uri.EscapeDataString(filtro.Texto));
        if (!string.IsNullOrWhiteSpace(filtro.Marca)) query.Add("marca=" + Uri.EscapeDataString(filtro.Marca));
        if (!string.IsNullOrWhiteSpace(filtro.Carroceria)) query.Add("carroceria=" + Uri.EscapeDataString(filtro.Carroceria));

        return EnviarAsync<PaginaResultado<Coche>>(HttpMethod.Get, "api/coches?" + string.Join("&", query), null, true, ct);
    }

    public Task<Coche> ObtenerCocheAsync(int id, CancellationToken ct = default) =>
        EnviarAsync<Coche>(HttpMethod.Get, $"api/coches/{id}", null, true, ct);

    public Task<List<string>> ObtenerMarcasAsync(CancellationToken ct = default) =>
        EnviarAsync<List<string>>(HttpMethod.Get, "api/coches/marcas", null, true, ct);

    public Task<Coche> CrearCocheAsync(Coche coche, CancellationToken ct = default) =>
        EnviarAsync<Coche>(HttpMethod.Post, "api/coches", coche, true, ct);

    public Task ActualizarCocheAsync(Coche coche, CancellationToken ct = default) =>
        EnviarSinRespuestaAsync(HttpMethod.Put, $"api/coches/{coche.Id}", coche, ct);

    public Task EliminarCocheAsync(int id, CancellationToken ct = default) =>
        EnviarSinRespuestaAsync(HttpMethod.Delete, $"api/coches/{id}", null, ct);

    // ------------------------------------------------------------------ importación y configuración

    public Task<ResultadoImportacion> ImportarAsync(DestinoImportacion destino, bool reemplazar, CancellationToken ct = default) =>
        EnviarAsync<ResultadoImportacion>(HttpMethod.Post,
            $"api/importacion?destino={destino}&reemplazar={reemplazar.ToString().ToLowerInvariant()}", null, true, ct);

    public Task<EstadoConfiguracion> ObtenerConfiguracionAsync(CancellationToken ct = default) =>
        EnviarAsync<EstadoConfiguracion>(HttpMethod.Get, "api/configuracion", null, true, ct);

    /// <param name="modo">"Conectado" (EF) o "Desconectado" (DataSet).</param>
    public Task<EstadoConfiguracion> CambiarPersistenciaAsync(string modo, CancellationToken ct = default) =>
        EnviarAsync<EstadoConfiguracion>(HttpMethod.Put, $"api/configuracion/persistencia?modo={modo}", null, true, ct);

    // ------------------------------------------------------------------ chatbot MCP

    /// <param name="historial">Mensajes anteriores: el cliente guarda la conversación, no la API.</param>
    public Task<RespuestaChat> PreguntarAsync(string pregunta, IReadOnlyList<MensajeChat>? historial = null, CancellationToken ct = default) =>
        EnviarAsync<RespuestaChat>(HttpMethod.Post, "api/mcp/preguntar", new PreguntaChat(pregunta, historial), true, ct);

    // ------------------------------------------------------------------ infraestructura HTTP

    private async Task<T> EnviarAsync<T>(HttpMethod metodo, string ruta, object? cuerpo, bool autenticar, CancellationToken ct)
    {
        using var respuesta = await EnviarCrudoAsync(metodo, ruta, cuerpo, autenticar, ct);
        return await respuesta.Content.ReadFromJsonAsync<T>(Json, ct)
               ?? throw new ApiException((int)respuesta.StatusCode, "La API devolvió una respuesta vacía.");
    }

    private async Task EnviarSinRespuestaAsync(HttpMethod metodo, string ruta, object? cuerpo, CancellationToken ct)
    {
        using var respuesta = await EnviarCrudoAsync(metodo, ruta, cuerpo, autenticar: true, ct);
    }

    private async Task<HttpResponseMessage> EnviarCrudoAsync(HttpMethod metodo, string ruta, object? cuerpo, bool autenticar, CancellationToken ct)
    {
        using var peticion = new HttpRequestMessage(metodo, ruta);

        if (cuerpo is not null)
            peticion.Content = JsonContent.Create(cuerpo, cuerpo.GetType(), options: Json);

        if (autenticar)
        {
            // Comprobamos la caducidad en el cliente para no hacer una petición que sabemos que dará 401.
            if (!Autenticado)
                throw new ApiException(401, "La sesión ha caducado. Vuelve a iniciar sesión.");
            peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        }

        HttpResponseMessage respuesta;
        try
        {
            respuesta = await _http.SendAsync(peticion, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiException(0, $"No se puede conectar con la API en {UrlBase}. ¿Está arrancado BackendController? ({ex.Message})");
        }

        if (respuesta.IsSuccessStatusCode) return respuesta;

        var codigo = (int)respuesta.StatusCode;
        var mensaje = await LeerErrorAsync(respuesta, ct);
        respuesta.Dispose();
        throw new ApiException(codigo, mensaje);
    }

    /// <summary>Convierte un ProblemDetails (title, detail, errors) en un mensaje legible.</summary>
    private static async Task<string> LeerErrorAsync(HttpResponseMessage respuesta, CancellationToken ct)
    {
        var codigo = (int)respuesta.StatusCode;
        var porDefecto = codigo switch
        {
            401 => "No autorizado: usuario o contraseña incorrectos, o la sesión ha caducado.",
            404 => "No encontrado.",
            409 => "Conflicto: el dato ya existe.",
            _ => $"Error {codigo} en la API."
        };

        try
        {
            var texto = await respuesta.Content.ReadAsStringAsync(ct);
            if (string.IsNullOrWhiteSpace(texto)) return porDefecto;

            using var json = JsonDocument.Parse(texto);
            var raiz = json.RootElement;
            var partes = new List<string>();

            if (raiz.TryGetProperty("title", out var titulo)) partes.Add(titulo.GetString() ?? "");
            if (raiz.TryGetProperty("detail", out var detalle)) partes.Add(detalle.GetString() ?? "");
            if (raiz.TryGetProperty("errors", out var errores) && errores.ValueKind == JsonValueKind.Object)
                foreach (var campo in errores.EnumerateObject())
                    foreach (var error in campo.Value.EnumerateArray())
                        partes.Add($"{campo.Name}: {error.GetString()}");

            var mensaje = string.Join(" ", partes.Where(p => p.Length > 0));
            return mensaje.Length > 0 ? mensaje : porDefecto;
        }
        catch (JsonException)
        {
            return porDefecto;
        }
    }

    public void Dispose() => _http.Dispose();
}
