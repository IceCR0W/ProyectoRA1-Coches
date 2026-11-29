using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Modelo.Entidades;

namespace FrontendWPF.Vistas;

/// <summary>
/// VISTA DETAIL: alta de coches nuevos y edición de los existentes.
/// Con soloLectura = true (botón "Ver" del Master) muestra la ficha bloqueada
/// y un botón "Editar" para pasar a modo edición.
/// </summary>
public partial class VistaDetalle : UserControl
{
    private readonly VentanaPrincipal _principal;
    private readonly int? _id;
    private Coche _coche = new();

    public VistaDetalle(VentanaPrincipal principal, int? id, bool soloLectura)
    {
        InitializeComponent();
        _principal = principal;
        _id = id;

        // Valores típicos del dataset para los combos (se puede escribir otro).
        CmbCarroceria.ItemsSource = new[] { "Sedan", "Coupe", "Convertible", "4dr SUV", "2dr SUV", "4dr Hatchback", "2dr Hatchback", "Wagon", "Crew Cab Pickup", "Passenger Minivan" };
        CmbTamanio.ItemsSource = new[] { "Compact", "Midsize", "Large" };
        CmbTransmision.ItemsSource = new[] { "AUTOMATIC", "MANUAL", "AUTOMATED_MANUAL", "DIRECT_DRIVE" };
        CmbTraccion.ItemsSource = new[] { "front wheel drive", "rear wheel drive", "all wheel drive", "four wheel drive" };

        if (id is null)
        {
            BtnEliminar.Visibility = Visibility.Collapsed;
            TxtAnio.Text = DateTime.Now.Year.ToString();
        }

        ModoSoloLectura(soloLectura && id is not null);
        Loaded += async (_, _) =>
        {
            await CargarMarcasAsync();
            if (_id is not null && _coche.Id == 0) await CargarAsync(_id.Value);
        };
    }

    // ------------------------------------------------------------------ carga y pintado

