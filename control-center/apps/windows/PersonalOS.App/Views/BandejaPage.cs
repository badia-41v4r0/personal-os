using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Triage: lo que los agentes quieren hacer (esperan tu OK) y los avisos del sistema.</summary>
public sealed class BandejaPage : PaginaBase
{
    private List<Accion> _acciones = new();
    private List<Notificacion> _avisos = new();
    private readonly HashSet<string> _decidiendo = new();
    private int _pestana;   // 0 = por decidir, 1 = avisos
    private bool _cargando;
    private string? _error;

    private readonly StackPanel _cont = new() { Spacing = 12 };

    public BandejaPage() => Content = Ui.Pagina(_cont, 820);

    protected override void AlMostrar()
    {
        M.EventoEnVivo += AlEvento;
        M.ConexionCambiada += AlConectar;
        M.ContadoresCambiados += Pintar;
        Lanzar(CargarAsync);
    }

    protected override void AlOcultar()
    {
        M.EventoEnVivo -= AlEvento;
        M.ConexionCambiada -= AlConectar;
        M.ContadoresCambiados -= Pintar;
    }

    private void AlConectar()
    {
        if (M.Conectado) Lanzar(CargarAsync);
    }

    private void AlEvento(LiveEvent e)
    {
        if (e is LiveEvent.Aviso || (e is LiveEvent.Otro o && (o.Tipo.StartsWith("action") || o.Tipo.StartsWith("approval"))))
            Lanzar(CargarAsync);
    }

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        Pintar();
        try
        {
            _acciones = await c.AccionesAsync("pending");
            _avisos = await c.NotificacionesAsync();
            _error = null;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargando = false;
        Pintar();
    }

    private void Pintar()
    {
        _cont.Children.Clear();
        _cont.Children.Add(Ui.T("Bandeja", 28, true, serif: true));
        _cont.Children.Add(Ui.Segmentos(new[] { $"Por decidir ({_acciones.Count})", $"Avisos ({M.AvisosSinLeer})" }, _pestana, i =>
        {
            _pestana = i;
            Pintar();
        }));
        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (_pestana == 0) Decisiones(); else Avisos();
    }

    // ---- Por decidir ----

    private void Decisiones()
    {
        if (_acciones.Count == 0 && !_cargando)
            _cont.Children.Add(Ui.Vacio("Nada por decidir", "Cuando un agente quiera hacer algo, te lo enseñará aquí antes de hacerlo."));
        foreach (var a in _acciones) _cont.Children.Add(FilaAccion(a));
    }

    private UIElement FilaAccion(Accion a)
    {
        var cab = Ui.H(8, Ui.Pastilla(a.Capability, Tono.Plum));
        if (!string.IsNullOrEmpty(a.Actor)) cab.Children.Add(Ui.Pastilla(a.Actor!, Tono.Neutro));
        if (PODate.Parse(a.CreatedAt) is { } d) cab.Children.Add(Ui.T(PODate.Hace(d), 11, color: Calma.T3));

        var s = Ui.V(10, cab, Ui.T(a.Summary ?? a.Capability, 15, true));
        if (!string.IsNullOrEmpty(a.Reason)) s.Children.Add(Ui.T(a.Reason!, 13, color: Calma.T2));
        if (a.Payload?.Resumen is { Length: > 0 } p)
        {
            var t = Ui.T(p, 12, color: Calma.T2, maxLineas: 4);
            t.FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas");
            s.Children.Add(new Border { Background = Calma.Fill, CornerRadius = new CornerRadius(8), Padding = new Thickness(10), Child = t });
        }
        if (a.Tainted == true)
            s.Children.Add(Ui.T("⚠  Ha leído contenido de terceros: compruébalo bien antes de aprobar.", 12, color: Calma.Bad));

        var ocupada = _decidiendo.Contains(a.Id);
        var rechazar = Ui.Suave("Rechazar", Tono.Bad, () => Lanzar(() => DecidirAsync(a, false)), ancho: true);
        var aprobar = Ui.Suave("Aprobar", Tono.Acc, () => Lanzar(() => DecidirAsync(a, true)), ancho: true);
        rechazar.IsEnabled = aprobar.IsEnabled = !ocupada;
        var botones = Ui.Fila(new[] { "*", "*" }, rechazar, aprobar);
        s.Children.Add(botones);
        return Ui.Tarjeta(s);
    }

