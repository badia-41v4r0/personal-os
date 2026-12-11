using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Tareas: atrasadas, hoy, próximas y sin fecha, con filtro por área (crear, editar, marcar y borrar).</summary>
public sealed class TareasPage : PaginaBase
{
    private List<TareaConId> _pendientes = new();
    private List<TareaConId> _hechas = new();
    private Dictionary<string, string> _areas = new();
    private string? _error;
    private bool _cargando;
    private bool _cargado;
    private string? _filtroArea;   // null = todas

    private readonly StackPanel _cont = new() { Spacing = 10 };

    private static string Hoy => PODate.ClaveDia(DateTimeOffset.Now);

    public TareasPage() => Content = Ui.Pagina(_cont, 820);

    protected override void AlMostrar()
    {
        M.EventoEnVivo += AlEvento;
        M.ConexionCambiada += AlConectar;
        Pintar();
        Lanzar(CargarAsync);
    }

    protected override void AlOcultar()
    {
        M.EventoEnVivo -= AlEvento;
        M.ConexionCambiada -= AlConectar;
    }

    private void AlConectar()
    {
        if (M.Conectado) Lanzar(CargarAsync);
    }

    private void AlEvento(LiveEvent e)
    {
        if (e is LiveEvent.Otro o && o.Tipo.StartsWith("tasks.")) Lanzar(CargarAsync);
    }

    // ---- Datos ----

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        Pintar();
        try
        {
            var t = await c.TareasConIdAsync();
            _pendientes = t.Pendientes;
            _hechas = t.Hechas ?? new();
            _areas = t.Areas ?? new();
            if (_filtroArea is { } f && !_areas.ContainsKey(f) && !_pendientes.Any(x => x.Area == f)) _filtroArea = null;
            _error = null;
            _cargado = true;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargando = false;
        Pintar();
    }

    /// <summary>Las claves de área en orden estable: «personal» primero y el resto por nombre.</summary>
    private List<string> ClavesDeArea()
    {
        var claves = new HashSet<string>(_areas.Keys);
        foreach (var t in _pendientes) if (!string.IsNullOrEmpty(t.Area)) claves.Add(t.Area!);
        return claves.OrderBy(a => a == "personal" ? 0 : 1)
            .ThenBy(a => NombreArea(a), StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private string NombreArea(string? clave) =>
        string.IsNullOrEmpty(clave) ? "" : _areas.TryGetValue(clave, out var n) ? n : clave;

    /// <summary>Ejecuta un cambio en el servidor y recarga; devuelve si ha ido bien.</summary>
    private async Task<bool> CambiarAsync(Func<ApiClient, Task> accion)
    {
        if (M.Client is not { } c) return false;
        try
        {
            await accion(c);
            _error = null;
            await CargarAsync();
            return true;
        }
        catch (Exception e)
        {
            _error = M.Mensaje(e) ?? _error;
            Pintar();
            return false;
        }
    }

    // ---- Pantalla ----

    private void Pintar()
    {
        _cont.Children.Clear();
        var nueva = Ui.Principal("Nueva tarea", () => Lanzar(() => FormularioAsync(null)));
        nueva.IsEnabled = M.EsAdmin;
        _cont.Children.Add(AreaBasica.Cabecera("Tareas", null, Ui.Boton("Actualizar", () => Lanzar(CargarAsync)), nueva));

        var claves = ClavesDeArea();
        if (claves.Count > 0)
        {
            var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            chips.Children.Add(AreaBasica.Chip("Todas", _filtroArea is null, () => { _filtroArea = null; Pintar(); }));
            foreach (var clave in claves)
            {
                var k = clave;
                chips.Children.Add(AreaBasica.Chip(NombreArea(k), _filtroArea == k, () => { _filtroArea = k; Pintar(); }));
            }
            _cont.Children.Add(new ScrollViewer
            {
                Content = chips,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollMode = ScrollMode.Auto,
            });
        }

        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (!M.EsAdmin)
            _cont.Children.Add(AreaBasica.SoloLectura("Tu cuenta solo puede ver las tareas. Para cambiarlas hace falta una cuenta de administrador."));
        if (_cargando && !_cargado) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });

        var grupos = AgrupadorTareas.Agrupar(_pendientes, Hoy, _filtroArea);
        foreach (var g in grupos)
        {
            var titulo = Ui.Seccion($"{g.Titulo} · {g.Tareas.Count}");
            if (g.Clave == ClaveGrupoTareas.Atrasadas) titulo.Foreground = Calma.Bad;
            _cont.Children.Add(titulo);
            foreach (var t in g.Tareas) _cont.Children.Add(Fila(t));
        }
        if (grupos.Count == 0 && _cargado)
            _cont.Children.Add(Ui.Vacio("Todo hecho", _filtroArea is null ? "No tienes tareas pendientes." : "No hay tareas pendientes en esta área."));

        var hechas = (_filtroArea is null ? _hechas : _hechas.Where(t => t.Area == _filtroArea)).Take(15).ToList();
        if (hechas.Count > 0)
        {
            _cont.Children.Add(Ui.Seccion("Hechas recientemente"));
            foreach (var t in hechas) _cont.Children.Add(Fila(t));
        }

        _cont.Children.Add(Ui.Seccion("Panel"));
        _cont.Children.Add(AreaBasica.EnPanel("Ver todo en el panel", "/tareas/", "Tareas"));
    }

