using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace FrontendWPF.Controles;

/// <summary>
/// VENTANA HIJA MDI.
/// WPF no incluye MDI (Multiple Document Interface): existía en WinForms, no en WPF.
/// Lo implementamos con un control propio que vive dentro de un Canvas de la
/// ventana principal y se comporta como una ventana:
///   - barra de título que se arrastra para moverla (Thumb + DragDelta)
///   - bordes derecho/inferior y esquina para redimensionarla
///   - botón □ o doble clic en el título para maximizar / restaurar
///   - nunca se sale del escritorio: ni moviéndola, ni agrandándola, ni al cambiar
///     el tamaño de la ventana principal (así los botones Guardar/Cancelar siempre se ven)
///   - al hacer clic pasa al frente (ZIndex)
///   - botón ✕ para cerrarla
/// </summary>
public sealed class VentanaMdi : Border
{
    private const double AnchoMinimo = 360;
    private const double AltoMinimo = 240;

    private readonly TextBlock _titulo;
    private readonly Button _maximizar;

    // Posición y tamaño antes de maximizar, para poder restaurar.
    private Rect? _antesDeMaximizar;

    public event EventHandler? Activada;
    public event EventHandler? Cerrada;

    /// <summary>La vista que contiene (VistaMaster, VistaDetalle...).</summary>
    public FrameworkElement Contenido { get; }

    public string Titulo
    {
        get => _titulo.Text;
        set => _titulo.Text = value;
    }

    public VentanaMdi(string titulo, FrameworkElement contenido, double ancho, double alto)
    {
        Contenido = contenido;
        Width = ancho;
        Height = alto;
        Background = Brushes.White;
        BorderBrush = Pincel("#94A3B8");
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(8);
        Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 3, Opacity = 0.25 };

        // ---------- barra de título ----------
        _titulo = new TextBlock
        {
            Text = titulo,
            Foreground = Brushes.White,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            IsHitTestVisible = false            // deja pasar el ratón al Thumb de debajo
        };

