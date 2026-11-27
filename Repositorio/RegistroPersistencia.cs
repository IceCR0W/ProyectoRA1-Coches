using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Modelo.Entidades;
using Repositorio.Configuracion;
using Repositorio.Interfaces;
using Repositorio.RepositorioDataSet;
using Repositorio.RepositorioEF;
using Repositorio.Seguridad;

namespace Repositorio;

/// <summary>
/// Punto ÚNICO donde se decide qué implementación hay detrás de ICocheRepositorio
/// (la "raíz de composición"). Lo usan el backend y el servidor MCP:
///
///     builder.Services.AddPersistencia(builder.Configuration);
///
/// Es el único sitio que conoce las clases concretas. Si mañana hay un tercer
/// repositorio, se registra aquí y el resto del código no se toca (Open/Closed).
/// </summary>
public static class RegistroPersistencia
{
    public static IServiceCollection AddPersistencia(this IServiceCollection services, IConfiguration configuracion)
    {
        // 1) Patrón Options: sección "Persistencia" -> PersistenciaOptions, validada al arrancar.
        services.AddOptions<PersistenciaOptions>()
                .Bind(configuracion.GetSection(PersistenciaOptions.Seccion))
                .Validate(o => !string.IsNullOrWhiteSpace(o.CadenaConexion),
                          "Falta Persistencia:CadenaConexion en appsettings.json");

        // 2) EF Core con MySQL (Pomelo). Versión fija para no conectar a MySQL solo para detectarla.
        services.AddDbContext<AppDbContext>((sp, o) =>
        {
            var cadena = sp.GetRequiredService<IOptions<PersistenciaOptions>>().Value.CadenaConexion;
            o.UseMySql(cadena, new MySqlServerVersion(new Version(8, 4, 0)));
        });

        // 3) Las dos implementaciones concretas.
        services.AddScoped<CocheRepositorioEF>();             // un DbContext por petición
        services.AddSingleton<CocheRepositorioDataSet>();     // el DataSet vive en memoria
        services.AddScoped<IUsuarioRepositorio, UsuarioRepositorioEF>();

        // 4) El selector guarda el modo activo (inicial = el de appsettings.json).
        services.AddSingleton<SelectorPersistencia>();

        // 5) Quien pida ICocheRepositorio recibe la implementación del modo activo.
        services.AddScoped<ICocheRepositorio>(sp =>
            sp.GetRequiredService<SelectorPersistencia>().ModoActual switch
            {
                ModoPersistencia.Desconectado => sp.GetRequiredService<CocheRepositorioDataSet>(),
                _ => sp.GetRequiredService<CocheRepositorioEF>()
            });

        return services;
    }

    /// <summary>
    /// Al arrancar: aplica migraciones pendientes (crea las tablas si no existen)
    /// y crea el usuario admin si la tabla Usuarios está vacía.
    /// </summary>
    public static async Task InicializarBaseDeDatosAsync(this IServiceProvider servicios)
    {
        using var scope = servicios.CreateScope();
        var opciones = scope.ServiceProvider.GetRequiredService<IOptions<PersistenciaOptions>>().Value;
        var log = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Inicializacion");
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (!db.Database.GetMigrations().Any())
            throw new InvalidOperationException(
                "No hay migraciones de EF Core. Ejecuta primero: dotnet ef migrations add Inicial " +
                "--project Repositorio --startup-project BackendController --output-dir RepositorioEF/Migraciones");

        if (opciones.AplicarMigracionesAlArrancar)
        {
            log.LogInformation("Aplicando migraciones de EF Core...");
            await db.Database.MigrateAsync();
        }

        if (!await db.Usuarios.AnyAsync())
        {
            db.Usuarios.Add(new Usuario
            {
                NombreUsuario = "admin",
                PasswordHash = ServicioPassword.Hashear("Admin123!"),
                FechaAlta = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
            log.LogInformation("Creado el usuario inicial admin / Admin123!");
        }
    }
}
