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
///   - esquina inferior derecha para redimensionarla
///   - al hacer clic pasa al frente (ZIndex)
///   - botón ✕ para cerrarla
/// </summary>
public sealed class VentanaMdi : Border
{
    private const double AnchoMinimo = 360;
    private const double AltoMinimo = 240;

    private readonly TextBlock _titulo;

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
            Canvas.SetLeft(this, Math.Max(0, Canvas.GetLeft(this) + e.HorizontalChange));
            Canvas.SetTop(this, Math.Max(0, Canvas.GetTop(this) + e.VerticalChange));
        };

        var cerrar = new Button
        {
            Content = "✕",
            Foreground = Brushes.White,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Width = 38,
            Cursor = Cursors.Hand,
            ToolTip = "Cerrar"
        };
        cerrar.Click += (_, _) => Cerrar();

        var cabecera = new Grid { Height = 36, Background = Pincel("#0F172A") };
        cabecera.ColumnDefinitions.Add(new ColumnDefinition());
        cabecera.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cabecera.Children.Add(zonaArrastre);
        cabecera.Children.Add(_titulo);
        Grid.SetColumn(cerrar, 1);
        cabecera.Children.Add(cerrar);

        // ---------- esquina para redimensionar ----------
        var esquina = new Thumb
        {
            Width = 14,
            Height = 14,
            Cursor = Cursors.SizeNWSE,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Opacity = 0.4
        };
        esquina.DragDelta += (_, e) =>
        {
            Width = Math.Max(AnchoMinimo, Width + e.HorizontalChange);
            Height = Math.Max(AltoMinimo, Height + e.VerticalChange);
        };

        // ---------- montaje ----------
        var cuerpo = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(cabecera, Dock.Top);
        cuerpo.Children.Add(cabecera);
        cuerpo.Children.Add(contenido);

        var raiz = new Grid();
        raiz.Children.Add(cuerpo);
        raiz.Children.Add(esquina);
        Child = raiz;

        // Cualquier clic dentro de la ventana la trae al frente.
        PreviewMouseDown += (_, _) => Activada?.Invoke(this, EventArgs.Empty);
    }

    public void Cerrar()
    {
        (Parent as Panel)?.Children.Remove(this);
        Cerrada?.Invoke(this, EventArgs.Empty);
    }

    private static SolidColorBrush Pincel(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
}
