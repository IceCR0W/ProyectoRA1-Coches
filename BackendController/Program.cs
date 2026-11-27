using System.Text;
using System.Text.Json.Serialization;
using BackendController.Configuracion;
using BackendController.MCPClient;
using BackendController.Servicios;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Repositorio;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// 1. CONFIGURACIÓN (patrón Options). appsettings.json -> clases tipadas,
//    validadas al arrancar: si falta algo, la API no arranca y te dice qué.
// ---------------------------------------------------------------------------
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.Seccion))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<DatasetOptions>()
    .Bind(builder.Configuration.GetSection(DatasetOptions.Seccion))
    .ValidateDataAnnotations();

builder.Services.AddOptions<McpOptions>()
    .Bind(builder.Configuration.GetSection(McpOptions.Seccion))
    .ValidateDataAnnotations();

// ---------------------------------------------------------------------------
// 2. PERSISTENCIA: EF + DataSet + el modo inicial leído del fichero.
// ---------------------------------------------------------------------------
builder.Services.AddPersistencia(builder.Configuration);

// ---------------------------------------------------------------------------
// 3. AUTENTICACIÓN JWT: cómo VALIDAR los tokens que llegan en cada petición.
// ---------------------------------------------------------------------------
var jwt = builder.Configuration.GetSection(JwtOptions.Seccion).Get<JwtOptions>()
          ?? throw new InvalidOperationException("Falta la sección Jwt en appsettings.json");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,               // ¿lo emitimos nosotros?
            ValidIssuer = jwt.Emisor,
            ValidateAudience = true,             // ¿es para nuestros clientes?
            ValidAudience = jwt.Audiencia,
            ValidateLifetime = true,             // ¿ha caducado?
            ClockSkew = TimeSpan.FromSeconds(30),
            ValidateIssuerSigningKey = true,     // ¿la firma es correcta?
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Clave))
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddSingleton<ServicioToken>();

// ---------------------------------------------------------------------------
// 4. MCP: cliente (proceso MCPServer por stdio) + enrutadores del chatbot.
// ---------------------------------------------------------------------------
builder.Services.AddSingleton<ClienteMcp>();          // un único proceso MCPServer
builder.Services.AddSingleton<EnrutadorReglas>();
builder.Services.AddHttpClient<EnrutadorLlm>((sp, http) =>
{
    var llm = sp.GetRequiredService<IOptions<McpOptions>>().Value.Llm;
    http.BaseAddress = new Uri(llm.Url.TrimEnd('/') + "/");
    http.Timeout = TimeSpan.FromSeconds(llm.TimeoutSegundos);
});
builder.Services.AddScoped<ServicioChat>();

// ---------------------------------------------------------------------------
// 5. API REST: controladores + enums como texto en el JSON ("Conectado", no 0).
// ---------------------------------------------------------------------------
builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
// Errores en formato estándar RFC 7807. En Desarrollo añadimos el mensaje de la
// excepción para depurar desde el cliente; en Producción NO (daría pistas a un atacante).
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
{
    if (builder.Environment.IsDevelopment() &&
        ctx.HttpContext.Features.Get<IExceptionHandlerFeature>()?.Error is { } error)
    {
        ctx.ProblemDetails.Detail = $"{error.GetType().Name}: {error.Message}";
    }
});

var app = builder.Build();

// Crea/actualiza las tablas (migraciones) y el usuario admin.
await app.Services.InicializarBaseDeDatosAsync();

// ---------------------------------------------------------------------------
// 6. PIPELINE: el orden importa. Primero se identifica (Authentication)
//    y después se comprueba si tiene permiso (Authorization).
// ---------------------------------------------------------------------------
app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.MapGet("/", () => Results.Ok(new { api = "Proyecto RA1 - Coches", estado = "ok" }));

app.Run();
