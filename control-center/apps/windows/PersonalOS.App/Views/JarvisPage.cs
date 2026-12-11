using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using PersonalOS.Core;
using Windows.System;
using Windows.UI.Core;

namespace PersonalOS.App.Views;

/// <summary>El chat único con Jarvis: él orquesta y encarga trabajo a los asistentes de cada apartado.
/// La respuesta aparece en directo (deltas del WebSocket) y el sondeo cada 4 s cubre eventos perdidos.</summary>
public sealed class JarvisPage : PaginaBase
{
    // Estado de la conversación
    private string? _conversacionId;
    private List<ChatItem> _items = new();
    private List<Encargo> _encargos = new();
    private List<Conversacion> _historial = new();
    private List<Subagente> _subagentes = new();
    private bool _ocupada;
    private bool _cargando;
    private string _textoEnVivo = "";
    private readonly List<string> _herramientasEnVivo = new();
    private string? _error;

    // Interfaz
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly StackPanel _transcripcion = new() { Spacing = 14 };
    private readonly StackPanel _enVivo = new() { Spacing = 8 };
    private readonly StackPanel _sugerencias = new() { Orientation = Orientation.Horizontal, Spacing = 8, Visibility = Visibility.Collapsed };
    private readonly StackPanel _errorBox = new();
    private readonly TextBox _caja = new()
    {
        AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap,
        MaxHeight = 140,
        MinHeight = 44,
        Background = Calma.Surface,
        BorderBrush = Calma.Line2,
        CornerRadius = new CornerRadius(14),
    };
    private readonly Grid _acciones = new();
    private readonly TextBlock _titulo = Ui.T("Jarvis", 20, true, serif: true);
    private readonly DispatcherTimer _sondeo = new() { Interval = TimeSpan.FromSeconds(4) };

