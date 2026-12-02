using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ClienteApi;
using FrontendWPF.Controles;
using FrontendWPF.Vistas;

namespace FrontendWPF;

/// <summary>
/// VENTANA PADRE MDI. Gestiona las ventanas hijas (abrir, traer al frente,
/// organizar en cascada, cerrar) y comunica las vistas entre sí: por ejemplo,
/// cuando el Detail guarda un coche, avisa al Master para que se recargue.
/// </summary>
public partial class VentanaPrincipal : Window
{
    // Una ventana por "clave": si ya está abierta, se trae al frente en vez de duplicarla.
    private readonly Dictionary<string, VentanaMdi> _abiertas = new();
    private readonly DispatcherTimer _reloj = new() { Interval = TimeSpan.FromSeconds(30) };
    private int _ultimoZ;
    private int _escalon;
    private bool _cerrandoSesion;

    public VentanaPrincipal()
    {
        InitializeComponent();
        ActualizarBarraEstado();
        _reloj.Tick += (_, _) => ActualizarBarraEstado();
        _reloj.Start();
        Loaded += (_, _) => AbrirMaster();

        // Si se encoge la ventana principal, las hijas se recolocan para no quedar fuera.
        Escritorio.SizeChanged += (_, _) =>
        {
            foreach (var ventana in _abiertas.Values) ventana.AjustarAlEscritorio();
        };
    }

    // ------------------------------------------------------------------ gestión de ventanas hijas

    public void Abrir(string clave, string titulo, Func<FrameworkElement> crearContenido, double ancho, double alto)
    {
        if (_abiertas.TryGetValue(clave, out var existente))
        {
            TraerAlFrente(existente);
            return;
        }

        var ventana = new VentanaMdi(titulo, crearContenido(), ancho, alto);
        Canvas.SetLeft(ventana, 20 + _escalon * 32);
        Canvas.SetTop(ventana, 16 + _escalon * 32);
        _escalon = (_escalon + 1) % 8;

        ventana.Activada += (_, _) => TraerAlFrente(ventana);
        ventana.Cerrada += (_, _) => _abiertas.Remove(clave);

        _abiertas[clave] = ventana;
        Escritorio.Children.Add(ventana);
        TraerAlFrente(ventana);
    }

    /// <summary>Cierra la ventana hija que contiene esta vista.</summary>
    public void Cerrar(FrameworkElement vista) =>
        _abiertas.Values.FirstOrDefault(v => ReferenceEquals(v.Contenido, vista))?.Cerrar();

    private void TraerAlFrente(VentanaMdi ventana) => Panel.SetZIndex(ventana, ++_ultimoZ);

    public void AbrirMaster() =>
        Abrir("master", "COCHES · Gestión de coches (Master)", () => new VistaMaster(this), 1010, 610);

    public void AbrirDetalle(int? id, bool soloLectura = false)
    {
        var clave = id is null ? $"nuevo-{Guid.NewGuid()}" : $"detalle-{id}";
        var titulo = id is null ? "COCHES · Nuevo coche (Detail)" : $"COCHES · Ficha del coche #{id} (Detail)";
        Abrir(clave, titulo, () => new VistaDetalle(this, id, soloLectura), 640, 650);
    }

    public void AbrirConfiguracion() =>
        Abrir("configuracion", "Configuración e importación de Kaggle", () => new VistaConfiguracion(this), 620, 560);

    public void AbrirChat() =>
        Abrir("chat", "CHATBOT · Consultas en lenguaje natural (MCP)", () => new VistaChat(this), 720, 600);

    /// <summary>Los datos han cambiado (alta, baja, importación...): refrescamos el Master si está abierto.</summary>
    public async Task NotificarCambioDatosAsync(bool recargarMarcas = false)
    {
        if (_abiertas.TryGetValue("master", out var ventana) && ventana.Contenido is VistaMaster master)
            await master.RecargarAsync(recargarMarcas);
    }

    /// <summary>Muestra un error; si es un 401 (token caducado) ofrece volver a iniciar sesión.</summary>
    public void ManejarError(Exception ex)
    {
        if (ex is ApiException { EsNoAutorizado: true })
        {
            if (MessageBox.Show(this, ex.Message + "\n\n¿Quieres volver a iniciar sesión?", "Sesión caducada",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                CerrarSesion();
            return;
        }

        MessageBox.Show(this, ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void ActualizarBarraEstado()
    {
        TxtUsuario.Text = $"Usuario: {App.Api.Usuario ?? "-"}";
        TxtToken.Text = App.Api.ExpiraUtc is { } expira
            ? (App.Api.Autenticado ? $"Token JWT válido hasta las {expira.ToLocalTime():HH:mm}" : "Token JWT CADUCADO")
            : "Sin sesión";
        TxtApi.Text = $"API: {App.Api.UrlBase}";
    }

    private void CerrarSesion()
    {
        _cerrandoSesion = true;
        App.Api.CerrarSesion();
        Close();
        App.MostrarLogin();
    }

    // ------------------------------------------------------------------ menú

    private void MenuMaster_Click(object sender, RoutedEventArgs e) => AbrirMaster();
    private void MenuNuevo_Click(object sender, RoutedEventArgs e) => AbrirDetalle(null);
    private void MenuConfiguracion_Click(object sender, RoutedEventArgs e) => AbrirConfiguracion();
    private void MenuChat_Click(object sender, RoutedEventArgs e) => AbrirChat();
    private void MenuCerrarSesion_Click(object sender, RoutedEventArgs e) => CerrarSesion();
    private void MenuSalir_Click(object sender, RoutedEventArgs e) => Close();

    private void MenuCascada_Click(object sender, RoutedEventArgs e)
    {
        var i = 0;
        foreach (var ventana in _abiertas.Values.OrderBy(v => Panel.GetZIndex(v)).ToList())
        {
            Canvas.SetLeft(ventana, 20 + i * 32);
            Canvas.SetTop(ventana, 16 + i * 32);
            TraerAlFrente(ventana);
            i++;
        }
        _escalon = i % 8;
    }

    private void MenuCerrarTodas_Click(object sender, RoutedEventArgs e)
    {
        foreach (var ventana in _abiertas.Values.ToList())
            ventana.Cerrar();
        _escalon = 0;
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _reloj.Stop();
        if (!_cerrandoSesion)
            Application.Current.Shutdown();   // la X de la ventana principal cierra la aplicación
    }
}
