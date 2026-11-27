using BackendController.Configuracion;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace BackendController.MCPClient;

/// <summary>
/// CLIENTE MCP. Arranca el proceso MCPServer (dotnet MCPServer.dll) y habla con él
/// por stdio: le pide la lista de herramientas, las invoca y lee sus prompts.
///
/// Es un Singleton: el proceso del servidor se arranca UNA vez (en la primera
/// pregunta) y se reutiliza. Si el proceso muere, la siguiente llamada lo relanza.
/// </summary>
public sealed class ClienteMcp(
    IOptions<McpOptions> opciones,
    IHostEnvironment entorno,
    ILoggerFactory logs) : IAsyncDisposable
{
    private readonly SemaphoreSlim _inicio = new(1, 1);
    private McpClient? _cliente;
    private IList<McpClientTool>? _herramientas;

    private async Task<McpClient> ObtenerAsync(CancellationToken ct)
    {
        if (_cliente is not null) return _cliente;

        await _inicio.WaitAsync(ct);
        try
        {
            if (_cliente is not null) return _cliente;

            var ruta = Path.GetFullPath(Path.Combine(entorno.ContentRootPath, opciones.Value.RutaServidor));
            if (!File.Exists(ruta))
                throw new FileNotFoundException(
                    $"No se encuentra el servidor MCP compilado en '{ruta}'. Compila el proyecto MCPServer " +
                    "o revisa Mcp:RutaServidor en appsettings.json.");

            // El transporte stdio lanza el proceso hijo y conecta su stdin/stdout.
            var transporte = new StdioClientTransport(new StdioClientTransportOptions
            {
                Name = "CochesMcpServer",
                Command = "dotnet",
                Arguments = [ruta],
                WorkingDirectory = Path.GetDirectoryName(ruta)
            });

            // CreateAsync arranca el proceso y hace el "handshake" inicial del protocolo.
            _cliente = await McpClient.CreateAsync(transporte, loggerFactory: logs, cancellationToken: ct);
            return _cliente;
        }
        finally
        {
            _inicio.Release();
        }
    }

    /// <summary>Herramientas que ofrece el servidor (nombre, descripción y JSON Schema).</summary>
    public async Task<IList<McpClientTool>> ListarHerramientasAsync(CancellationToken ct = default)
    {
        var cliente = await ObtenerAsync(ct);
        return _herramientas ??= await cliente.ListToolsAsync(cancellationToken: ct);
    }

    /// <summary>Invoca una herramienta y devuelve su resultado como texto.</summary>
    public async Task<string> LlamarAsync(string herramienta, IReadOnlyDictionary<string, object?> argumentos, CancellationToken ct = default)
    {
        var cliente = await ObtenerAsync(ct);
        try
        {
            var resultado = await cliente.CallToolAsync(herramienta, argumentos, cancellationToken: ct);
            var texto = string.Join(Environment.NewLine, resultado.Content.OfType<TextContentBlock>().Select(b => b.Text));
            return resultado.IsError == true ? $"Error en la herramienta {herramienta}: {texto}" : texto;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Si el proceso del servidor ha muerto, olvidamos el cliente para relanzarlo la próxima vez.
            await ReiniciarAsync();
            throw;
        }
    }

    /// <summary>Lee un prompt del servidor MCP y lo devuelve como texto.</summary>
    public async Task<string> ObtenerPromptAsync(string nombre, CancellationToken ct = default)
    {
        var cliente = await ObtenerAsync(ct);
        var prompt = await cliente.GetPromptAsync(nombre, cancellationToken: ct);
        return string.Join(Environment.NewLine,
            prompt.Messages.Select(m => m.Content).OfType<TextContentBlock>().Select(b => b.Text));
    }

    private async Task ReiniciarAsync()
    {
        var anterior = _cliente;
        _cliente = null;
        _herramientas = null;
        if (anterior is not null)
        {
            try { await anterior.DisposeAsync(); } catch { /* el proceso ya estaba muerto */ }
        }
    }

    // Al parar la API se cierra el cliente, y con él el proceso MCPServer.
    public async ValueTask DisposeAsync() => await ReiniciarAsync();
}