    private async Task CargarAsync(int id)
    {
        Ocupado(true);
        try
        {
            _coche = await App.Api.ObtenerCocheAsync(id);
            Pintar(_coche);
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

    /// <summary>
    /// La marca se elige de un combo con las marcas que ya existen: así se evitan
    /// erratas como "Volkwagen", que crearían una marca nueva por error.
    /// </summary>
    private async Task CargarMarcasAsync()
    {
        try
        {
            var texto = CmbMarca.Text;
            CmbMarca.ItemsSource = await App.Api.ObtenerMarcasAsync();
            CmbMarca.Text = texto;
        }
        catch (Exception ex)
        {
            _principal.ManejarError(ex);
        }
    }

    private void Pintar(Coche c)
    {
        TxtTitulo.Text = $"{c.Marca} {c.ModeloCoche}";
        TxtId.Text = c.Id.ToString();
        CmbMarca.Text = c.Marca;
        TxtModelo.Text = c.ModeloCoche;
        TxtAnio.Text = c.Anio.ToString();
        TxtPrecio.Text = c.Precio.ToString("0.##", CultureInfo.CurrentCulture);
        TxtPotencia.Text = c.PotenciaHp?.ToString() ?? "";
        CmbCarroceria.Text = c.Carroceria ?? "";
        CmbTamanio.Text = c.Tamanio ?? "";
        TxtCombustible.Text = c.Combustible ?? "";
        CmbTransmision.Text = c.Transmision ?? "";
        CmbTraccion.Text = c.Traccion ?? "";
        TxtCilindros.Text = c.Cilindros?.ToString() ?? "";
        TxtPuertas.Text = c.Puertas?.ToString() ?? "";
        TxtPopularidad.Text = c.Popularidad.ToString();
        TxtConsumoCarretera.Text = c.ConsumoCarretera.ToString();
        TxtConsumoCiudad.Text = c.ConsumoCiudad.ToString();
        TxtCategoria.Text = c.CategoriaMercado ?? "";
    }

    /// <summary>Lee y valida el formulario. Devuelve null y muestra el error si algo está mal.</summary>
    private Coche? LeerFormulario()
    {
        var errores = new List<string>();

        string Obligatorio(string valor, string nombre)
        {
            var texto = valor.Trim();
            if (texto.Length == 0) errores.Add($"{nombre} es obligatorio.");
            return texto;
        }

        int Entero(TextBox caja, string nombre, int defecto = 0)
        {
            var texto = caja.Text.Trim();
            if (texto.Length == 0) return defecto;
            if (int.TryParse(texto, out var n)) return n;
            errores.Add($"{nombre} debe ser un número entero.");
            return defecto;
        }

        int? EnteroOpcional(TextBox caja, string nombre)
        {
            var texto = caja.Text.Trim();
            if (texto.Length == 0) return null;
            if (int.TryParse(texto, out var n)) return n;
            errores.Add($"{nombre} debe ser un número entero.");
            return null;
        }

        string? Opcional(string texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

        var marca = Obligatorio(CmbMarca.Text, "La marca");
        var modelo = Obligatorio(TxtModelo.Text, "El modelo");
        var anio = Entero(TxtAnio, "El año");
        if (anio is < 1900 or > 2100) errores.Add("El año debe estar entre 1900 y 2100.");

        // Acepta "45000", "45000,50" o "45000.50" (sin separador de miles, para no confundir 45.000 con 45).
        var textoPrecio = TxtPrecio.Text.Trim().Replace(',', '.');
        if (!decimal.TryParse(textoPrecio, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var precio))
            errores.Add("El precio es obligatorio y debe ser un número (sin puntos de miles).");
        else if (precio < 0)
            errores.Add("El precio no puede ser negativo.");

        var coche = new Coche
        {
            Id = _coche.Id,
            Marca = marca,
            ModeloCoche = modelo,
            Anio = anio,
            Precio = precio,
            PotenciaHp = EnteroOpcional(TxtPotencia, "La potencia"),
            Cilindros = EnteroOpcional(TxtCilindros, "Los cilindros"),
            Puertas = EnteroOpcional(TxtPuertas, "Las puertas"),
            Popularidad = Entero(TxtPopularidad, "La popularidad"),
            ConsumoCarretera = Entero(TxtConsumoCarretera, "El consumo en carretera"),
            ConsumoCiudad = Entero(TxtConsumoCiudad, "El consumo en ciudad"),
            Carroceria = Opcional(CmbCarroceria.Text),
            Tamanio = Opcional(CmbTamanio.Text),
            Combustible = Opcional(TxtCombustible.Text),
            Transmision = Opcional(CmbTransmision.Text),
            Traccion = Opcional(CmbTraccion.Text),
            CategoriaMercado = Opcional(TxtCategoria.Text)
        };

        if (errores.Count == 0)
        {
            TxtError.Visibility = Visibility.Collapsed;
            return coche;
        }

        TxtError.Text = string.Join("\n", errores);
        TxtError.Visibility = Visibility.Visible;
        return null;
    }

    // ------------------------------------------------------------------ botones

    private async void BtnGuardar_Click(object sender, RoutedEventArgs e)
    {
        var coche = LeerFormulario();
        if (coche is null) return;

        Ocupado(true);
        try
        {
            if (coche.Id == 0)
                await App.Api.CrearCocheAsync(coche);     // POST  -> 201 Created
            else
                await App.Api.ActualizarCocheAsync(coche); // PUT   -> 204 No Content

            // recargarMarcas: si el coche trae una marca nueva, que aparezca en el combo del Master.
            await _principal.NotificarCambioDatosAsync(recargarMarcas: true);
            _principal.Cerrar(this);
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

    private async void BtnEliminar_Click(object sender, RoutedEventArgs e)
    {
        if (_coche.Id == 0) return;
        if (MessageBox.Show($"¿Eliminar el coche #{_coche.Id} {_coche.Marca} {_coche.ModeloCoche}?", "Confirmar eliminación",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        Ocupado(true);
        try
        {
            await App.Api.EliminarCocheAsync(_coche.Id);
            await _principal.NotificarCambioDatosAsync(recargarMarcas: true);
            _principal.Cerrar(this);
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

    private void BtnEditar_Click(object sender, RoutedEventArgs e) => ModoSoloLectura(false);

    private void BtnCancelar_Click(object sender, RoutedEventArgs e) => _principal.Cerrar(this);

    // ------------------------------------------------------------------ utilidades

    private void ModoSoloLectura(bool soloLectura)
    {
        foreach (var caja in new[] { TxtModelo, TxtAnio, TxtPrecio, TxtPotencia, TxtCombustible,
                                     TxtCilindros, TxtPuertas, TxtPopularidad, TxtConsumoCarretera,
                                     TxtConsumoCiudad, TxtCategoria })
            caja.IsReadOnly = soloLectura;

        foreach (var combo in new[] { CmbMarca, CmbCarroceria, CmbTamanio, CmbTransmision, CmbTraccion })
            combo.IsEnabled = !soloLectura;

        BtnGuardar.Visibility = soloLectura ? Visibility.Collapsed : Visibility.Visible;
        BtnEditar.Visibility = soloLectura ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Ocupado(bool ocupado)
    {
        Progreso.Visibility = ocupado ? Visibility.Visible : Visibility.Collapsed;
        BtnGuardar.IsEnabled = BtnEliminar.IsEnabled = !ocupado;
    }
}
