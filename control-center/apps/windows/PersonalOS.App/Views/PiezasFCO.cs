using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using PersonalOS.Core;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace PersonalOS.App.Views;

/// <summary>Piezas comunes de las pantallas de Finanzas, Compras y Ocio.</summary>
internal static class PiezasFCO
{
    /// <summary>Título de la pantalla con el botón de volver a las áreas y, a la derecha, lo que se pase.</summary>
    public static Grid Cabecera(string titulo, params UIElement[] derecha)
    {
        var volver = Ui.Boton("← Áreas", () => App.Ventana?.Atras());
        var t = Ui.T(titulo, 28, true, serif: true);
        t.VerticalAlignment = VerticalAlignment.Center;
        var der = Ui.H(8, derecha);
        der.VerticalAlignment = VerticalAlignment.Center;
        return Ui.Fila(new[] { "Auto", "*", "Auto" }, volver, t, der);
    }

    public static UIElement SoloLectura(string que) =>
        Ui.T("🔒  Tu cuenta solo puede ver " + que + ". Para cambiarlo hace falta una cuenta de administrador.", 12, color: Calma.T2);

    /// <summary>Un botón de filtro: resaltado si está activo.</summary>
    public static Button Chip(string texto, bool activo, Action alPulsar) =>
        Ui.Boton(texto, alPulsar, activo ? Calma.AccSoft : Calma.Fill, activo ? Calma.AccInk : Calma.T2);

    /// <summary>Una tarjeta con título de sección, un pie opcional y contenido.</summary>
    public static Border TarjetaSeccion(string titulo, string? pie, params UIElement[] hijos)
    {
        var v = Ui.V(12, Ui.Seccion(titulo));
        if (!string.IsNullOrEmpty(pie)) v.Children.Add(Ui.T(pie!, 12, color: Calma.T2));
        foreach (var h in hijos) v.Children.Add(h);
        return Ui.Tarjeta(v);
    }

    public static Border Cifra(string titulo, string valor) =>
        Ui.Tarjeta(Ui.V(4, Ui.T(titulo, 12, true, Calma.T2), Ui.T(valor, 20, true, serif: true, maxLineas: 1)), relleno: 14);

    /// <summary>Una barra de progreso con su nombre y su detalle.</summary>
    public static UIElement Barra(string nombre, double valor, double total, string detalle, bool mala)
    {
        var max = Math.Max(total, 0.01);
        var pb = new ProgressBar
        {
            Minimum = 0,
            Maximum = max,
            Value = Math.Min(Math.Max(valor, 0), max),
            Foreground = mala ? Calma.Bad : Calma.Acc,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var fila = Ui.Fila(new[] { "*", "Auto" }, Ui.T(nombre, 13, maxLineas: 1), Ui.T(detalle, 12, color: mala ? Calma.Bad : Calma.T2));
        return Ui.V(4, fila, pb);
    }

    /// <summary>Muestra un diálogo con el contenido dado y devuelve el botón con el que se cerró.</summary>
    public static async Task<ContentDialogResult> Dialogo(XamlRoot raiz, string titulo, object contenido, string? primario,
        string cerrar = "Cancelar", string? secundario = null, bool primarioActivo = true, ContentDialog? ya = null)
    {
        var d = ya ?? new ContentDialog();
        d.XamlRoot = raiz;
        d.Title = titulo;
        d.Content = contenido;
        d.CloseButtonText = cerrar;
        if (primario is not null) { d.PrimaryButtonText = primario; d.IsPrimaryButtonEnabled = primarioActivo; }
        if (secundario is not null) d.SecondaryButtonText = secundario;
        d.DefaultButton = primario is not null ? ContentDialogButton.Primary : ContentDialogButton.Close;
        d.Resources["ContentDialogMaxWidth"] = 640.0;
        try { return await d.ShowAsync(); }
        catch (Exception) { return ContentDialogResult.None; }   // ya había otro diálogo abierto
    }

    /// <summary>Una pregunta de sí o no.</summary>
    public static async Task<bool> Confirmar(XamlRoot raiz, string titulo, string detalle, string si) =>
        await Dialogo(raiz, titulo, Ui.T(detalle, 14), si) == ContentDialogResult.Primary;

    /// <summary>Un ComboBox con textos, el elegido y un aviso al cambiar (sin avisar por el valor inicial).</summary>
    public static ComboBox Lista(IEnumerable<string> textos, int elegido, Action<int>? alCambiar = null, double ancho = 0)
    {
        var c = new ComboBox { MinHeight = 36 };
        foreach (var t in textos) c.Items.Add(t);
        c.SelectedIndex = elegido;
        if (ancho > 0) c.Width = ancho;
        if (alCambiar is not null)
            c.SelectionChanged += (s, e) => { if (c.SelectedIndex >= 0) alCambiar(c.SelectedIndex); };
        return c;
    }
}

/// <summary>Reparte los hijos en columnas del mismo ancho (tantas como quepan con un ancho mínimo).</summary>
internal sealed class RejillaFCO : Panel
{
    public double AnchoMinimo { get; set; } = 150;
    public double Espacio { get; set; } = 14;