        var zonaArrastre = new Thumb { Opacity = 0, Cursor = Cursors.SizeAll };
        zonaArrastre.DragDelta += (_, e) =>
        {
            if (_antesDeMaximizar is not null) return;   // maximizada: no se mueve
            Canvas.SetLeft(this, Canvas.GetLeft(this) + e.HorizontalChange);
            Canvas.SetTop(this, Canvas.GetTop(this) + e.VerticalChange);
            AjustarAlEscritorio();
        };
        // Doble clic en la barra de título = maximizar / restaurar (como en Windows).
        zonaArrastre.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2) { AlternarMaximizado(); e.Handled = true; }
        };

        _maximizar = BotonCabecera("□", "Maximizar");
        _maximizar.Click += (_, _) => AlternarMaximizado();

        var cerrar = BotonCabecera("✕", "Cerrar");
        cerrar.Click += (_, _) => Cerrar();

        var cabecera = new Grid { Height = 36, Background = Pincel("#0F172A") };
        cabecera.ColumnDefinitions.Add(new ColumnDefinition());
        cabecera.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cabecera.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cabecera.Children.Add(zonaArrastre);
        cabecera.Children.Add(_titulo);
        Grid.SetColumn(_maximizar, 1);
        cabecera.Children.Add(_maximizar);
        Grid.SetColumn(cerrar, 2);
        cabecera.Children.Add(cerrar);

        // ---------- bordes y esquina para redimensionar ----------
        var bordeDerecho = ZonaRedimension(Cursors.SizeWE, HorizontalAlignment.Right, VerticalAlignment.Stretch, 6, double.NaN);
        bordeDerecho.DragDelta += (_, e) => Redimensionar(e.HorizontalChange, 0);

        var bordeInferior = ZonaRedimension(Cursors.SizeNS, HorizontalAlignment.Stretch, VerticalAlignment.Bottom, double.NaN, 6);
        bordeInferior.DragDelta += (_, e) => Redimensionar(0, e.VerticalChange);

        var esquina = ZonaRedimension(Cursors.SizeNWSE, HorizontalAlignment.Right, VerticalAlignment.Bottom, 14, 14);
        esquina.Opacity = 0.4;
        esquina.DragDelta += (_, e) => Redimensionar(e.HorizontalChange, e.VerticalChange);

        // ---------- montaje ----------
        var cuerpo = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(cabecera, Dock.Top);
        cuerpo.Children.Add(cabecera);
        cuerpo.Children.Add(contenido);

        var raiz = new Grid();
        raiz.Children.Add(cuerpo);
        raiz.Children.Add(bordeDerecho);
        raiz.Children.Add(bordeInferior);
        raiz.Children.Add(esquina);
        Child = raiz;

        // Al añadirla al Canvas: si es más grande que el escritorio, se encoge para caber.
        Loaded += (_, _) => AjustarAlEscritorio();

        // Cualquier clic dentro de la ventana la trae al frente.
        PreviewMouseDown += (_, _) => Activada?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Maximiza la ventana hija para que ocupe todo el escritorio MDI, o la restaura.</summary>
    public void AlternarMaximizado()
    {
        if (Parent is not Canvas escritorio) return;

        if (_antesDeMaximizar is { } anterior)
        {
            Canvas.SetLeft(this, anterior.X);
            Canvas.SetTop(this, anterior.Y);
            Width = anterior.Width;
            Height = anterior.Height;
            _antesDeMaximizar = null;
            _maximizar.Content = "□";
            _maximizar.ToolTip = "Maximizar";
        }
        else
        {
            _antesDeMaximizar = new Rect(Canvas.GetLeft(this), Canvas.GetTop(this), Width, Height);
            Canvas.SetLeft(this, 0);
            Canvas.SetTop(this, 0);
            Width = escritorio.ActualWidth;
            Height = escritorio.ActualHeight;
            _maximizar.Content = "❐";
            _maximizar.ToolTip = "Restaurar";
        }
    }

    private void Redimensionar(double incrementoAncho, double incrementoAlto)
    {
        if (_antesDeMaximizar is not null) return;   // maximizada: tamaño fijo
        Width = Math.Max(AnchoMinimo, Width + incrementoAncho);
        Height = Math.Max(AltoMinimo, Height + incrementoAlto);

        // Límite: el borde derecho e inferior no pueden pasar del borde del escritorio.
        if (Parent is Canvas escritorio && escritorio.ActualWidth > 0)
        {
            Width = Math.Max(AnchoMinimo, Math.Min(Width, escritorio.ActualWidth - Canvas.GetLeft(this)));
            Height = Math.Max(AltoMinimo, Math.Min(Height, escritorio.ActualHeight - Canvas.GetTop(this)));
        }
    }

    /// <summary>
    /// Mete la ventana entera dentro del escritorio (Canvas): reduce el tamaño si no cabe
    /// y la recoloca si se sale por algún lado. Se llama al moverla, al abrirla y cuando
    /// cambia el tamaño de la ventana principal.
    /// </summary>
    public void AjustarAlEscritorio()
    {
        if (Parent is not Canvas escritorio || escritorio.ActualWidth <= 0) return;

        if (_antesDeMaximizar is not null)          // maximizada: sigue al escritorio
        {
            Width = escritorio.ActualWidth;
            Height = escritorio.ActualHeight;
            return;
        }

        Width = Math.Min(Width, Math.Max(AnchoMinimo, escritorio.ActualWidth));
        Height = Math.Min(Height, Math.Max(AltoMinimo, escritorio.ActualHeight));
        Canvas.SetLeft(this, Limitar(Canvas.GetLeft(this), escritorio.ActualWidth - Width));
        Canvas.SetTop(this, Limitar(Canvas.GetTop(this), escritorio.ActualHeight - Height));
    }

    /// <summary>Entre 0 y máximo (si máximo es negativo, 0: se ve al menos la barra de título).</summary>
    private static double Limitar(double valor, double maximo) =>
        Math.Max(0, Math.Min(double.IsNaN(valor) ? 0 : valor, maximo));

    private static Thumb ZonaRedimension(Cursor cursor, HorizontalAlignment horizontal, VerticalAlignment vertical, double ancho, double alto) =>
        new()
        {
            Cursor = cursor,
            HorizontalAlignment = horizontal,
            VerticalAlignment = vertical,
            Width = ancho,
            Height = alto,
            Opacity = 0      // invisible, pero recibe el ratón
        };

    private static Button BotonCabecera(string texto, string ayuda) =>
        new()
        {
            Content = texto,
            Foreground = Brushes.White,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Width = 38,
            FontSize = 14,
            Cursor = Cursors.Hand,
            ToolTip = ayuda
        };

    public void Cerrar()
    {
        (Parent as Panel)?.Children.Remove(this);
        Cerrada?.Invoke(this, EventArgs.Empty);
    }

    private static SolidColorBrush Pincel(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
}
