using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Modelo.Dtos;

namespace FrontendWPF.Vistas;

/// <summary>
/// PANTALLA DE CONFIGURACIÓN:
///   - ver y cambiar el modo de persistencia (el inicial viene de appsettings.json de la API)
///   - importar el dataset de Kaggle a memoria (DataSet) o migrarlo a MySQL (EF)
/// </summary>
public partial class VistaConfiguracion : UserControl
{
    private readonly VentanaPrincipal _principal;

    public VistaConfiguracion(VentanaPrincipal principal)
    {
        InitializeComponent();
        _principal = principal;
        Loaded += async (_, _) => await CargarEstadoAsync();
    }

    private async Task CargarEstadoAsync()
    {
        try
        {
            Pintar(await App.Api.ObtenerConfiguracionAsync());
        }
        catch (Exception ex)
        {
            _principal.ManejarError(ex);
        }

        TxtSesion.Text = $"Usuario: {App.Api.Usuario}  ·  Token JWT válido hasta las {App.Api.ExpiraUtc?.ToLocalTime():HH:mm:ss}  ·  API: {App.Api.UrlBase}";
    }

    private void Pintar(EstadoConfiguracion estado)
    {
        TxtEstado.Text = $"Modo activo: {estado.ModoPersistencia}   ·   Enrutador MCP: {estado.Enrutador} " +
                         "(el enrutador se elige en appsettings.json de la API).";
        RbConectado.IsChecked = estado.ModoPersistencia == "Conectado";
        RbDesconectado.IsChecked = estado.ModoPersistencia == "Desconectado";
    }

    private async void BtnAplicar_Click(object sender, RoutedEventArgs e)
    {
        var modo = RbDesconectado.IsChecked == true ? "Desconectado" : "Conectado";
        Ocupado(true);
        try
        {
            Pintar(await App.Api.CambiarPersistenciaAsync(modo));
            await _principal.NotificarCambioDatosAsync();   // el Master se vuelve a cargar con el nuevo repositorio
        }
        catch (Exception ex)
        {
            _principal.ManejarError(ex);
        }
        finally
        {
            Ocupado(false);
        }
    }

    private async void BtnImportarMemoria_Click(object sender, RoutedEventArgs e) => await ImportarAsync(DestinoImportacion.Memoria);

    private async void BtnImportarMySql_Click(object sender, RoutedEventArgs e) => await ImportarAsync(DestinoImportacion.MySql);

    private async Task ImportarAsync(DestinoImportacion destino)
    {
        Ocupado(true);
        TxtResultado.Foreground = Brushes.Black;
        TxtResultado.Text = destino == DestinoImportacion.Memoria
            ? "Importando a memoria (DataSet) y sincronizando con MySQL por lotes..."
            : "Migrando a MySQL con Entity Framework...";
        try
        {
            // await: la importación tarda unos segundos y la ventana sigue respondiendo (puedes moverla).
            var resultado = await App.Api.ImportarAsync(destino, ChkReemplazar.IsChecked == true);

            TxtResultado.Foreground = (Brush)FindResource("ColorExito");
            TxtResultado.Text = $"✔ {resultado.Importados:N0} coches importados ({resultado.Destino}) en {resultado.Segundos} s.";
            await _principal.NotificarCambioDatosAsync(recargarMarcas: true);
        }
        catch (Exception ex)
        {
            TxtResultado.Foreground = (Brush)FindResource("ColorPeligro");
            TxtResultado.Text = "✖ " + ex.Message;
        }
        finally
        {
            Ocupado(false);
        }
    }

    private void Ocupado(bool ocupado)
    {
        Progreso.Visibility = ocupado ? Visibility.Visible : Visibility.Collapsed;
        BtnAplicar.IsEnabled = BtnImportarMemoria.IsEnabled = BtnImportarMySql.IsEnabled = !ocupado;
    }
}