    private int Columnas(double ancho) => Math.Max(1, (int)((ancho + Espacio) / (AnchoMinimo + Espacio)));

    protected override Size MeasureOverride(Size disponible)
    {
        var ancho = double.IsInfinity(disponible.Width) ? 800 : disponible.Width;
        var cols = Columnas(ancho);
        var celda = (ancho - Espacio * (cols - 1)) / cols;
        double total = 0, fila = 0;
        var i = 0;
        foreach (var h in Children)
        {
            h.Measure(new Size(celda, double.PositiveInfinity));
            fila = Math.Max(fila, h.DesiredSize.Height);
            i++;
            if (i % cols == 0) { total += fila + Espacio; fila = 0; }
        }
        if (i % cols != 0) total += fila + Espacio;
        return new Size(ancho, Math.Max(0, total - Espacio));
    }

    protected override Size ArrangeOverride(Size final)
    {
        var cols = Columnas(final.Width);
        var celda = (final.Width - Espacio * (cols - 1)) / cols;
        double y = 0, fila = 0;
        var i = 0;
        foreach (var h in Children)
        {
            var col = i % cols;
            h.Arrange(new Rect(col * (celda + Espacio), y, celda, h.DesiredSize.Height));
            fila = Math.Max(fila, h.DesiredSize.Height);
            i++;
            if (i % cols == 0) { y += fila + Espacio; fila = 0; }
        }
        return final;
    }
}

/// <summary>Una imagen del servidor. Las fotos piden sesión, así que no sirve una dirección sin más: se descargan
/// con el cliente autenticado (token en la cabecera) y se enseñan desde memoria.</summary>
internal sealed class ImagenRemotaFCO : UserControl
{
    private static readonly Dictionary<string, byte[]> Cache = new();

    // Border es «sealed» en WinUI: el marco va dentro y el fondo se le pasa a él.
    private readonly Border _borde = new();
    public new Brush Background { get => _borde.Background; set => _borde.Background = value; }

    private readonly Image _img = new();
    private string _clave = "";

    public ImagenRemotaFCO(string icono, bool llenar = true, double ancho = 0, double alto = 0, double radio = 8)
    {
        Background = Calma.Fill;
        _borde.CornerRadius = new CornerRadius(radio);
        if (ancho > 0) Width = ancho;
        if (alto > 0) Height = alto;
        _img.Stretch = llenar ? Stretch.UniformToFill : Stretch.Uniform;
        var marco = new Grid();
        marco.Children.Add(new TextBlock
        {
            Text = icono,
            FontSize = 22,
            Foreground = Calma.T3,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        marco.Children.Add(_img);
        _borde.Child = marco;
        Content = _borde;
    }

    /// <summary>Pide la imagen (si no está ya en memoria) y la enseña. <paramref name="clave"/> vacía = sin imagen.</summary>
    public async void Cargar(string clave, Func<ApiClient, Task<byte[]>> pedir)
    {
        _clave = clave;
        _img.Source = null;
        if (clave.Length == 0) return;
        try
        {
            byte[]? datos;
            lock (Cache) { Cache.TryGetValue(clave, out datos); }
            if (datos is null)
            {
                if (App.Model.Client is not { } c) return;
                datos = await pedir(c);
                if (datos.Length == 0) return;
                lock (Cache)
                {
                    if (Cache.Count > 300) Cache.Clear();
                    Cache[clave] = datos;
                }
            }
            if (_clave != clave) return;
            using var flujo = new InMemoryRandomAccessStream();
            using (var escritor = new DataWriter(flujo))
            {
                escritor.WriteBytes(datos);
                await escritor.StoreAsync();
                escritor.DetachStream();
            }
            flujo.Seek(0);
            var bmp = new BitmapImage();
            await bmp.SetSourceAsync(flujo);
            if (_clave == clave) _img.Source = bmp;
        }
        catch (Exception)
        {
            // Sin imagen: se queda el icono.
        }
    }
}
