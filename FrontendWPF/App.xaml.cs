using System.Windows;
using System.Windows.Threading;
using ClienteApi;
using System.Globalization;
using System.Windows.Markup;

namespace FrontendWPF;

/// <summary>
/// Punto de entrada. Crea el ÚNICO ApiCliente de la aplicación (guarda el token
/// JWT en memoria) y muestra primero el login; si es correcto, abre la ventana MDI.
/// </summary>
public partial class App : Application
{
    public static ApiCliente Api { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
    new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));

        // Red de seguridad: cualquier excepción no controlada se muestra en vez de cerrar la app.
        DispatcherUnhandledException += AlProducirseError;

        Api = new ApiCliente(ApiOptions.Cargar());   // lee appsettings.json (patrón Options)

        // Mientras se muestra el login no hay ventana principal: que no se cierre la app.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        MostrarLogin();
    }

    /// <summary>Muestra el login (modal). Si el usuario cancela, se cierra la aplicación.</summary>
    public static void MostrarLogin()
    {
        var login = new VentanaLogin();
        if (login.ShowDialog() == true)
        {
            var principal = new VentanaPrincipal();
            Current.MainWindow = principal;
            principal.Show();
        }
        else
        {
            Current.Shutdown();
        }
    }

    private static void AlProducirseError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(e.Exception.Message, "Error inesperado", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Api?.Dispose();
        base.OnExit(e);
    }
}