    public JarvisPage()
    {
        _sondeo.Tick += async (_, _) => await SondearAsync();
        _caja.TextChanged += (_, _) => PintarSugerencias();
        _caja.PreviewKeyDown += AlTeclear;

        var cabecera = Ui.Fila(new[] { "*", "Auto", "Auto" },
            _titulo,
            Ui.Boton("Conversaciones", () => Lanzar(AbrirHistorialAsync)),
            Ui.Boton("Nueva", Nueva));
        cabecera.Margin = new Thickness(20, 14, 20, 10);

        var cuerpo = Ui.V(14, _transcripcion, _enVivo);
        var centro = new Grid { Padding = new Thickness(20, 6, 20, 14) };
        cuerpo.MaxWidth = 860;
        cuerpo.HorizontalAlignment = HorizontalAlignment.Stretch;
        centro.Children.Add(cuerpo);
        _scroll.Content = centro;

        var compositor = Ui.V(8, _errorBox, _sugerencias, Ui.Fila(new[] { "Auto", "*", "Auto" }, BotonMas(), _caja, _acciones));
        compositor.Padding = new Thickness(20, 10, 20, 16);
        compositor.MaxWidth = 900;

        var raiz = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition(), new RowDefinition { Height = GridLength.Auto } } };
        Grid.SetRow(_scroll, 1);
        Grid.SetRow(compositor, 2);
        compositor.HorizontalAlignment = HorizontalAlignment.Stretch;
        raiz.Children.Add(cabecera);
        raiz.Children.Add(_scroll);
        raiz.Children.Add(compositor);
        Content = raiz;
    }

    protected override void AlMostrar()
    {
        _titulo.Text = M.NombreAsistente;
        _caja.PlaceholderText = $"Escribe a {M.NombreAsistente}…  (Intro envía, Mayús+Intro salto de línea)";
        M.EventoEnVivo += AlEvento;
        M.ConexionCambiada += AlConectar;
        PintarAcciones();
        Pintar();
        Lanzar(IniciarAsync);
    }

    protected override void AlOcultar()
    {
        M.EventoEnVivo -= AlEvento;
        M.ConexionCambiada -= AlConectar;
        _sondeo.Stop();
    }

    // ---- Carga ----

    private async Task IniciarAsync()
    {
        if (M.Client is not { } c) return;
        if (_subagentes.Count == 0)
        {
            try { _subagentes = (await c.SubagentesAsync()).Subagentes; } catch { }
        }
        await CargarHistorialAsync();
        if (M.ConversacionPendiente is { } pendiente)
        {
            M.ConversacionPendiente = null;
            await AbrirAsync(pendiente);
        }
        else if (_conversacionId is null && _historial.FirstOrDefault() is { } ultima)
        {
            await AbrirAsync(ultima.Id);
        }
    }

    private async Task CargarHistorialAsync()
    {
        if (M.Client is not { } c) return;
        try { _historial = await c.ConversacionesAsync("jarvis"); }
        catch (Exception e) { if (M.Mensaje(e) is { } m) _error = m; }
        Pintar();
    }

    private async Task AbrirAsync(string id)
    {
        _conversacionId = id;
        _items = new();
        _encargos = new();
        _textoEnVivo = "";
        _herramientasEnVivo.Clear();
        _ocupada = false;
        _cargando = true;
        Pintar();
        await RecargarAsync();
        _cargando = false;
        Pintar();
    }

    private void Nueva()
    {
        _conversacionId = null;
        _items = new();
        _encargos = new();
        _textoEnVivo = "";
        _herramientasEnVivo.Clear();
        _ocupada = false;
        _error = null;
        _sondeo.Stop();
        Pintar();
    }

    /// <summary>Vuelve a pedir la conversación (mensajes, pasos y estado del turno) y sus encargos.</summary>
    private async Task RecargarAsync()
    {
        if (M.Client is not { } c || _conversacionId is not { } id) return;
        try
        {
            var d = await c.ConversacionAsync(id);
            if (_conversacionId != id) return;
            _items = ChatLogic.Construir(d.Mensajes);
            _ocupada = d.Ocupada;
            if (!d.Ocupada)
            {
                _textoEnVivo = "";
                _herramientasEnVivo.Clear();
            }
            _error = null;
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) _error = m;
            Pintar();
            return;
        }
        try
        {
            var e2 = await c.EncargosAsync(id);
            if (_conversacionId == id) _encargos = e2;
        }
        catch { }
        GestionarSondeo();
        Pintar();
    }

    private void AlConectar()
    {
        if (M.Conectado && _conversacionId is not null) Lanzar(RecargarAsync);
    }

    // ---- Enviar ----

    private async Task EnviarAsync()
    {
        var t = _caja.Text.Trim();
        if (M.Client is not { } c || t.Length == 0 || _ocupada) return;
        _caja.Text = "";
        _error = null;
        try
        {
            string id;
            if (_conversacionId is { } actual) id = actual;
            else
            {
                var nueva = await c.CrearConversacionAsync("jarvis", t);
                id = nueva.Id;
                _conversacionId = id;
            }
            _items.Add(new ChatItem($"tmp-{Guid.NewGuid()}", ChatItemTipo.Usuario, t));
            _ocupada = true;
            _textoEnVivo = "";
            _herramientasEnVivo.Clear();
            Pintar();
            await c.EnviarAsync(id, t);
            GestionarSondeo();
            _ = CargarHistorialAsync();
        }
        catch (Exception e)
        {
            _ocupada = false;
            if (M.Mensaje(e) is { } m) _error = m;
            Pintar();
        }
    }

    private async Task InterrumpirAsync()
    {
        if (M.Client is not { } c || _conversacionId is not { } id) return;
        try
        {
            await c.InterrumpirAsync(id);
            await RecargarAsync();
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) _error = m;
            Pintar();
        }
    }

    private void AlTeclear(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        var mayus = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);
        if (mayus) return;   // salto de línea
        e.Handled = true;
        Lanzar(EnviarAsync);
    }

    // ---- Eventos en directo ----

    private void AlEvento(LiveEvent e)
    {
        switch (e)
        {
            case LiveEvent.Texto t when t.SessionId == _conversacionId:
                _ocupada = true;
                _textoEnVivo += t.Contenido;
                PintarEnVivo();
                PintarAcciones();
                AlFinal();
                break;
            case LiveEvent.Herramienta h when h.SessionId == _conversacionId:
                _ocupada = true;
                _herramientasEnVivo.Add(h.Entrada.Length == 0 ? h.Nombre : $"{h.Nombre} {h.Entrada}");
                PintarEnVivo();
                PintarAcciones();
                AlFinal();
                break;
            case LiveEvent.Turno t when t.SessionId == _conversacionId:
                if (t.Estado is EstadoTurno.EnCola or EstadoTurno.Empezado)
                {
                    _ocupada = true;
                    GestionarSondeo();
                    PintarEnVivo();
                    PintarAcciones();
                }
                else Lanzar(RecargarAsync);
                break;
            case LiveEvent.Encargo en when en.SessionId == _conversacionId:
                Lanzar(RecargarEncargosAsync);
                break;
        }
    }

    private async Task RecargarEncargosAsync()
    {
        if (M.Client is not { } c || _conversacionId is not { } id) return;
        try
        {
            var lista = await c.EncargosAsync(id);
            if (_conversacionId == id) _encargos = lista;
        }
        catch { }
        GestionarSondeo();
        Pintar();
    }

    /// <summary>Mientras haya un turno o un encargo en marcha se vuelve a mirar cada pocos segundos.</summary>
    private void GestionarSondeo()
    {
        var activo = _ocupada || _encargos.Any(x => x.EnCurso);
        if (activo && !_sondeo.IsEnabled) _sondeo.Start();
        else if (!activo && _sondeo.IsEnabled) _sondeo.Stop();
    }

    private async Task SondearAsync()
    {
        if (!_ocupada && !_encargos.Any(x => x.EnCurso)) { _sondeo.Stop(); return; }
        await RecargarAsync();
    }

    // ---- Pintado ----

    private void Pintar()
    {
        _transcripcion.Children.Clear();
        if (_items.Count == 0 && !_ocupada && !_cargando)
        {
            _transcripcion.Children.Add(Ui.Vacio("¿En qué te ayudo?",
                "Pídeme algo o menciona a un asistente con @ para que se encargue de su apartado."));
        }
        foreach (var item in _items) _transcripcion.Children.Add(Burbuja(item));
        if (_encargos.Count > 0) _transcripcion.Children.Add(BloqueEncargos());
        if (_cargando) _transcripcion.Children.Add(new ProgressRing { IsActive = true, Width = 24, Height = 24 });

        _errorBox.Children.Clear();
        if (_error is { } e) _errorBox.Children.Add(Ui.Aviso(e));

        PintarEnVivo();
        PintarAcciones();
        PintarSugerencias();
        AlFinal();
    }

    private void PintarEnVivo()
    {
        _enVivo.Children.Clear();
        if (!_ocupada) return;
        foreach (var h in _herramientasEnVivo.TakeLast(3))
            _enVivo.Children.Add(Ui.T("⚙  " + h, 12, color: Calma.T2, maxLineas: 1));
        if (_textoEnVivo.Length == 0)
        {
            _enVivo.Children.Add(Ui.H(8, new ProgressRing { IsActive = true, Width = 16, Height = 16 }, Ui.T("Pensando…", 13, color: Calma.T2)));
        }
        else _enVivo.Children.Add(Ui.Rico(_textoEnVivo, 14));
    }

    private void PintarAcciones()
    {
        _acciones.Children.Clear();
        _acciones.Margin = new Thickness(8, 0, 0, 0);
        if (_ocupada)
            _acciones.Children.Add(Ui.Boton("Parar", () => Lanzar(InterrumpirAsync), Calma.Bad, Calma.Blanco));
        else
            _acciones.Children.Add(Ui.Principal("Enviar", () => Lanzar(EnviarAsync)));
    }

    private void PintarSugerencias()
    {
        _sugerencias.Children.Clear();
        var sugs = ChatLogic.Sugerencias(_subagentes, _caja.Text);
        _sugerencias.Visibility = sugs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var s in sugs)
        {
            var clave = s.Clave;
            _sugerencias.Children.Add(Ui.Boton("@" + clave, () =>
            {
                _caja.Text = ChatLogic.InsertarMencion(clave, _caja.Text);
                _caja.SelectionStart = _caja.Text.Length;
                _caja.Focus(FocusState.Programmatic);
            }, Calma.AccSoft, Calma.AccInk));
        }
    }

    private void AlFinal()
    {
        _scroll.UpdateLayout();
        _scroll.ChangeView(null, _scroll.ScrollableHeight, null, true);
    }

    private Button BotonMas()
    {
        var menu = new MenuFlyout();
        var arroba = new MenuFlyoutItem { Text = "Mencionar a un asistente (@)" };
        arroba.Click += (_, _) =>
        {
            var t = _caja.Text;
            _caja.Text = t + (t.Length == 0 || t.EndsWith(' ') || t.EndsWith('\n') ? "" : " ") + "@";
            _caja.SelectionStart = _caja.Text.Length;
            _caja.Focus(FocusState.Programmatic);
        };
        menu.Items.Add(arroba);
        menu.Opening += (_, _) =>
        {
            // Los asistentes se conocen tras cargar la página: se rellena al abrir el menú.
            while (menu.Items.Count > 1) menu.Items.RemoveAt(1);
            if (_subagentes.Count > 0) menu.Items.Add(new MenuFlyoutSeparator());
            foreach (var s in _subagentes)
            {
                var clave = s.Clave;
                var it = new MenuFlyoutItem { Text = "Encargar a " + s.Nombre };
                it.Click += (_, _) =>
                {
                    _caja.Text = ChatLogic.InsertarMencion(clave, _caja.Text);
                    _caja.SelectionStart = _caja.Text.Length;
                    _caja.Focus(FocusState.Programmatic);
                };
                menu.Items.Add(it);
            }
        };
        var b = new Button { Content = "+", Flyout = menu, Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = Calma.Fill, Foreground = Calma.Ink };
        return b;
    }

    private UIElement Burbuja(ChatItem item)
    {
        switch (item.Tipo)
        {
            case ChatItemTipo.Usuario:
                var u = new Border
                {
                    Background = Calma.AccSoft, CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 10, 14, 10),
                    HorizontalAlignment = HorizontalAlignment.Right, MaxWidth = 620,
                    Child = Ui.T(item.Texto, 14, seleccionable: true),
                };
                return u;
            case ChatItemTipo.Herramientas:
                var pasos = item.Pasos ?? new List<string>();
                var lista = Ui.V(4);
                foreach (var p in pasos)
                {
                    var t = Ui.T(p, 12, color: Calma.T2, maxLineas: 2);
                    t.FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas");
                    lista.Children.Add(t);
                }
                return new Expander
                {
                    Header = pasos.Count == 1 ? "Ha mirado 1 cosa" : $"Ha mirado {pasos.Count} cosas",
                    Content = lista,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Background = Calma.Bg,
                };
            case ChatItemTipo.ResultadosEncargo:
                return new Expander
                {
                    Header = "Resultados de los encargos",
                    Content = Ui.Rico(item.Texto, 13, Calma.T2),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Background = Calma.PlumSoft,
                };
            default:
                return Ui.Rico(item.Texto, 14);
        }
    }

    private UIElement BloqueEncargos()
    {
        var s = Ui.V(10, Ui.T("ENCARGOS", 11, true, Calma.T2));
        foreach (var e in _encargos)
        {
            var encargo = e;
            var (texto, tono) = e.Estado switch
            {
                "en_cola" => ("En cola", Tono.Warn),
                "trabajando" => ("Trabajando", Tono.Warn),
                "hecha" => ("Hecho", Tono.Acc),
                "fallida" => ("Fallido", Tono.Bad),
                "interrumpida" => ("Interrumpido", Tono.Neutro),
                _ => (e.Estado, Tono.Neutro),
            };
            var info = Ui.V(2, Ui.T(CultureInfoTitulo(e.Asistente), 14, true), Ui.T(e.Tarea ?? "", 12, color: Calma.T2, maxLineas: 2));
            var derecha = Ui.H(8);
            if (e.EnCurso) derecha.Children.Add(new ProgressRing { IsActive = true, Width = 16, Height = 16 });
            derecha.Children.Add(Ui.Pastilla(texto, tono));
            var fila = new Button
            {
                Content = Ui.Fila(new[] { "*", "Auto" }, info, derecha),
                Background = Calma.Surface, BorderThickness = new Thickness(0), Padding = new Thickness(0, 4, 0, 4),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            fila.Click += (_, _) => Lanzar(() => AbrirEncargoAsync(encargo));
            s.Children.Add(fila);
        }
        return Ui.Tarjeta(s);
    }

    private static string CultureInfoTitulo(string s) =>
        s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    // ---- Diálogos ----

    private async Task AbrirEncargoAsync(Encargo encargo)
    {
        EncargoDetalle? detalle = null;
        string? error = null;
        if (M.Client is { } c && _conversacionId is { } cid)
        {
            try { detalle = await c.EncargoAsync(cid, encargo.Id); }
            catch (Exception e) { error = M.Mensaje(e); }
        }
        var cuerpo = Ui.V(10);
        var e0 = detalle?.Encargo ?? encargo;
        if (e0.Tarea is { } tarea)
        {
            cuerpo.Children.Add(Ui.Seccion("Tarea"));
            cuerpo.Children.Add(Ui.T(tarea, 14, seleccionable: true));
        }
        if (e0.Resultado is { Length: > 0 } r)
        {
            cuerpo.Children.Add(Ui.Seccion("Resultado"));
            cuerpo.Children.Add(Ui.Rico(r, 14));
        }
        if (detalle?.Mensajes is { Count: > 0 } msgs)
        {
            cuerpo.Children.Add(Ui.Seccion("Lo que hizo"));
            foreach (var m in msgs) cuerpo.Children.Add(Ui.Rico(m.Texto, 13, Calma.T2));
        }
        if (error is not null) cuerpo.Children.Add(Ui.Aviso(error));
        var scroll = new ScrollViewer { Content = cuerpo, MaxHeight = 460, MinWidth = 420 };
        await Ui.Dialogo(XamlRoot, CultureInfoTitulo(encargo.Asistente), scroll);
    }

    private async Task AbrirHistorialAsync()
    {
        await CargarHistorialAsync();
        var lista = Ui.V(2);
        ContentDialog? dialogo = null;
        if (_historial.Count == 0) lista.Children.Add(Ui.T("Todavía no hay conversaciones.", 13, color: Calma.T2));
        foreach (var c in _historial)
        {
            var id = c.Id;
            var sub = PODate.Parse(c.Actividad) is { } d ? PODate.Hace(d) : "";
            var fila = new Button
            {
                Content = Ui.V(2, Ui.T(c.Titulo ?? "Conversación", 14, maxLineas: 2), Ui.T(sub, 11, color: Calma.T2)),
                Background = Calma.Bg, BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            };
            fila.Click += (_, _) =>
            {
                dialogo?.Hide();
                Lanzar(() => AbrirAsync(id));
            };
            lista.Children.Add(fila);
        }
        dialogo = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Conversaciones",
            Content = new ScrollViewer { Content = lista, MaxHeight = 460, MinWidth = 420 },
            CloseButtonText = "Cerrar",
        };
        await dialogo.ShowAsync();
    }
}
