using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Modelo.Dtos;
using Modelo.Entidades;

namespace FrontendWPF.Vistas;

/// <summary>
/// VISTA MASTER: lista los coches (paginados desde la API, 20 por página) y permite
/// buscarlos, filtrarlos por marca, abrir su Detail y eliminarlos.
///
/// Rendimiento:
///  - Solo se piden 20 filas cada vez (paginación en servidor), no las 11.914.
///  - Todo es async/await: la interfaz no se congela mientras la API responde.
///  - Al escribir en el buscador esperamos 400 ms (debounce) y cancelamos la
///    búsqueda anterior si aún no ha terminado (CancellationToken).
/// </summary>
public partial class VistaMaster : UserControl
{
    private const int TamanioPagina = 20;
    private const string TodasLasMarcas = "Todas las marcas";

    private readonly VentanaPrincipal _principal;
    private readonly DispatcherTimer _retardoBusqueda = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private CancellationTokenSource? _cancelacion;
    private int _pagina = 1;
    private int _totalPaginas = 1;
    private bool _inicializado;

    public VistaMaster(VentanaPrincipal principal)
    {
        InitializeComponent();
        _principal = principal;

        _retardoBusqueda.Tick += async (_, _) =>
        {
            _retardoBusqueda.Stop();
            _pagina = 1;
            await RecargarAsync();
        };

        Loaded += async (_, _) =>
        {
            if (_inicializado) return;
            await CargarMarcasAsync();
            _inicializado = true;
            await RecargarAsync();
        };
    }

    // ------------------------------------------------------------------ carga de datos

    public async Task RecargarAsync(bool recargarMarcas = false)
    {
        if (recargarMarcas) await CargarMarcasAsync();

        // Si había una búsqueda en curso, la cancelamos: solo interesa la última.
        _cancelacion?.Cancel();
        _cancelacion = new CancellationTokenSource();
        var ct = _cancelacion.Token;

        Progreso.Visibility = Visibility.Visible;
        try
        {
            var filtro = new FiltroCoches
            {
                Texto = TxtBuscar.Text,
                Marca = CmbMarca.SelectedItem is string marca && marca != TodasLasMarcas ? marca : null,
                Pagina = _pagina,
                Tamanio = TamanioPagina
            };

            var resultado = await App.Api.BuscarCochesAsync(filtro, ct);

            Tabla.ItemsSource = resultado.Elementos;
            _totalPaginas = Math.Max(1, resultado.TotalPaginas);
            TxtResumen.Text = $"{resultado.Total:N0} registros · Página {resultado.Pagina} de {_totalPaginas}";
            TxtPagina.Text = $"{resultado.Pagina} / {_totalPaginas}";
            BtnAnterior.IsEnabled = _pagina > 1;
            BtnSiguiente.IsEnabled = _pagina < _totalPaginas;
        }
        catch (OperationCanceledException)
        {
            // Una búsqueda más nueva ha sustituido a esta: no es un error.
        }
        catch (Exception ex)
        {
            _principal.ManejarError(ex);
        }
        finally
        {
            if (!ct.IsCancellationRequested) Progreso.Visibility = Visibility.Collapsed;
        }
    }

    private async Task CargarMarcasAsync()
    {
        try
        {
            var seleccionada = CmbMarca.SelectedItem as string;
            var marcas = await App.Api.ObtenerMarcasAsync();

            _inicializado = false;              // que SelectionChanged no dispare búsquedas mientras rellenamos
            CmbMarca.Items.Clear();
            CmbMarca.Items.Add(TodasLasMarcas);
            foreach (var marca in marcas) CmbMarca.Items.Add(marca);
            CmbMarca.SelectedItem = seleccionada is not null && marcas.Contains(seleccionada) ? seleccionada : TodasLasMarcas;
        }
        catch (Exception ex)
        {
            _principal.ManejarError(ex);
        }
        finally
        {
            _inicializado = true;
        }
    }

    // ------------------------------------------------------------------ eventos

    private void TxtBuscar_TextChanged(object sender, TextChangedEventArgs e)
    {
        TxtMarcador.Visibility = TxtBuscar.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!_inicializado) return;
        _retardoBusqueda.Stop();       // reinicia la cuenta atrás en cada tecla
        _retardoBusqueda.Start();
    }

    private async void CmbMarca_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_inicializado) return;
        _pagina = 1;
        await RecargarAsync();
    }

    private async void BtnAnterior_Click(object sender, RoutedEventArgs e)
    {
        if (_pagina <= 1) return;
        _pagina--;
        await RecargarAsync();
    }

    private async void BtnSiguiente_Click(object sender, RoutedEventArgs e)
    {
        if (_pagina >= _totalPaginas) return;
        _pagina++;
        await RecargarAsync();
    }

    private void BtnNuevo_Click(object sender, RoutedEventArgs e) => _principal.AbrirDetalle(null);

    private void BtnVer_Click(object sender, RoutedEventArgs e) =>
        _principal.AbrirDetalle((int)((Button)sender).Tag, soloLectura: true);

    private void BtnEditar_Click(object sender, RoutedEventArgs e) =>
        _principal.AbrirDetalle((int)((Button)sender).Tag);

    private void Tabla_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Tabla.SelectedItem is Coche coche) _principal.AbrirDetalle(coche.Id);
    }

    private async void BtnEliminar_Click(object sender, RoutedEventArgs e)
    {
        if (((Button)sender).Tag is not Coche coche) return;

        var confirmar = MessageBox.Show(
            $"¿Eliminar el coche #{coche.Id} {coche.Marca} {coche.ModeloCoche} ({coche.Anio})?",
            "Confirmar eliminación", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirmar != MessageBoxResult.Yes) return;

        try
        {
            await App.Api.EliminarCocheAsync(coche.Id);
            await RecargarAsync();
        }
        catch (Exception ex)
        {
            _principal.ManejarError(ex);
        }
    }
}
