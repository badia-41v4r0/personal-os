using System.Text.RegularExpressions;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace PersonalOS.App;

/// <summary>Piezas de interfaz construidas en código con la paleta Calma.</summary>
public static class Ui
{
    public static readonly FontFamily Serif = new("Georgia");

    public static TextBlock T(string texto, double tam = 14, bool negrita = false, Brush? color = null,
        bool serif = false, bool cursiva = false, bool seleccionable = false, int maxLineas = 0)
    {
        var t = new TextBlock
        {
            Text = texto,
            FontSize = tam,
            Foreground = color ?? Calma.Ink,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = seleccionable,
        };
        if (negrita) t.FontWeight = FontWeights.SemiBold;
        if (serif) t.FontFamily = Serif;
        if (cursiva) t.FontStyle = Windows.UI.Text.FontStyle.Italic;
        if (maxLineas > 0) { t.MaxLines = maxLineas; t.TextTrimming = TextTrimming.CharacterEllipsis; }
        return t;
    }

    /// <summary>Texto con **negritas**, *cursiva* y `código` en línea (el resto va tal cual).</summary>
    public static TextBlock Rico(string texto, double tam = 14, Brush? color = null)
    {
        var t = new TextBlock { FontSize = tam, Foreground = color ?? Calma.Ink, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        foreach (var parte in Regex.Split(texto, @"(\*\*[^*\n]+\*\*|`[^`\n]+`|(?<![*\w])\*[^*\n]+\*(?![*\w]))"))
        {
            if (parte.Length == 0) continue;
            if (parte.StartsWith("**") && parte.EndsWith("**") && parte.Length > 4)
                t.Inlines.Add(new Run { Text = parte[2..^2], FontWeight = FontWeights.Bold });
            else if (parte.StartsWith('`') && parte.EndsWith('`') && parte.Length > 2)
                t.Inlines.Add(new Run { Text = parte[1..^1], FontFamily = new FontFamily("Consolas") });
            else if (parte.StartsWith('*') && parte.EndsWith('*') && parte.Length > 2)
                t.Inlines.Add(new Run { Text = parte[1..^1], FontStyle = Windows.UI.Text.FontStyle.Italic });
            else
                t.Inlines.Add(new Run { Text = parte });
        }
        return t;
    }

    public static StackPanel V(double espacio, params UIElement[] hijos)
    {
        var s = new StackPanel { Spacing = espacio };
        foreach (var h in hijos) s.Children.Add(h);
        return s;
    }

    public static StackPanel H(double espacio, params UIElement[] hijos)
    {
        var s = new StackPanel { Spacing = espacio, Orientation = Orientation.Horizontal };
        foreach (var h in hijos) s.Children.Add(h);
        return s;
    }

    /// <summary>Una fila con columnas: "*" , "Auto" o un número de píxeles.</summary>
    public static Grid Fila(string[] columnas, params UIElement[] hijos)
    {
        var g = new Grid { ColumnSpacing = 12 };
        foreach (var c in columnas)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = c == "*" ? new GridLength(1, GridUnitType.Star)
                      : c == "Auto" ? GridLength.Auto
                      : new GridLength(double.Parse(c, System.Globalization.CultureInfo.InvariantCulture)),
            });
        }
        for (var i = 0; i < hijos.Length; i++)
        {
            Grid.SetColumn((FrameworkElement)hijos[i], i);
            g.Children.Add(hijos[i]);
        }
        return g;
    }

    public static Border Tarjeta(UIElement hijo, Brush? fondo = null, double relleno = 16) => new()
    {
        Child = hijo,
        Background = fondo ?? Calma.Surface,
        BorderBrush = Calma.Line,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(14),
        Padding = new Thickness(relleno),
    };

    public static Border Pastilla(string texto, Tono tono = Tono.Neutro)
    {
        var (fondo, color) = Calma.De(tono);
        return new Border
        {
            Background = fondo,
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(8, 2, 8, 3),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new TextBlock { Text = texto.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = color },
        };
    }

    public static Button Boton(string texto, Action alPulsar, Brush? fondo = null, Brush? color = null, bool ancho = false)
    {
        var f = fondo ?? Calma.Fill;
        var c = color ?? Calma.Ink;
        var b = new Button
        {
            Content = texto,
            Background = f,
            Foreground = c,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 8, 16, 8),
            MinHeight = 36,
        };
        if (ancho) b.HorizontalAlignment = HorizontalAlignment.Stretch;
        foreach (var k in new[] { "ButtonBackground", "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) b.Resources[k] = f;
        foreach (var k in new[] { "ButtonForeground", "ButtonForegroundPointerOver", "ButtonForegroundPressed" }) b.Resources[k] = c;
        b.Click += (_, _) => alPulsar();
        return b;
    }

    public static Button Principal(string texto, Action alPulsar, bool ancho = false) =>
        Boton(texto, alPulsar, Calma.Acc, Calma.Blanco, ancho);

    public static Button Suave(string texto, Tono tono, Action alPulsar, bool ancho = false)
    {
        var (fondo, color) = Calma.De(tono);
        return Boton(texto, alPulsar, fondo, color, ancho);
    }

    public static Border Aviso(string mensaje, Action? reintentar = null)
    {
        var fila = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        fila.Children.Add(new FontIcon { Glyph = "", Foreground = Calma.Bad, FontSize = 16 });
        var t = T(mensaje);
        t.MaxWidth = 640;
        fila.Children.Add(t);
        if (reintentar is not null)
            fila.Children.Add(Boton("Reintentar", reintentar, Calma.BadSoft, Calma.Bad));
        return new Border { Background = Calma.BadSoft, CornerRadius = new CornerRadius(12), Padding = new Thickness(14), Child = fila };
    }

    public static TextBlock Seccion(string texto) => new()
    {
        Text = texto.ToUpperInvariant(),
        FontSize = 12,
        FontWeight = FontWeights.Bold,
        Foreground = Calma.Ink,
        CharacterSpacing = 80,
        Margin = new Thickness(0, 6, 0, 0),
    };

    public static Border Regla(Brush? color = null, double alto = 1) => new()
    {
        Height = alto,
        Background = color ?? Calma.Line,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    public static StackPanel Vacio(string titulo, string detalle = "")
    {
        var s = V(6, T(titulo, 16, true), T(detalle, 13, color: Calma.T2));
        s.Padding = new Thickness(24);
        s.HorizontalAlignment = HorizontalAlignment.Center;
        foreach (var h in s.Children.OfType<TextBlock>()) h.TextAlignment = TextAlignment.Center;
        if (detalle.Length == 0) s.Children.RemoveAt(1);
        return s;
    }

    public static TextBox Campo(string pista, string texto = "") => new()
    {
        PlaceholderText = pista,
        Text = texto,
        MinHeight = 40,
        Background = Calma.Surface,
        BorderBrush = Calma.Line2,
        CornerRadius = new CornerRadius(10),
    };

    /// <summary>Contenedor de página: desplazable, centrado y con ancho máximo.</summary>
    public static ScrollViewer Pagina(UIElement contenido, double anchoMax = 880)
    {
        var host = new Grid { Padding = new Thickness(32, 24, 32, 32) };
        if (contenido is FrameworkElement fe)
        {
            fe.MaxWidth = anchoMax;
            fe.HorizontalAlignment = HorizontalAlignment.Stretch;   // con MaxWidth queda centrado
        }
        host.Children.Add(contenido);
        return new ScrollViewer { Content = host, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    /// <summary>Un diálogo sencillo con texto y un botón de cerrar.</summary>
    public static async Task Dialogo(XamlRoot raiz, string titulo, UIElement contenido, string cerrar = "Cerrar")
    {
        var d = new ContentDialog { XamlRoot = raiz, Title = titulo, Content = contenido, CloseButtonText = cerrar };
        await d.ShowAsync();
    }

    /// <summary>Selector de pestañas (SelectorBar) con un texto por segmento.</summary>
    public static SelectorBar Segmentos(IReadOnlyList<string> etiquetas, int seleccionado, Action<int> alCambiar)
    {
        var barra = new SelectorBar();
        for (var i = 0; i < etiquetas.Count; i++)
            barra.Items.Add(new SelectorBarItem { Text = etiquetas[i], IsSelected = i == seleccionado });
        var actual = seleccionado;
        barra.SelectionChanged += (s, _) =>
        {
            var idx = s.Items.IndexOf(s.SelectedItem);
            if (idx < 0 || idx == actual) return;   // evita bucles al crear la barra
            actual = idx;
            alCambiar(idx);
        };
        return barra;
    }
}
