using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>El entreno que estás haciendo: series con peso y repeticiones, descanso y, al terminar, el registro en el servidor.</summary>
public sealed class EntrenoEnCursoPage : PaginaBase
{
    private readonly StackPanel _cont = new() { Spacing = 14 };
    private readonly Border _barra = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(32, 0, 32, 16), MaxWidth = 720 };
    private readonly DispatcherTimer _reloj = new() { Interval = TimeSpan.FromMilliseconds(500) };

    private TextBlock? _txtEstado;
    private TextBlock? _txtReloj;
    private ProgressBar? _progreso;
    private Button? _menos;
    private Button? _cerrar;
    private string? _aviso;
    private bool _guardando;

    public EntrenoEnCursoPage()
    {
        var raiz = new Grid { RowDefinitions = { new RowDefinition(), new RowDefinition { Height = GridLength.Auto } } };
        Grid.SetRow(_barra, 1);
        raiz.Children.Add(Ui.Pagina(_cont, 720));
        raiz.Children.Add(_barra);
        Content = raiz;
        _reloj.Tick += (s, e) => Tick();
    }

    protected override void AlMostrar()
    {
        Pintar();
        _reloj.Start();
    }

    protected override void AlOcultar() => _reloj.Stop();

    // ---- Pantalla ----

    private void Pintar()
    {
        _cont.Children.Clear();
        var entreno = EntrenamientoBorrador.Actual;
        if (entreno is null)
        {
            _cont.Children.Add(AreaBasica.CabeceraAtras("← Entrenamiento", "Entreno", null));
            _cont.Children.Add(Ui.Vacio("No hay un entreno en curso", "Empieza uno desde Entrenamiento."));
            PintarDescanso();
            return;
        }

        var auto = new CheckBox { Content = "Descanso automático", IsChecked = EntrenamientoBorrador.DescansoAuto, MinWidth = 0 };
        auto.Click += (s, e) => EntrenamientoBorrador.DescansoAuto = auto.IsChecked == true;
        var descartar = Ui.Boton("Descartar", () => Lanzar(DescartarAsync));
        var terminar = Ui.Principal("Terminar", () => Lanzar(TerminarAsync));
        _cont.Children.Add(AreaBasica.CabeceraAtras("← Entrenamiento", entreno.Sesion ?? "Entreno libre",
            $"{FormatoBasico.DiaRelativo(entreno.Fecha)} · {entreno.SeriesHechas}/{entreno.SeriesTotales} series", auto, descartar, terminar));

        if (_aviso is { } aviso) _cont.Children.Add(Ui.T("⚠  " + aviso, 13, color: Calma.Warn));
        foreach (var ej in entreno.Ejercicios) _cont.Children.Add(TarjetaEjercicio(entreno, ej));

        var anadir = Ui.Boton("+  Añadir ejercicio", () => Lanzar(AnadirEjercicioAsync), ancho: true);
        _cont.Children.Add(anadir);
        PintarDescanso();
    }

    private UIElement TarjetaEjercicio(EntrenoEnCurso entreno, EjercicioEnCurso ej)
    {
        var titulo = Ui.V(2, Ui.T(ej.Nombre, 14.5, true));
        if (!string.IsNullOrEmpty(ej.Resumen)) titulo.Children.Add(Ui.T(ej.Resumen!, 12, color: Calma.T2));

        var menu = new MenuFlyout();
        var masSerie = new MenuFlyoutItem { Text = "Añadir serie" };
        masSerie.Click += (s, e) => { GymEntrenoLogica.AnadirSerie(ej); EntrenamientoBorrador.Guardar(); Pintar(); };
        var quitar = new MenuFlyoutItem { Text = "Quitar el ejercicio" };
        quitar.Click += (s, e) => { entreno.Ejercicios.Remove(ej); EntrenamientoBorrador.Guardar(); Pintar(); };
        menu.Items.Add(masSerie);
        menu.Items.Add(quitar);
        var opciones = new Button
        {
            Content = new FontIcon { Glyph = "", FontSize = 14, Foreground = Calma.T2 },
            Flyout = menu,
            Background = Calma.Surface,
            BorderThickness = new Thickness(0),
            Width = 36,
            Height = 36,
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTipService.SetToolTip(opciones, "Opciones de " + ej.Nombre);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(opciones, "Opciones de " + ej.Nombre);

        var derecha = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        if (ej.Opcional) derecha.Children.Add(Ui.Pastilla("Opcional"));
        derecha.Children.Add(opciones);

        var pila = Ui.V(6, Ui.Fila(new[] { "*", "Auto" }, titulo, derecha));
        for (var i = 0; i < ej.Series.Count; i++) pila.Children.Add(FilaSerie(ej, ej.Series[i], i + 1));
        var mas = Ui.Boton("+  Serie", () => { GymEntrenoLogica.AnadirSerie(ej); EntrenamientoBorrador.Guardar(); Pintar(); }, Calma.Surface, Calma.AccInk);
        mas.HorizontalAlignment = HorizontalAlignment.Left;
        pila.Children.Add(mas);
        return Ui.Tarjeta(pila);
    }

    private UIElement FilaSerie(EjercicioEnCurso ej, SerieEnCurso serie, int numero)
    {
        TextBox Campo(string pista, string texto, string nombre)
        {
            var t = new TextBox
            {
                Text = texto,
                PlaceholderText = pista,
                Width = 84,
                MinHeight = 40,
                TextAlignment = TextAlignment.Center,
                Background = Calma.Fill,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(10),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(t, nombre);
            return t;
        }

        var kg = Campo("kg", serie.Peso, $"Peso en kilos de la serie {numero}");
        kg.TextChanged += (s, e) => { serie.Peso = kg.Text; EntrenamientoBorrador.Guardar(); };
        var reps = Campo("reps", serie.Reps, $"Repeticiones de la serie {numero}");
        reps.TextChanged += (s, e) => { serie.Reps = reps.Text; EntrenamientoBorrador.Guardar(); };

        var num = Ui.T(numero.ToString(), 13, color: Calma.T2);
        num.VerticalAlignment = VerticalAlignment.Center;
        var por = Ui.T("×", 14, color: Calma.T2);
        por.VerticalAlignment = VerticalAlignment.Center;

        var hecha = new CheckBox { IsChecked = serie.Hecha, MinWidth = 0, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(hecha,
            serie.Hecha ? $"Serie {numero} hecha, pulsa para deshacer" : $"Marcar la serie {numero} como hecha");
        hecha.Click += (s, e) => AlternarSerie(ej, serie);

        var quitar = AreaBasica.BotonIcono("", $"Quitar la serie {numero}", () =>
        {
            ej.Series.Remove(serie);
            EntrenamientoBorrador.Guardar();
            Pintar();
        }, Calma.T3);
        quitar.Background = Calma.Surface;

        var fila = Ui.Fila(new[] { "24", "Auto", "Auto", "Auto", "*", "32", "Auto" }, num, kg, por, reps, new Grid(), hecha, quitar);
        var pila = Ui.V(2, fila);
        if (serie.Objetivo is { Length: > 0 } o && !serie.Hecha)
        {
            var obj = Ui.T("Objetivo " + o, 11.5, color: Calma.T3);
            obj.Margin = new Thickness(36, 0, 0, 0);
            pila.Children.Add(obj);
        }
        return pila;
    }

    /// <summary>Marca la serie como hecha (y arranca el descanso) o la deja otra vez pendiente.</summary>
    private void AlternarSerie(EjercicioEnCurso ej, SerieEnCurso serie)
    {
        if (serie.Hecha)
        {
            serie.Hecha = false;
        }
        else if (GymEntrenoLogica.ProblemaAlMarcar(serie) is { } problema)
        {
            _aviso = problema;
            Pintar();
            return;
        }
        else
        {
            _aviso = null;
            serie.Hecha = true;
            if (EntrenamientoBorrador.DescansoAuto) EntrenamientoBorrador.IniciarDescanso(ej.DescansoS);
        }
        EntrenamientoBorrador.Guardar();
        Pintar();
    }

    // ---- Añadir, descartar, terminar ----

    private async Task AnadirEjercicioAsync()
    {
        if (EntrenamientoBorrador.Actual is not { } entreno) return;
        var nombre = Ui.Campo("Nombre del ejercicio");
        var f = new AreaBasica.FormularioDialogo(XamlRoot, "Añadir ejercicio", "Añadir", nombre);
        f.PuedeGuardar = false;
        nombre.TextChanged += (s, e) => f.PuedeGuardar = nombre.Text.Trim().Length > 0;
        var anadido = await f.MostrarAsync(() =>
        {
            GymEntrenoLogica.AnadirEjercicio(entreno, nombre.Text);
            EntrenamientoBorrador.Guardar();
            return Task.FromResult<string?>(null);
        });
        if (anadido) Pintar();
    }

    private async Task DescartarAsync()
    {
        if (!await AreaBasica.Confirmar(XamlRoot, "¿Descartar el entreno?",
                "Se pierden las series que has apuntado y no se guarda nada.", "Descartar", "Seguir entrenando")) return;
        EntrenamientoBorrador.Descartar();
        Pintar();
        App.Ventana?.Atras();
    }

    private async Task TerminarAsync()
    {
        if (EntrenamientoBorrador.Actual is not { } entreno) return;
        var contenido = new StackPanel { Spacing = 10, MinWidth = 380 };
        contenido.Children.Add(Ui.T($"{entreno.Sesion ?? "Entreno libre"} · {FormatoBasico.DiaRelativo(entreno.Fecha).ToLowerInvariant()}", 15, true));
        var hechos = entreno.Ejercicios.Where(x => x.Series.Any(s => s.Hecha)).ToList();
        if (hechos.Count == 0)
            contenido.Children.Add(Ui.T("Todavía no has marcado ninguna serie como hecha.", 13.5, color: Calma.T2));
        foreach (var ej in hechos)
        {
            var series = ej.Series.Where(s => s.Hecha)
                .Select(s => FormatoBasico.Serie(FormatoBasico.LeerNumero(s.Peso), GymEntrenoLogica.RepsDe(s)));
            contenido.Children.Add(Ui.V(2, Ui.T(ej.Nombre, 14, true), Ui.T(string.Join(" · ", series), 13, color: Calma.T2)));
        }
        var pendientes = entreno.SeriesTotales - entreno.SeriesHechas;
        if (pendientes > 0 && hechos.Count > 0)
            contenido.Children.Add(Ui.T($"Las {pendientes} series sin marcar no se guardan.", 12.5, color: Calma.T2));
        if (!M.EsAdmin)
            contenido.Children.Add(Ui.T("Hace falta una cuenta de administrador para guardar el entreno en el registro.", 12.5, color: Calma.Warn));

        var f = new AreaBasica.FormularioDialogo(XamlRoot, "Terminar entreno", "Guardar en el registro", contenido);
        f.Dialogo.CloseButtonText = "Seguir entrenando";
        f.PuedeGuardar = M.EsAdmin && entreno.SeriesHechas > 0;
        if (await f.MostrarAsync(GuardarAsync))
        {
            Pintar();
            App.Ventana?.Atras();
        }
    }

    /// <summary>Apunta el entreno en el registro del servidor. Devuelve null si fue bien o el mensaje de error.</summary>
    private async Task<string?> GuardarAsync()
    {
        if (_guardando) return "Ya se está guardando…";
        if (EntrenamientoBorrador.Actual is not { } entreno) return "No hay un entreno en curso.";
        var texto = GymEntrenoLogica.TextoRegistro(entreno);
        if (texto.Length == 0) return "Marca al menos una serie como hecha.";
        if (M.Client is not { } c) return "No hay conexión con el servidor.";
        _guardando = true;
        try
        {
            await c.GymRegistrarAsync(texto, entreno.Fecha, entreno.Sesion);
            EntrenamientoBorrador.Descartar();
            return null;
        }
        catch (Exception e) { return M.Mensaje(e) ?? "No se ha podido guardar."; }
        finally { _guardando = false; }
    }

    // ---- Descanso ----

    /// <summary>Crea o quita la barra de descanso según haya uno en marcha.</summary>
    private void PintarDescanso()
    {
        if (EntrenamientoBorrador.Actual is null || EntrenamientoBorrador.DescansoFin is null)
        {
            _barra.Visibility = Visibility.Collapsed;
            _barra.Child = null;
            _txtEstado = null;
            _txtReloj = null;
            _progreso = null;
            _menos = null;
            _cerrar = null;
            return;
        }

        _txtEstado = Ui.T("Descanso", 12, true, Calma.T2);
        _txtReloj = Ui.T("0:00", 26, serif: true);
        _menos = Ui.Boton("−15 s", () => { EntrenamientoBorrador.AjustarDescanso(-15); Tick(); });
        var mas = Ui.Boton("+15 s", () => { EntrenamientoBorrador.AjustarDescanso(15); Tick(); });
        _cerrar = Ui.Suave("Saltar", Tono.Acc, () =>
        {
            EntrenamientoBorrador.PararDescanso();
            PintarDescanso();
        });
        _progreso = AreaBasica.Barra(0, 1, 6);
        var cabecera = Ui.Fila(new[] { "*", "Auto", "Auto", "Auto" }, Ui.V(0, _txtEstado, _txtReloj), _menos, mas, _cerrar);
        foreach (var h in cabecera.Children.Skip(1)) ((FrameworkElement)h).VerticalAlignment = VerticalAlignment.Center;
        _barra.Child = Ui.Tarjeta(Ui.V(8, cabecera, _progreso), relleno: 12);
        _barra.Visibility = Visibility.Visible;
        Tick();
    }

    /// <summary>Actualiza el reloj del descanso sin repintar la pantalla (para no perder el cursor de los campos).</summary>
    private void Tick()
    {
        if (_txtReloj is null || _txtEstado is null || _progreso is null || _menos is null || _cerrar is null) return;
        if (EntrenamientoBorrador.DescansoFin is not { } fin) return;
        var restante = Math.Max(0, (int)Math.Ceiling((fin - DateTimeOffset.Now).TotalSeconds));
        var terminado = restante == 0;
        var total = Math.Max(EntrenamientoBorrador.DescansoTotal, 1);
        _txtEstado.Text = terminado ? "Descanso terminado" : "Descanso";
        _txtReloj.Text = FormatoBasico.Reloj(restante);
        _txtReloj.Foreground = terminado ? Calma.Acc : Calma.Ink;
        _progreso.Maximum = total;
        _progreso.Value = Math.Min(restante, total);
        _menos.IsEnabled = !terminado;
        _cerrar.Content = terminado ? "Cerrar" : "Saltar";
    }
}
