using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Modelo.Entidades;
using Modelo.Utilidades;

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

    // ---- Unidades del editor ----
    // La BD guarda dólares y MPG enteros. El editor muestra la unidad que elija el usuario.
    // Guardamos el valor ORIGINAL y el texto con que se pintó: si el usuario no toca la caja,
    // se reutiliza el original y así cambiar de unidad no introduce errores de redondeo.
    private bool _precioEnEuros = true;
    private bool _consumoEnLitros = true;
    private bool _sincronizandoCombos;
    private readonly Dictionary<TextBox, (decimal Valor, string Texto)> _pintado = new();

    public VistaDetalle(VentanaPrincipal principal, int? id, bool soloLectura)
    {
        InitializeComponent();
        _principal = principal;
        _id = id;

        // Por defecto, unidades españolas (el handler aún no convierte nada: las cajas están vacías).
        CmbUnidadPrecio.SelectedIndex = 0;      // €
        CmbUnidadCarretera.SelectedIndex = 0;   // L/100 km
        CmbUnidadCiudad.SelectedIndex = 0;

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
        PintarPrecio(c.Precio);
        TxtPotencia.Text = c.PotenciaHp?.ToString() ?? "";
        CmbCarroceria.Text = c.Carroceria ?? "";
        CmbTamanio.Text = c.Tamanio ?? "";
        TxtCombustible.Text = c.Combustible ?? "";
        CmbTransmision.Text = c.Transmision ?? "";
        CmbTraccion.Text = c.Traccion ?? "";
        TxtCilindros.Text = c.Cilindros?.ToString() ?? "";
        TxtPuertas.Text = c.Puertas?.ToString() ?? "";
        TxtPopularidad.Text = c.Popularidad.ToString();
        PintarConsumo(TxtConsumoCarretera, c.ConsumoCarretera);
        PintarConsumo(TxtConsumoCiudad, c.ConsumoCiudad);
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
        var precioUsd = LeerPrecioUsd();
        if (precioUsd is null)
            errores.Add("El precio es obligatorio y debe ser un número positivo (sin puntos de miles).");

        int Consumo(TextBox caja, string nombre)
        {
            var mpg = LeerMpg(caja);
            if (mpg is not null) return mpg.Value;
            errores.Add($"{nombre} debe ser un número positivo, por ejemplo 5,2.");
            return 0;
        }

        var coche = new Coche
        {
            Id = _coche.Id,
            Marca = marca,
            ModeloCoche = modelo,
            Anio = anio,
            Precio = Math.Round(precioUsd ?? 0, 2),
            PotenciaHp = EnteroOpcional(TxtPotencia, "La potencia"),
            Cilindros = EnteroOpcional(TxtCilindros, "Los cilindros"),
            Puertas = EnteroOpcional(TxtPuertas, "Las puertas"),
            Popularidad = Entero(TxtPopularidad, "La popularidad"),
            ConsumoCarretera = Consumo(TxtConsumoCarretera, "El consumo en carretera"),
            ConsumoCiudad = Consumo(TxtConsumoCiudad, "El consumo en ciudad"),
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

    // ------------------------------------------------------------------ unidades

    /// <summary>Número escrito por el usuario: admite coma o punto decimal. Null si no es válido.</summary>
    private static decimal? LeerNumero(string texto)
    {
        texto = texto.Trim().Replace(',', '.');
        return decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) ? n : null;
    }

    private void Recordar(TextBox caja, decimal valor) => _pintado[caja] = (valor, caja.Text);

    /// <summary>Si la caja sigue con el texto que pintamos, devuelve el valor original sin redondear.</summary>
    private bool SinTocar(TextBox caja, out decimal original)
    {
        original = 0;
        if (!_pintado.TryGetValue(caja, out var p) || p.Texto != caja.Text) return false;
        original = p.Valor;
        return true;
    }

    private void PintarPrecio(decimal dolares)
    {
        var valor = _precioEnEuros ? Unidades.UsdAEur(dolares) : dolares;
        TxtPrecio.Text = valor.ToString("0.##", CultureInfo.CurrentCulture);
        Recordar(TxtPrecio, dolares);
    }

    /// <summary>Precio en dólares (lo que guarda la BD), o null si no es válido.</summary>
    private decimal? LeerPrecioUsd()
    {
        if (SinTocar(TxtPrecio, out var original)) return original;
        var n = LeerNumero(TxtPrecio.Text);
        if (n is null) return null;
        return _precioEnEuros ? Unidades.EurAUsd(n.Value) : n.Value;
    }

    private void PintarConsumo(TextBox caja, int mpg)
    {
        caja.Text = mpg <= 0 ? ""
                  : _consumoEnLitros ? Unidades.MpgAL100(mpg).ToString("0.0", CultureInfo.CurrentCulture)
                  : mpg.ToString();
        Recordar(caja, mpg);
    }

    /// <summary>Consumo en MPG entero (lo que guarda la BD). Vacío = 0 (desconocido). Null si no es válido.</summary>
    private int? LeerMpg(TextBox caja)
    {
        if (SinTocar(caja, out var original)) return (int)original;
        if (caja.Text.Trim().Length == 0) return 0;
        var n = LeerNumero(caja.Text);
        if (n is null || n <= 0) return null;
        return _consumoEnLitros ? Unidades.L100AMpg(n.Value) : (int)Math.Round(n.Value, MidpointRounding.AwayFromZero);
    }

    private void CmbUnidadPrecio_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (TxtPrecio is null) return;                    // aún en InitializeComponent
        var dolares = LeerPrecioUsd();                    // se lee con la unidad ANTERIOR
        _precioEnEuros = CmbUnidadPrecio.SelectedIndex == 0;
        if (dolares is not null) PintarPrecio(dolares.Value);
    }

    private void CmbUnidadConsumo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_sincronizandoCombos || TxtConsumoCiudad is null || CmbUnidadCiudad is null) return;

        var carretera = LeerMpg(TxtConsumoCarretera);
        var ciudad = LeerMpg(TxtConsumoCiudad);
        var combo = (ComboBox)sender;
        _consumoEnLitros = combo.SelectedIndex == 0;

        // Los dos consumos usan siempre la misma unidad.
        _sincronizandoCombos = true;
        CmbUnidadCarretera.SelectedIndex = CmbUnidadCiudad.SelectedIndex = combo.SelectedIndex;
        _sincronizandoCombos = false;

        if (carretera is not null) PintarConsumo(TxtConsumoCarretera, carretera.Value);
        if (ciudad is not null) PintarConsumo(TxtConsumoCiudad, ciudad.Value);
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
