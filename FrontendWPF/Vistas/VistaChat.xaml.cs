using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace FrontendWPF.Vistas;

/// <summary>
/// PANTALLA MCP (Chatbot): consultas en lenguaje natural.
/// La pregunta va a POST /api/mcp/preguntar; el backend decide si la resuelve
/// el enrutador de REGLAS o el LLM, y debajo de cada respuesta mostramos la ruta,
/// las herramientas MCP usadas y el tiempo, para que se vea la diferencia.
/// </summary>
public partial class VistaChat : UserControl
{
    private static readonly string[] Sugerencias =
    [
        "¿Cuántos coches hay de BMW?",
        "Los 3 coches más potentes de Ferrari",
        "Precio medio de Audi",
        "¿Qué marca tiene los SUV más baratos de media?",
        "¿Cuál es el coche eléctrico con más autonomía en carretera?",
        "Da de alta un Seat Ibiza de 2023 que cuesta 18000 dólares"
    ];

    // Herramientas que modifican datos: si se usan, refrescamos el Master.
    private static readonly HashSet<string> HerramientasDeEscritura = ["crear_coche", "actualizar_precio", "eliminar_coche"];

    private readonly VentanaPrincipal _principal;

    public VistaChat(VentanaPrincipal principal)
    {
        InitializeComponent();
        _principal = principal;

        foreach (var texto in Sugerencias)
        {
            var boton = new Button { Content = texto, Style = (Style)FindResource("BotonSugerencia") };
            boton.Click += async (_, _) => await EnviarAsync(texto);
            PanelSugerencias.Children.Add(boton);
        }

        AnadirMensaje("¡Hola! Pregúntame lo que quieras sobre los coches de la base de datos. " +
                      "También puedo crear, cambiar el precio o eliminar coches.", esUsuario: false);
        Loaded += (_, _) => TxtPrompt.Focus();
    }

    private async void BtnEnviar_Click(object sender, RoutedEventArgs e) => await EnviarAsync(TxtPrompt.Text);

    private async void TxtPrompt_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) await EnviarAsync(TxtPrompt.Text);
    }

    private void TxtPrompt_TextChanged(object sender, TextChangedEventArgs e) =>
        TxtMarcador.Visibility = TxtPrompt.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private async Task EnviarAsync(string pregunta)
    {
        pregunta = pregunta.Trim();
        if (pregunta.Length == 0 || !BtnEnviar.IsEnabled) return;

        AnadirMensaje(pregunta, esUsuario: true);
        TxtPrompt.Clear();
        Ocupado(true);

        try
        {
            // Puede tardar varios segundos si va al LLM: gracias a await la ventana no se congela.
            var respuesta = await App.Api.PreguntarAsync(pregunta);

            var herramientas = respuesta.Herramientas.Count > 0 ? string.Join(", ", respuesta.Herramientas) : "ninguna";
            AnadirMensaje(respuesta.Respuesta, esUsuario: false,
                pie: $"Ruta: {respuesta.Ruta}  ·  Herramientas MCP: {herramientas}  ·  {respuesta.Milisegundos:N0} ms",
                ruta: respuesta.Ruta);

            if (respuesta.Herramientas.Any(HerramientasDeEscritura.Contains))
                await _principal.NotificarCambioDatosAsync(recargarMarcas: true);
        }
        catch (Exception ex)
        {
            AnadirMensaje("Error: " + ex.Message, esUsuario: false);
        }
        finally
        {
            Ocupado(false);
            TxtPrompt.Focus();
        }
    }

    private void AnadirMensaje(string texto, bool esUsuario, string? pie = null, string? ruta = null)
    {
        var bloque = new StackPanel
        {
            HorizontalAlignment = esUsuario ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            MaxWidth = 560,
            Margin = new Thickness(0, 4, 0, 6)
        };

        bloque.Children.Add(new TextBlock
        {
            Text = esUsuario ? "Usuario:" : "Chatbot:",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = Pincel("#64748B"),
            Margin = new Thickness(2, 0, 0, 2),
            HorizontalAlignment = esUsuario ? HorizontalAlignment.Right : HorizontalAlignment.Left
        });

        bloque.Children.Add(new Border
        {
            Background = Pincel(esUsuario ? "#DBEAFE" : "#F1F5F9"),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 8, 12, 8),
            Child = new TextBox   // TextBox de solo lectura: permite seleccionar y copiar la respuesta
            {
                Text = texto,
                TextWrapping = TextWrapping.Wrap,
                IsReadOnly = true,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Padding = new Thickness(0),
                FontSize = 13
            }
        });

        if (pie is not null)
        {
            bloque.Children.Add(new TextBlock
            {
                Text = pie,
                FontSize = 11,
                Margin = new Thickness(4, 3, 0, 0),
                Foreground = Pincel(ruta == "Reglas" ? "#16A34A" : ruta == "LLM" ? "#7C3AED" : "#94A3B8")
            });
        }

        PanelMensajes.Children.Add(bloque);
        Scroll.ScrollToEnd();
    }

    private void Ocupado(bool ocupado)
    {
        Progreso.Visibility = ocupado ? Visibility.Visible : Visibility.Collapsed;
        BtnEnviar.IsEnabled = !ocupado;
        foreach (var boton in PanelSugerencias.Children.OfType<Button>()) boton.IsEnabled = !ocupado;
    }

    private static SolidColorBrush Pincel(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
}
