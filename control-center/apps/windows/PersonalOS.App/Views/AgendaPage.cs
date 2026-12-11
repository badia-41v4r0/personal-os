using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Eventos de hoy y de la semana, y tus tareas (crear y marcar como hechas).</summary>
public sealed class AgendaPage : PaginaBase
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    private List<EventoCalendario> _eventos = new();
    private List<Tarea> _pendientes = new();
    private List<Tarea> _hechas = new();
    private string? _errorCalendario;
    private string? _error;
    private bool _cargando;
    private int _vista;   // 0 hoy, 1 semana, 2 tareas

    private readonly StackPanel _cont = new() { Spacing = 10 };

    private static string Hoy => PODate.ClaveDia(DateTimeOffset.Now);

    public AgendaPage() => Content = Ui.Pagina(_cont, 820);

    protected override void AlMostrar()
    {
        M.EventoEnVivo += AlEvento;
        M.ConexionCambiada += AlConectar;
        Lanzar(() => CargarAsync(false));
    }

    protected override void AlOcultar()
    {
        M.EventoEnVivo -= AlEvento;
        M.ConexionCambiada -= AlConectar;
    }

    private void AlConectar()
    {
        if (M.Conectado) Lanzar(() => CargarAsync(false));
    }

    private void AlEvento(LiveEvent e)
    {
        if (e is LiveEvent.Otro o && o.Tipo.StartsWith("tasks.")) Lanzar(() => CargarAsync(false));
    }

    private async Task CargarAsync(bool refrescar)
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        Pintar();
        try
        {
            var agenda = await c.AgendaAsync(7, refrescar);
            _eventos = agenda.Calendario?.Eventos ?? new();
            _errorCalendario = agenda.Calendario?.Error is { Length: > 0 } ce ? ce : null;
            var tareas = await c.TareasAsync();
            _pendientes = tareas.Pendientes;
            _hechas = tareas.Hechas ?? new();
            _error = null;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargando = false;
        Pintar();
    }

    private void Pintar()
    {
        _cont.Children.Clear();
        var cab = Ui.Fila(new[] { "*", "Auto", "Auto" }, Ui.T("Agenda", 28, true, serif: true),
            Ui.Boton("Actualizar", () => Lanzar(() => CargarAsync(true))),
            Ui.Principal("Nueva tarea", () => Lanzar(NuevaTareaAsync)));
        ((Button)((FrameworkElement)cab.Children[2])).IsEnabled = M.EsAdmin;
        _cont.Children.Add(cab);
        _cont.Children.Add(Ui.Segmentos(new[] { "Hoy", "Semana", "Tareas" }, _vista, i => { _vista = i; Pintar(); }));
        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(() => CargarAsync(false))));
        if (_errorCalendario is { } ec && _vista < 2) _cont.Children.Add(Ui.T("📅  " + ec, 13, color: Calma.Warn));
        if (_cargando && _eventos.Count == 0 && _pendientes.Count == 0) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });

        switch (_vista)
        {
            case 0: VistaHoy(); break;
            case 1: Semana(); break;
            default: Tareas(); break;
        }
    }

    // ---- Hoy ----

    private void VistaHoy()
    {
        var hoy = Hoy;
        var eventos = _eventos.Where(e => string.CompareOrdinal(e.Dia, hoy) <= 0 && string.CompareOrdinal(e.Hasta ?? e.Dia, hoy) >= 0)
            .OrderBy(e => e.Inicio ?? "", StringComparer.Ordinal).ToList();
        var tareas = _pendientes.Where(t => string.CompareOrdinal(t.Fecha ?? "9999", hoy) <= 0).ToList();

        _cont.Children.Add(Ui.Seccion("Eventos de hoy"));
        if (eventos.Count == 0) _cont.Children.Add(Ui.T("Nada en el calendario hoy.", 13, color: Calma.T2));
        foreach (var ev in eventos) _cont.Children.Add(FilaEvento(ev));

        _cont.Children.Add(Ui.Seccion("Tareas de hoy"));
        if (tareas.Count == 0) _cont.Children.Add(Ui.T("Sin tareas para hoy.", 13, color: Calma.T2));
        foreach (var t in tareas) _cont.Children.Add(FilaTarea(t));
    }

    // ---- Semana ----

    private void Semana()
    {
        if (_eventos.Count == 0 && !_cargando)
            _cont.Children.Add(Ui.Vacio("Semana libre", "No hay eventos en los próximos 7 días."));
        foreach (var dia in _eventos.GroupBy(e => e.Dia).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            _cont.Children.Add(Ui.Seccion(TituloDia(dia.Key)));
            foreach (var ev in dia.OrderBy(e => e.Inicio ?? "", StringComparer.Ordinal)) _cont.Children.Add(FilaEvento(ev));
        }
    }

    private static string TituloDia(string clave)
    {
        if (clave == Hoy) return "Hoy";
        return PODate.Dia(clave) is { } f ? Es.TextInfo.ToTitleCase(f.ToString("dddd d 'de' MMMM", Es)) : clave;
    }

    // ---- Tareas ----

    private void Tareas()
    {
        _cont.Children.Add(Ui.Seccion("Pendientes"));
        if (_pendientes.Count == 0 && !_cargando) _cont.Children.Add(Ui.T("Todo hecho.", 13, color: Calma.T2));
        foreach (var t in _pendientes) _cont.Children.Add(FilaTarea(t));
        if (_hechas.Count > 0)
        {
            _cont.Children.Add(Ui.Seccion("Hechas recientemente"));
            foreach (var t in _hechas) _cont.Children.Add(FilaTarea(t));
        }
    }

    // ---- Filas ----

    private static UIElement FilaEvento(EventoCalendario ev)
    {
        var detalle = string.Join(" · ", new[] { ev.Fin is { } f ? $"hasta {f}" : null, ev.Lugar, ev.Calendario }
            .Where(x => !string.IsNullOrEmpty(x)));
        var info = Ui.V(2, Ui.T(ev.Titulo, 14, true));
        if (detalle.Length > 0) info.Children.Add(Ui.T(detalle, 12, color: Calma.T2));
        var hora = Ui.T(ev.Inicio ?? "Todo el día", 14, color: ev.Inicio is null ? Calma.T3 : Calma.Ink, serif: true);
        UIElement derecha = ev.DeJarvis == true ? Ui.Pastilla("Jarvis", Tono.Acc) : new Grid();
        return Ui.Tarjeta(Ui.Fila(new[] { "96", "*", "Auto" }, hora, info, derecha), relleno: 12);
    }

    private UIElement FilaTarea(Tarea t)
    {
        var hecha = t.Hecho ?? false;
        var texto = Ui.T(t.Texto, 14);
        if (hecha) texto.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
        var info = Ui.V(2, texto);
        if (t.Fecha is { } fecha) info.Children.Add(Ui.T(t.Atrasada == true ? $"Atrasada · {fecha}" : fecha, 12, color: t.Atrasada == true ? Calma.Bad : Calma.T2));
        var caja = new CheckBox { IsChecked = hecha, IsEnabled = M.EsAdmin, MinWidth = 0, Padding = new Thickness(0) };
        caja.Click += (_, _) => Lanzar(() => AlternarAsync(t, caja.IsChecked == true));
        return Ui.Tarjeta(Ui.Fila(new[] { "32", "*" }, caja, info), relleno: 10);
    }

    private async Task AlternarAsync(Tarea t, bool hecho)
    {
        if (M.Client is not { } c) return;
        try
        {
            await c.MarcarTareaAsync(t.Texto, hecho);
            await CargarAsync(false);
        }
        catch (Exception e)
        {
            _error = M.Mensaje(e) ?? _error;
            Pintar();
        }
    }

    private async Task NuevaTareaAsync()
    {
        var texto = Ui.Campo("¿Qué tienes que hacer?");
        texto.AcceptsReturn = true;
        texto.TextWrapping = TextWrapping.Wrap;
        var conFecha = new CheckBox { Content = "Con fecha" };
        var fecha = new CalendarDatePicker { Date = DateTimeOffset.Now, IsEnabled = false, Language = "es-ES" };
        conFecha.Click += (_, _) => fecha.IsEnabled = conFecha.IsChecked == true;
        var dialogo = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Nueva tarea",
            Content = Ui.V(10, texto, conFecha, fecha),
            PrimaryButtonText = "Guardar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
        };
        if (await dialogo.ShowAsync() != ContentDialogResult.Primary) return;
        var t = texto.Text.Trim();
        if (t.Length == 0 || M.Client is not { } c) return;
        try
        {
            var f = conFecha.IsChecked == true && fecha.Date is { } d ? PODate.ClaveDia(d) : null;
            await c.NuevaTareaAsync(t, f);
            await CargarAsync(false);
        }
        catch (Exception e)
        {
            _error = M.Mensaje(e) ?? _error;
            Pintar();
        }
    }
}
