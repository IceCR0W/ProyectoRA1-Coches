using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using Repositorio;

// ---------------------------------------------------------------------------
// SERVIDOR MCP por STDIO.
// El cliente MCP (BackendController) lanza este programa como proceso hijo y
// le envía mensajes JSON-RPC por la entrada estándar; las respuestas salen
// por la salida estándar.
// ---------------------------------------------------------------------------

// ContentRoot = carpeta del ejecutable, para encontrar appsettings.json
// aunque nos arranque otro proceso desde otra carpeta.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

// ¡MUY IMPORTANTE! stdout es el canal del protocolo MCP. Si un log se escribe
// ahí, el cliente recibe basura en vez de JSON. Por eso TODOS los logs van a stderr.
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

// Tipo de cambio para mostrar también los precios en euros (revísalo y actualízalo en appsettings.json).
MCPServer.Tools.Formato.EurPorUsd = builder.Configuration.GetValue("Unidades:EurPorUsd", 0.86m);

// Misma capa de datos que la API: ICocheRepositorio + Options (Open/Closed).
builder.Services.AddPersistencia(builder.Configuration);

builder.Services
    .AddMcpServer(o =>
    {
        o.ServerInfo = new Implementation { Name = "CochesMcpServer", Version = "1.0.0" };
    })
    .WithStdioServerTransport()
    .WithToolsFromAssembly()      // busca las clases [McpServerToolType]
    .WithResourcesFromAssembly()  // busca las clases [McpServerResourceType]
    .WithPromptsFromAssembly();   // busca las clases [McpServerPromptType]

await builder.Build().RunAsync();
