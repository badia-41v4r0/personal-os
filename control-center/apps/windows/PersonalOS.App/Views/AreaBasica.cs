using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Piezas comunes de las pantallas de Tareas, Entrenamiento, Salud, Objetivos y Estilo de vida.</summary>
internal static class AreaBasica
{
    /// <summary>Cabecera con «← Áreas», el título (con un detalle debajo) y los botones de acción a la derecha.</summary>
    public static Grid Cabecera(string titulo, string? detalle, params UIElement[] acciones) =>
        CabeceraAtras("← Áreas", titulo, detalle, acciones);

    /// <summary>Como <see cref="Cabecera"/>, con otro texto en el botón de volver.</summary>
    public static Grid CabeceraAtras(string atras, string titulo, string? detalle, params UIElement[] acciones)
    {
        var info = Ui.V(2, Ui.T(titulo, 28, true, serif: true));
        if (!string.IsNullOrEmpty(detalle)) info.Children.Add(Ui.T(detalle!, 13, color: Calma.T2));
        var columnas = new List<string> { "Auto", "*" };
        columnas.AddRange(acciones.Select(_ => "Auto"));
        var hijos = new List<UIElement> { Ui.Boton(atras, () => App.Ventana?.Atras()), info };
        hijos.AddRange(acciones);
        foreach (var h in hijos.Skip(1)) ((FrameworkElement)h).VerticalAlignment = VerticalAlignment.Center;
        return Ui.Fila(columnas.ToArray(), hijos.ToArray());
    }

    /// <summary>Botón de enlace al panel: abre esa ruta del panel web dentro de la app.</summary>
    public static Button EnPanel(string texto, string ruta, string titulo)
    {
        var b = Ui.Boton(texto + "  ›", () => App.Ventana?.Abrir(new PanelPage(new PanelArgs(ruta, titulo))), Calma.Bg, Calma.AccInk);
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        b.HorizontalContentAlignment = HorizontalAlignment.Left;
        return b;
    }

    /// <summary>La nota de las cuentas que solo pueden ver.</summary>
    public static TextBlock SoloLectura(string texto) => Ui.T("🔒  " + texto, 12.5, color: Calma.T2);

    /// <summary>Botón pequeño con un icono de Segoe Fluent (p. ej. «» = papelera).</summary>
    public static Button BotonIcono(string glifo, string nombre, Action alPulsar, Brush? color = null)
    {
        var b = new Button
        {
            Content = new FontIcon { Glyph = glifo, FontSize = 14, Foreground = color ?? Calma.T2 },
            Background = Calma.Surface,
            BorderThickness = new Thickness(0),
            Width = 36,
            Height = 36,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(10),
            VerticalAlignment = VerticalAlignment.Center,
        };
        foreach (var k in new[] { "ButtonBackground", "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) b.Resources[k] = Calma.Surface;
        ToolTipService.SetToolTip(b, nombre);
        AutomationProperties.SetName(b, nombre);
        b.Click += (s, e) => alPulsar();
        return b;
    }

    /// <summary>Una barra de progreso de la paleta Calma.</summary>
    public static ProgressBar Barra(double valor, double total, double alto = 6) => new()
    {
        Minimum = 0,
        Maximum = Math.Max(total, 1),
        Value = Math.Min(Math.Max(valor, 0), Math.Max(total, 1)),
        Height = alto,
        Foreground = Calma.Acc,
        Background = Calma.Fill,
        CornerRadius = new CornerRadius(alto / 2),
    };

    /// <summary>Un chip seleccionable (filtros).</summary>
    public static Button Chip(string texto, bool activo, Action alPulsar) =>
        Ui.Boton(texto, alPulsar, activo ? Calma.AccSoft : Calma.Fill, activo ? Calma.AccInk : Calma.T2);

    /// <summary>Pregunta con dos botones; devuelve true si se acepta.</summary>
    public static async Task<bool> Confirmar(XamlRoot raiz, string titulo, string texto, string aceptar, string cancelar = "Cancelar")
    {
        var d = new ContentDialog
        {
            XamlRoot = raiz,
            Title = titulo,
            Content = Ui.T(texto, 14),
            PrimaryButtonText = aceptar,
            CloseButtonText = cancelar,
            DefaultButton = ContentDialogButton.Close,
        };
        return await d.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>Un selector de fecha opcional («Con fecha» + calendario).</summary>
    public sealed class FechaOpcional
    {
        public CheckBox Con { get; } = new() { Content = "Con fecha" };
        public CalendarDatePicker Fecha { get; } = new() { Language = "es-ES", IsEnabled = false, Date = DateTimeOffset.Now };

        public FechaOpcional(string? clave = null)
        {
            if (clave is not null && PODate.Dia(clave) is { } d)
            {
                Con.IsChecked = true;
                Fecha.IsEnabled = true;
                Fecha.Date = d;
            }
            Con.Click += (s, e) => Fecha.IsEnabled = Con.IsChecked == true;
        }

        public UIElement Vista => Ui.V(8, Con, Fecha);

        /// <summary>«AAAA-MM-DD» o null si no se quiere fecha.</summary>
        public string? Clave => Con.IsChecked == true && Fecha.Date is { } d ? PODate.ClaveDia(d) : null;
    }

    /// <summary>Un formulario en un diálogo: si guardar falla, se queda abierto con el mensaje de error.</summary>
    public sealed class FormularioDialogo
    {
        public ContentDialog Dialogo { get; }
        private readonly TextBlock _error = Ui.T("", 13, color: Calma.Bad);

        public FormularioDialogo(XamlRoot raiz, string titulo, string guardar, params UIElement[] campos)
        {
            _error.Visibility = Visibility.Collapsed;
            var pila = Ui.V(10, campos);
            pila.Children.Add(_error);
            Dialogo = new ContentDialog
            {
                XamlRoot = raiz,
                Title = titulo,
                Content = pila,
                PrimaryButtonText = guardar,
                CloseButtonText = "Cancelar",
                DefaultButton = ContentDialogButton.Primary,
            };
        }

        /// <summary>Activa o desactiva el botón de guardar.</summary>
        public bool PuedeGuardar { set => Dialogo.IsPrimaryButtonEnabled = value; }

        /// <summary>Enseña el diálogo. <paramref name="alGuardar"/> devuelve null si fue bien o el mensaje de error.
        /// Devuelve true si se guardó.</summary>
        public async Task<bool> MostrarAsync(Func<Task<string?>> alGuardar)
        {
            var guardado = false;
            Dialogo.PrimaryButtonClick += async (s, e) =>
            {
                var aplazo = e.GetDeferral();
                try
                {
                    _error.Visibility = Visibility.Collapsed;
                    string? fallo;
                    try { fallo = await alGuardar(); }
                    catch (Exception ex) { fallo = ex.Message; }
                    if (fallo is null) guardado = true;
                    else
                    {
                        e.Cancel = true;
                        _error.Text = fallo;
                        _error.Visibility = Visibility.Visible;
                    }
                }
                finally { aplazo.Complete(); }
            };
            await Dialogo.ShowAsync();
            return guardado;
        }
    }
}
