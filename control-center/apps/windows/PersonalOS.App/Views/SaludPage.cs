using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Salud: cada medida con su evolución y el registro de una nueva (registrar pide cuenta de administrador).</summary>
public sealed class SaludPage : PaginaBase
{
    private List<SaludSerie> _series = new();
    private List<SaludRegistro> _ultimas = new();
    private string? _error;
    private bool _cargando;
    private bool _cargado;

    private readonly StackPanel _cont = new() { Spacing = 14 };

    public SaludPage() => Content = Ui.Pagina(_cont, 720);

    protected override void AlMostrar()
    {
        M.ConexionCambiada += AlConectar;
        Pintar();
        Lanzar(CargarAsync);
    }

    protected override void AlOcultar() => M.ConexionCambiada -= AlConectar;

    private void AlConectar()
    {
        if (M.Conectado) Lanzar(CargarAsync);
    }

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        Pintar();
        try
        {
            var r = await c.SaludResumenAsync();
            _series = r.ListaSeries;
            _ultimas = r.Ultimas;
            _error = null;
            _cargado = true;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargando = false;
        Pintar();
    }

    private void Pintar()
    {
        _cont.Children.Clear();
        var registrar = Ui.Principal("Registrar medida", () => Lanzar(RegistrarAsync));
        registrar.IsEnabled = M.EsAdmin;
        var detalle = _series.Count == 0 ? "Peso, medidas, sueño o lo que quieras seguir."
            : $"{_series.Count} {(_series.Count == 1 ? "medida" : "medidas")}";
        _cont.Children.Add(AreaBasica.Cabecera("Salud", detalle, Ui.Boton("Actualizar", () => Lanzar(CargarAsync)), registrar));

        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (!M.EsAdmin)
            _cont.Children.Add(AreaBasica.SoloLectura("Tu cuenta solo puede ver las medidas. Para registrarlas hace falta una cuenta de administrador."));
        if (_cargando && !_cargado) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });
        if (_series.Count == 0 && _cargado)
            _cont.Children.Add(Ui.Tarjeta(Ui.Vacio("Aún no hay medidas", "Registra tu peso, el sueño o lo que quieras seguir.")));
        foreach (var s in _series) _cont.Children.Add(TarjetaMedida(s));
        if (_ultimas.Count > 0) _cont.Children.Add(Ultimos());
    }

    // ---- Una medida ----

    private static UIElement TarjetaMedida(SaludSerie s)
    {
        var arriba = Ui.Fila(new[] { "*", "Auto" }, Ui.T(FormatoBasico.Capital(s.Metrica), 16, true),
            Ui.T(s.Ultimo is { } u ? FormatoBasico.Numero(u.Valor, 2) : "", 22, serif: true));
        var abajo = Ui.Fila(new[] { "*", "Auto" },
            Ui.T(s.Ultimo is { } u2 ? "Última: " + FormatoBasico.FechaCorta(u2.Dia) : "", 12, color: Calma.T2),
            Ui.T(s.Variacion is { } v ? $"{(v > 0 ? "+" : "")}{FormatoBasico.Numero(v, 2)} desde la anterior" : "", 12, color: Calma.T2));
        var pila = Ui.V(8, arriba, abajo);
        if (s.Puntos.Count >= 2) pila.Children.Add(Linea(s.Puntos.Select(p => p.Valor).ToList()));
        return Ui.Tarjeta(pila);
    }

    /// <summary>Línea simple de evolución (sin ejes): se redibuja al cambiar de ancho.</summary>
    private static UIElement Linea(IReadOnlyList<double> valores)
    {
        var lienzo = new Canvas { Height = 64, HorizontalAlignment = HorizontalAlignment.Stretch };
        var linea = new Polyline
        {
            Stroke = Calma.Acc,
            StrokeThickness = 2,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };
        lienzo.Children.Add(linea);
        lienzo.SizeChanged += (s, e) =>
        {
            var w = lienzo.ActualWidth;
            var h = lienzo.Height;
            if (w <= 0) return;
            var mn = valores.Min();
            var mx = valores.Max();
            var rango = mx - mn == 0 ? 1 : mx - mn;
            var n = Math.Max(valores.Count - 1, 1);
            var pts = new PointCollection();
            for (var i = 0; i < valores.Count; i++)
                pts.Add(new Windows.Foundation.Point(w * i / n, h - 4 - (h - 8) * ((valores[i] - mn) / rango)));
            linea.Points = pts;
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(lienzo, "Evolución de la medida");
        return lienzo;
    }

    // ---- Últimos registros ----

    private UIElement Ultimos()
    {
        var lista = new StackPanel { Spacing = 0 };
        for (var i = 0; i < _ultimas.Count; i++)
        {
            var r = _ultimas[i];
            var izq = Ui.V(2, Ui.T(FormatoBasico.Capital(r.Metrica), 14));
            if (!string.IsNullOrEmpty(r.Nota)) izq.Children.Add(Ui.T(r.Nota!, 12, color: Calma.T2));
            var der = Ui.V(2, Ui.T(FormatoBasico.Numero(r.Valor, 2), 14, true), Ui.T(FormatoBasico.FechaCorta(r.Dia), 12, color: Calma.T2));
            foreach (var t in der.Children.OfType<TextBlock>()) t.TextAlignment = TextAlignment.Right;
            var fila = Ui.Fila(new[] { "*", "Auto" }, izq, der);
            fila.Padding = new Thickness(0, 10, 0, 10);
            lista.Children.Add(fila);
            if (i < _ultimas.Count - 1) lista.Children.Add(Ui.Regla());
        }
        return Ui.V(8, Ui.Seccion("Últimos registros"), Ui.Tarjeta(lista));
    }

    // ---- Registrar ----

    private async Task RegistrarAsync()
    {
        var metrica = Ui.Campo("Medida (peso, sueño…)", "peso");
        var existentes = new ComboBox { Header = "Usar una medida que ya sigues", HorizontalAlignment = HorizontalAlignment.Stretch, Visibility = _series.Count == 0 ? Visibility.Collapsed : Visibility.Visible };
        foreach (var s in _series) existentes.Items.Add(s.Metrica);
        existentes.SelectionChanged += (s, e) =>
        {
            if (existentes.SelectedItem is string m) metrica.Text = m;
        };
        var valor = Ui.Campo("Valor");
        var dia = new CalendarDatePicker { Language = "es-ES", Date = DateTimeOffset.Now, MaxDate = DateTimeOffset.Now, Header = "Fecha" };
        var nota = Ui.Campo("Nota (opcional)");
        var aviso = Ui.T("El nombre de la medida solo puede llevar letras y espacios.", 12.5, color: Calma.Bad);
        aviso.Visibility = Visibility.Collapsed;

        var f = new AreaBasica.FormularioDialogo(XamlRoot, "Registrar medida", "Guardar", metrica, existentes, aviso, valor, dia, nota);
        void Validar()
        {
            var nombreOk = SaludMetricas.Normalizar(metrica.Text) is not null;
            aviso.Visibility = !nombreOk && metrica.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            f.PuedeGuardar = M.EsAdmin && nombreOk && FormatoBasico.LeerNumero(valor.Text) is not null;
        }
        metrica.TextChanged += (s, e) => Validar();
        valor.TextChanged += (s, e) => Validar();
        Validar();

        var guardado = await f.MostrarAsync(async () =>
        {
            if (M.Client is not { } c) return "No hay conexión con el servidor.";
            if (SaludMetricas.Normalizar(metrica.Text) is not { } nombre || FormatoBasico.LeerNumero(valor.Text) is not { } v)
                return "Revisa la medida y el valor.";
            try
            {
                await c.SaludRegistrarAsync(nombre, v, dia.Date is { } d ? PODate.ClaveDia(d) : null, nota.Text.Trim());
                return null;
            }
            catch (Exception ex) { return M.Mensaje(ex) ?? "No se ha podido guardar."; }
        });
        if (guardado) await CargarAsync();
    }
}
