using System.Windows;
using ClienteApi;

namespace FrontendWPF;

/// <summary>
/// Pantalla de inicio de sesión: autentica contra la API y obtiene el JWT.
/// Los manejadores son "async void" (lo exige la firma de los eventos) y usan
/// await: mientras la API responde, la ventana sigue respondiendo (no se congela).
/// </summary>
public partial class VentanaLogin : Window
{
    public VentanaLogin()
    {
        InitializeComponent();
        TxtApi.Text = $"API: {App.Api.UrlBase}";
        Loaded += (_, _) => TxtPassword.Focus();
    }

    private async void BtnLogin_Click(object sender, RoutedEventArgs e) => await EntrarAsync(registro: false);

    private async void BtnRegistro_Click(object sender, RoutedEventArgs e) => await EntrarAsync(registro: true);

    private async Task EntrarAsync(bool registro)
    {
        var usuario = TxtUsuario.Text.Trim();
        var password = TxtPassword.Password;
        if (usuario.Length == 0 || password.Length == 0)
        {
            MostrarError("Escribe el usuario y la contraseña.");
            return;
        }

        Ocupado(true);
        try
        {
            if (registro)
                await App.Api.RegistrarAsync(usuario, password);
            else
                await App.Api.LoginAsync(usuario, password);

            DialogResult = true;   // cierra el diálogo: App abre la ventana principal
        }
        catch (ApiException ex)
        {
            MostrarError(ex.Message);
        }
        finally
        {
            Ocupado(false);
        }
    }

    private void Ocupado(bool ocupado)
    {
        BtnLogin.IsEnabled = BtnRegistro.IsEnabled = !ocupado;
        Progreso.Visibility = ocupado ? Visibility.Visible : Visibility.Collapsed;
        if (ocupado) TxtError.Visibility = Visibility.Collapsed;
    }

    private void MostrarError(string mensaje)
    {
        TxtError.Text = mensaje;
        TxtError.Visibility = Visibility.Visible;
    }
}