    private async Task DecidirAsync(Accion a, bool aprobar)
    {
        if (M.Client is not { } c || !_decidiendo.Add(a.Id)) return;
        Pintar();
        try
        {
            await c.DecidirAsync(a, aprobar);
            _acciones.RemoveAll(x => x.Id == a.Id);
            await M.RefrescarContadoresAsync();
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _decidiendo.Remove(a.Id);
        Pintar();
    }

    // ---- Avisos ----

    private void Avisos()
    {
        if (_avisos.Count > 0)
        {
            var todo = Ui.Boton("Marcar todo como leído", () => Lanzar(MarcarTodasAsync), Calma.Bg, Calma.Acc);
            todo.IsEnabled = M.AvisosSinLeer > 0;
            todo.HorizontalAlignment = HorizontalAlignment.Right;
            _cont.Children.Add(todo);
        }
        if (_avisos.Count == 0 && !_cargando)
            _cont.Children.Add(Ui.Vacio("Sin avisos", "Los avisos del sistema y de tus asistentes saldrán aquí."));
        foreach (var n in _avisos) _cont.Children.Add(FilaAviso(n));
    }

    private UIElement FilaAviso(Notificacion n)
    {
        var tono = n.Level switch { "critical" => Tono.Bad, "action" => Tono.Warn, "info" => Tono.Info, _ => Tono.Neutro };
        var punto = new Microsoft.UI.Xaml.Shapes.Ellipse
        {
            Width = 9, Height = 9, Margin = new Thickness(0, 6, 0, 0),
            Fill = n.Leida ? Calma.Surface : Calma.Acc, VerticalAlignment = VerticalAlignment.Top,
        };
        var titulo = Ui.T(n.Title, 14, !n.Leida);
        var hace = PODate.Parse(n.Ts) is { } d ? Ui.T(PODate.Hace(d), 11, color: Calma.T3) : Ui.T("", 11);
        var s = Ui.V(4, Ui.Fila(new[] { "*", "Auto" }, titulo, hace));
        if (!string.IsNullOrEmpty(n.Body)) s.Children.Add(Ui.T(n.Body!, 13, color: Calma.T2, maxLineas: 3));
        if (!string.IsNullOrEmpty(n.Source) && n.Source != "sistema") s.Children.Add(Ui.Pastilla(n.Source!, tono));

        var b = new Button
        {
            Content = Ui.Tarjeta(Ui.Fila(new[] { "Auto", "*" }, punto, s), n.Leida ? Calma.Bg : Calma.Surface, 12),
            Padding = new Thickness(0), Background = Calma.Bg, BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        b.Click += (_, _) => Lanzar(() => AbrirAvisoAsync(n));
        return b;
    }

    private async Task AbrirAvisoAsync(Notificacion n)
    {
        if (!n.Leida && M.Client is { } c)
        {
            try
            {
                await c.MarcarLeidaAsync(n.Id);
                var i = _avisos.FindIndex(x => x.Id == n.Id);
                if (i >= 0) _avisos[i] = n with { Read = true };
                await M.RefrescarContadoresAsync();
            }
            catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
            Pintar();
        }
        if (n.Url is { } url && url != "/" && !url.StartsWith("/bandeja")) M.AbrirRuta(url);
    }

    private async Task MarcarTodasAsync()
    {
        if (M.Client is not { } c) return;
        try
        {
            await c.MarcarTodasLeidasAsync();
            _avisos = _avisos.Select(x => x with { Read = true }).ToList();
            await M.RefrescarContadoresAsync();
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        Pintar();
    }
}
