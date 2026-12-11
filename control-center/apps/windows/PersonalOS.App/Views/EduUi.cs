using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Piezas compartidas por las pantallas de Carrera, Educación, Conocimiento y Proyectos.</summary>
internal static class EduUi
{
    /// <summary>Título grande con botón de volver a la izquierda y acciones a la derecha.</summary>
    public static UIElement Cabecera(string titulo, string? detalle, string volver, params UIElement[] acciones)
    {
        var atras = Ui.Boton(volver, () => App.Ventana?.Atras());
        atras.VerticalAlignment = VerticalAlignment.Top;
        var textos = Ui.V(2, Ui.T(titulo, 28, true, serif: true));
        if (!string.IsNullOrEmpty(detalle)) textos.Children.Add(Ui.T(detalle!, 13, color: Calma.T2));
        var der = Ui.H(8, acciones);
        der.VerticalAlignment = VerticalAlignment.Top;
        return Ui.Fila(new[] { "Auto", "*", "Auto" }, atras, textos, der);
    }

    /// <summary>Abre una pantalla del panel web dentro de la app («Ver en el panel»).</summary>
    public static Button VerEnPanel(string texto, string ruta, string titulo) =>
        Ui.Suave(texto, Tono.Acc, () => App.Ventana?.Abrir(new PanelPage(new PanelArgs(ruta, titulo))));

    /// <summary>La dirección si es http o https; si no, null.</summary>
    public static Uri? Web(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp) ? u : null;

    /// <summary>Un texto que abre una dirección web en el navegador (o texto normal si la dirección no vale).</summary>
    public static UIElement Enlace(string texto, string? url, double tam = 14, bool negrita = true)
    {
        if (Web(url) is not { } u) return Ui.T(texto, tam, negrita);
        var b = new HyperlinkButton
        {
            Content = new TextBlock { Text = texto, FontSize = tam, TextWrapping = TextWrapping.Wrap, FontWeight = negrita ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal },
            NavigateUri = u,
            Padding = new Thickness(0),
        };
        return b;
    }

    /// <summary>Una tarjeta (u otra pieza) que se puede pulsar.</summary>
    public static Button Clicable(UIElement contenido, Action alPulsar)
    {
        var transparente = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var b = new Button
        {
            Content = contenido,
            Padding = new Thickness(0),
            Background = transparente,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        foreach (var k in new[] { "ButtonBackground", "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) b.Resources[k] = transparente;
        b.Click += (s, e) => alPulsar();
        return b;
    }

    /// <summary>Un aviso de que la cuenta solo puede ver (no cambiar).</summary>
    public static UIElement SoloLectura(string texto) => Ui.T("🔒  " + texto, 13, color: Calma.T2);

    public static UIElement Cifra(string valor, string pie, double tam = 22) =>
        Ui.V(2, Ui.T(valor, tam, true, serif: true), Ui.T(pie, 12, color: Calma.T2));

    public static ProgressBar Barra(double valor, double total)
    {
        var max = Math.Max(total, 1);
        return new ProgressBar { Minimum = 0, Maximum = max, Value = Math.Min(Math.Max(valor, 0), max), Foreground = Calma.Acc };
    }

    /// <summary>Un texto pequeño en mayúsculas (como «Cómo vas»).</summary>
    public static TextBlock Sobretitulo(string texto, Microsoft.UI.Xaml.Media.Brush? color = null)
    {
        var t = Ui.T(texto.ToUpperInvariant(), 11, true, color ?? Calma.T2);
        t.CharacterSpacing = 80;
        return t;
    }

    /// <summary>Una fila con casilla: bloque, objetivo, entrega o tarea. <paramref name="alternar"/> recibe el valor nuevo.</summary>
    public static UIElement FilaMarca(string texto, bool hecho, bool habilitado, Action<bool> alternar,
        string? detalle = null, string? aviso = null, UIElement? extra = null)
    {
        var t = Ui.T(texto, 14, color: hecho ? Calma.T2 : Calma.Ink);
        if (hecho) t.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
        var caja = new CheckBox { IsChecked = hecho, IsEnabled = habilitado, MinWidth = 0, Padding = new Thickness(0) };
        caja.Click += (s, e) => alternar(caja.IsChecked == true);
        var derecha = Ui.V(4);
        derecha.HorizontalAlignment = HorizontalAlignment.Right;
        if (!string.IsNullOrEmpty(detalle)) derecha.Children.Add(Ui.T(detalle!, 12, color: Calma.T2));
        if (!string.IsNullOrEmpty(aviso)) derecha.Children.Add(Ui.Pastilla(aviso!, Tono.Bad));
        var cols = new List<string> { "32", "*", "Auto" };
        var hijos = new List<UIElement> { caja, t, derecha };
        if (extra is not null) { cols.Add("Auto"); hijos.Add(extra); }
        return Ui.Tarjeta(Ui.Fila(cols.ToArray(), hijos.ToArray()), relleno: 10);
    }

    /// <summary>
    /// Un formulario en un diálogo. <paramref name="guardar"/> devuelve null si todo fue bien o el texto del error:
    /// con error el diálogo se queda abierto y lo enseña. Devuelve true si se guardó.
    /// </summary>
    public static async Task<bool> Formulario(XamlRoot? raiz, string titulo, UIElement contenido, string principal,
        Func<Task<string?>> guardar, bool puedeGuardar = true)
    {
        var error = Ui.T("", 13, color: Calma.Bad);
        error.Visibility = Visibility.Collapsed;
        var dialogo = new ContentDialog
        {
            XamlRoot = raiz,
            Title = titulo,
            Content = Ui.V(10, contenido, error),
            PrimaryButtonText = principal,
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = puedeGuardar,
        };
        var guardado = false;
        dialogo.PrimaryButtonClick += async (s, a) =>
        {
            var diferido = a.GetDeferral();
            try
            {
                var msg = await guardar();
                if (msg is null) guardado = true;
                else
                {
                    a.Cancel = true;
                    error.Text = msg;
                    error.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                a.Cancel = true;
                error.Text = ex.Message;
                error.Visibility = Visibility.Visible;
            }
            finally { diferido.Complete(); }
        };
        await dialogo.ShowAsync();
        return guardado;
    }

    /// <summary>Una caja de varias líneas.</summary>
    public static TextBox CampoLargo(string pista, string texto = "", double alto = 80)
    {
        var c = Ui.Campo(pista, texto);
        c.AcceptsReturn = true;
        c.TextWrapping = TextWrapping.Wrap;
        c.MinHeight = alto;
        return c;
    }
}
