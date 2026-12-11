using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using PersonalOS.Core;
using Windows.System;

namespace PersonalOS.App.Views;

public sealed record PanelArgs(string Ruta, string Titulo);

/// <summary>Una pantalla del panel web dentro de la app. Pide un enlace de un solo uso al servidor (/auth/app/puente),
/// que abre una sesión web y redirige a la ruta.</summary>
public sealed class PanelPage : PaginaBase
{
    private readonly PanelArgs _args;
    private readonly WebView2 _web = new();
    private readonly ProgressRing _anillo = new() { IsActive = true, Width = 32, Height = 32, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _errorBox = new() { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(20) };
    private readonly TextBlock _titulo = Ui.T("Panel", 18, true, serif: true);
    private bool _inicializado;

    public PanelPage(PanelArgs args)
    {
        _args = args;
        _titulo.Text = args.Titulo;
        var volver = Ui.Boton("← Áreas", () => App.Ventana?.Atras());
        var recargar = Ui.Boton("Recargar", () => Lanzar(AbrirAsync));
        var cabecera = Ui.Fila(new[] { "Auto", "*", "Auto" }, volver, _titulo, recargar);
        cabecera.Margin = new Thickness(16, 12, 16, 8);

        var cuerpo = new Grid();
        cuerpo.Children.Add(_web);
        cuerpo.Children.Add(_anillo);
        cuerpo.Children.Add(_errorBox);

        var raiz = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() } };
        Grid.SetRow(cuerpo, 1);
        raiz.Children.Add(cabecera);
        raiz.Children.Add(cuerpo);
        Content = raiz;
    }

    protected override void AlMostrar() => Lanzar(AbrirAsync);

    protected override void AlOcultar()
    {
        // Como en el iPhone: la sesión web es de un solo uso, no se queda guardada.
        try { _ = _web.CoreWebView2?.Profile.ClearBrowsingDataAsync(); } catch { }
    }

    private async Task IniciarWebAsync()
    {
        if (_inicializado) return;
        await _web.EnsureCoreWebView2Async();
        var host = M.Client?.BaseUrl.Host;
        _web.CoreWebView2.NavigationStarting += (s, a) =>
        {
            if (!Uri.TryCreate(a.Uri, UriKind.Absolute, out var u)) return;
            if (u.Scheme is "http" or "https")
            {
                // Lo que no es de tu servidor se abre en el navegador, no dentro de la app.
                if (!string.Equals(u.Host, host, StringComparison.OrdinalIgnoreCase))
                {
                    a.Cancel = true;
                    _ = Launcher.LaunchUriAsync(u);
                }
            }
            else if (u.Scheme is not ("about" or "blob" or "data")) a.Cancel = true;
        };
        _web.CoreWebView2.NewWindowRequested += (s, a) =>
        {
            a.Handled = true;
            if (Uri.TryCreate(a.Uri, UriKind.Absolute, out var u) && u.Scheme is "http" or "https")
                _ = Launcher.LaunchUriAsync(u);
        };
        _web.CoreWebView2.NavigationCompleted += (_, _) => _anillo.Visibility = Visibility.Collapsed;
        _inicializado = true;
    }

    private async Task AbrirAsync()
    {
        if (M.Client is not { } c) return;
        _errorBox.Children.Clear();
        _anillo.Visibility = Visibility.Visible;
        try
        {
            await IniciarWebAsync();
            var p = await c.PuenteAsync(_args.Ruta);
            var url = ServerAddress.Resolve(c.BaseUrl, p.Url);
            if (url is null)
            {
                Error("El servidor devolvió un enlace no válido.");
                return;
            }
            _web.CoreWebView2.Navigate(url.AbsoluteUri);
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) Error(m);
        }
    }

    private void Error(string mensaje)
    {
        _anillo.Visibility = Visibility.Collapsed;
        _errorBox.Children.Clear();
        _errorBox.Children.Add(Ui.Aviso(mensaje, () => Lanzar(AbrirAsync)));
    }
}