    // ---- Filas ----

    private static bool Vencida(TareaConId t) =>
        t.Hecho != true && !string.IsNullOrEmpty(t.Fecha) && string.CompareOrdinal(t.Fecha, Hoy) < 0;

    private static string? TextoFecha(TareaConId t)
    {
        if (string.IsNullOrEmpty(t.Fecha)) return null;
        if (t.Hecho == true) return FormatoBasico.FechaCorta(t.Fecha);
        if (Vencida(t)) return "Atrasada · " + FormatoBasico.FechaCorta(t.Fecha);
        return t.Fecha == Hoy ? "Hoy" : FormatoBasico.FechaCorta(t.Fecha);
    }

    private UIElement Fila(TareaConId t)
    {
        var hecha = t.Hecho ?? false;
        var puedeEditar = M.EsAdmin && t.ServerId is not null && !hecha;

        var texto = Ui.T(t.Texto, 14, color: hecha ? Calma.T2 : Calma.Ink);
        if (hecha) texto.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
        var info = Ui.V(4, texto);
        var meta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        if (!string.IsNullOrEmpty(t.Area))
            meta.Children.Add(Ui.Pastilla(NombreArea(t.Area)));
        if (TextoFecha(t) is { } f)
            meta.Children.Add(Ui.T(f, 12, color: Vencida(t) ? Calma.Bad : Calma.T2));
        if (meta.Children.Count > 0) info.Children.Add(meta);

        var caja = new CheckBox { IsChecked = hecha, IsEnabled = M.EsAdmin, MinWidth = 0, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        caja.Click += (s, e) => Lanzar(() => AlternarAsync(t));

        var acciones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        if (puedeEditar)
        {
            acciones.Children.Add(AreaBasica.BotonIcono("", "Editar", () => Lanzar(() => FormularioAsync(t))));
            acciones.Children.Add(AreaBasica.BotonIcono("", "Borrar", () => Lanzar(() => BorrarAsync(t)), Calma.Bad));
        }
        return Ui.Tarjeta(Ui.Fila(new[] { "32", "*", "Auto" }, caja, info, acciones), relleno: 10);
    }

    // ---- Cambios ----

    /// <summary>Marca o desmarca. Al marcar, la tarea pasa a «hechas» al instante y, si el servidor no lo acepta, se recarga.</summary>
    private async Task AlternarAsync(TareaConId t)
    {
        if (M.Client is not { } c) return;
        var hacer = !(t.Hecho ?? false);
        if (hacer)
        {
            _pendientes.RemoveAll(x => x.Clave == t.Clave);
            _hechas.Insert(0, t with { Hecho = true });
            Pintar();
        }
        try
        {
            await c.MarcarTareaAsync(t.Texto, hacer);
            _error = null;
        }
        catch (Exception e)
        {
            _error = M.Mensaje(e) ?? _error;
        }
        await CargarAsync();
    }

    private async Task BorrarAsync(TareaConId t)
    {
        if (t.ServerId is not int id) return;
        if (!await AreaBasica.Confirmar(XamlRoot, "¿Borrar esta tarea?", $"Se borrará «{t.Texto}».", "Borrar")) return;
        await CambiarAsync(c => c.BorrarTareaAsync(id));
    }

    /// <summary>Crear (t = null) o editar una tarea.</summary>
    private async Task FormularioAsync(TareaConId? t)
    {
        var texto = Ui.Campo("¿Qué tienes que hacer?", t?.Texto ?? "");
        texto.AcceptsReturn = true;
        texto.TextWrapping = TextWrapping.Wrap;
        texto.MinHeight = 64;
        var fecha = new AreaBasica.FechaOpcional(t?.Fecha);

        var areaInicial = t?.Area ?? _filtroArea ?? "personal";
        var opciones = ClavesDeArea();
        if (!opciones.Contains(areaInicial)) opciones.Add(areaInicial);
        if (!opciones.Contains("personal")) opciones.Insert(0, "personal");
        var area = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, Header = "Área" };
        foreach (var o in opciones) area.Items.Add(NombreArea(o));
        area.SelectedIndex = Math.Max(opciones.IndexOf(areaInicial), 0);

        var dialogo = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = t is null ? "Nueva tarea" : "Editar tarea",
            Content = Ui.V(10, texto, fecha.Vista, area),
            PrimaryButtonText = "Guardar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = texto.Text.Trim().Length > 0,
        };
        texto.TextChanged += (s, e) => dialogo.IsPrimaryButtonEnabled = texto.Text.Trim().Length > 0;
        if (await dialogo.ShowAsync() != ContentDialogResult.Primary) return;

        var limpio = texto.Text.Trim();
        if (limpio.Length == 0) return;
        var f = fecha.Clave;
        var a = opciones[Math.Max(area.SelectedIndex, 0)];
        if (t is null) await CambiarAsync(c => c.NuevaTareaAsync(limpio, f, a));
        else if (t.ServerId is int id) await CambiarAsync(c => c.EditarTareaAsync(id, limpio, f, a));
    }
}
