using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Una repo del programador: ramas con sus commits, encargos, pull requests e issues.</summary>
public sealed class ProyectoDetallePage : PaginaBase
{
    private readonly string _nombre;
    private ProyectoDetalle? _detalle;
    private string? _error;
    private bool _cargando;

    private readonly StackPanel _cont = new() { Spacing = 10 };

    public ProyectoDetallePage(string nombre)
    {
        _nombre = nombre;
        Content = Ui.Pagina(_cont, 820);
    }

    protected override void AlMostrar()
    {
        M.ConexionCambiada += AlConectar;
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
            _detalle = await c.ProyectoDetalleAsync(_nombre);
            _error = null;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargando = false;
        Pintar();
    }

    /// <summary>Las issues que piden una decisión van primero.</summary>
    private static bool EsDecision(ProyectoEnlace i) => (i.Etiquetas ?? new()).Contains("decision");

    private string NombreDeArea(string a) =>
        M.Instancia?.Areas is { } areas && areas.TryGetValue(a, out var n) ? n : a;

    private void Pintar()
    {
        _cont.Children.Clear();
        var acciones = new List<UIElement> { Ui.Boton("Actualizar", () => Lanzar(CargarAsync)) };
        if (_detalle is { Owner: { Length: > 0 } owner } d
            && Uri.TryCreate($"https://github.com/{owner}/{d.Nombre}", UriKind.Absolute, out var url))
            acciones.Add(new HyperlinkButton { Content = "GitHub ↗", NavigateUri = url });
        _cont.Children.Add(EduUi.Cabecera(_nombre, null, "← Proyectos", acciones.ToArray()));

        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (_cargando && _detalle is null) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });
        if (_detalle is not { } det) return;

        Resumen(det);
        Estado(det);
        foreach (var rama in det.Ramas) Commits(rama, det.Commits.TryGetValue(rama, out var l) ? l : new());
        if (!det.Local.Clonada)
            _cont.Children.Add(Ui.Vacio("La repo no está clonada", "No hay copia en repos/ del servidor."));
        Encargos(det);
        Enlaces("Pull requests", det.Github.Prs, "Ningún pull request abierto.", det.Github.Error);
        Enlaces("Issues", det.Github.Issues.OrderBy(i => EsDecision(i) ? 0 : 1).ToList(), "Ninguna issue abierta.", null);
    }

    // ---- Secciones ----

    private void Resumen(ProyectoDetalle d)
    {
        var partes = new List<string>();
        if (d.Area is { Length: > 0 } a) partes.Add(NombreDeArea(a));
        if (d.Modelo is { Length: > 0 } mo)
            partes.Add($"programador con {mo}" + (d.Minutos is { } min ? $", {min} min" : "") + (d.ConSubagentes ? ", con subagentes" : ""));
        if (partes.Count > 0) _cont.Children.Add(Ui.T(string.Join(" · ", partes), 13, color: Calma.T2));
    }

    private static UIElement Par(string k, string v)
    {
        var valor = Ui.T(v, 13);
        valor.TextAlignment = TextAlignment.Right;
        return Ui.Fila(new[] { "*", "Auto" }, Ui.T(k, 13, color: Calma.T2), valor);
    }

    private void Estado(ProyectoDetalle d)
    {
        _cont.Children.Add(Ui.Seccion("Estado"));
        var caja = Ui.V(8,
            Par("Rama principal", d.Local.Principal ?? "—"),
            Par("staging", d.Local.Staging == true ? $"{d.Local.StagingPorDelante ?? 0} commits por delante" : "no existe aún"));
        if (EduUi.Web(d.Github.PrStaging) is { } url)
            caja.Children.Add(new HyperlinkButton { Content = "PR de staging pendiente de revisar", NavigateUri = url, Padding = new Thickness(0) });
        caja.Children.Add(Ui.T("Datos de repos/ (el espacio de trabajo del programador) y de GitHub (se actualizan cada 10 min).", 12, color: Calma.T3));
        _cont.Children.Add(Ui.Tarjeta(caja, relleno: 14));
    }

    private void Commits(string rama, List<ProyectoCommit> lista)
    {
        _cont.Children.Add(Ui.Seccion(rama));
        var caja = Ui.V(0);
        if (lista.Count == 0) caja.Children.Add(Ui.T("Sin commits", 13, color: Calma.T2));
        for (var i = 0; i < lista.Count; i++)
        {
            var c = lista[i];
            var hash = Ui.T(c.Hash, 12, color: Calma.T3);
            hash.FontFamily = new FontFamily("Consolas");
            var hace = PODate.Parse(c.Date) is { } f ? PODate.Hace(f) : "";
            var fila = Ui.Fila(new[] { "64", "*", "Auto" }, hash, Ui.T(c.Subject, 13, maxLineas: 2), Ui.T(hace, 12, color: Calma.T3));
            fila.Margin = new Thickness(0, 8, 0, 8);
            if (i > 0) caja.Children.Add(Ui.Regla());
            caja.Children.Add(fila);
        }
        _cont.Children.Add(Ui.Tarjeta(caja, relleno: 14));
    }

    private void Encargos(ProyectoDetalle d)
    {
        _cont.Children.Add(Ui.Seccion("Encargos del programador"));
        var caja = Ui.V(0);
        if (d.Encargos.Count == 0)
            caja.Children.Add(Ui.T($"Ninguno todavía. Se los pides a {M.NombreAsistente} desde el chat.", 13, color: Calma.T2));
        for (var i = 0; i < d.Encargos.Count; i++)
        {
            var e = d.Encargos[i];
            var tono = e.Estado == "hechos" ? Tono.Acc : (e.Estado == "en-curso" ? Tono.Warn : Tono.Neutro);
            var hace = e.Mtime is { } t ? EduFechas.HaceUnix(t) : null;
            var sub = string.Join(" · ", new[] { e.Tipo, hace }.Where(x => !string.IsNullOrEmpty(x)));
            var info = Ui.V(3, Ui.Fila(new[] { "*", "Auto" }, Ui.T(e.Titulo, 14, true, maxLineas: 2), Ui.Pastilla(e.EtiquetaDeEstado, tono)));
            if (sub.Length > 0) info.Children.Add(Ui.T(sub, 12, color: Calma.T2));
            if (!string.IsNullOrEmpty(e.Resultado)) info.Children.Add(Ui.T(e.Resultado!, 12, color: Calma.T2, maxLineas: 3));
            info.Margin = new Thickness(0, 8, 0, 8);
            var ruta = e.Path;
            if (i > 0) caja.Children.Add(Ui.Regla());
            caja.Children.Add(EduUi.Clicable(info, () => App.Ventana?.Abrir(new ConocimientoNotaPage(ruta))));
        }
        _cont.Children.Add(Ui.Tarjeta(caja, relleno: 14));
    }

    private void Enlaces(string titulo, List<ProyectoEnlace> lista, string vacio, string? error)
    {
        _cont.Children.Add(Ui.Seccion($"{titulo} · {lista.Count}"));
        var caja = Ui.V(0);
        if (!string.IsNullOrEmpty(error)) caja.Children.Add(Ui.T($"GitHub: {error}", 13, color: Calma.Bad));
        else if (lista.Count == 0) caja.Children.Add(Ui.T(vacio, 13, color: Calma.T2));
        for (var i = 0; i < lista.Count; i++)
        {
            var x = lista[i];
            var etiquetas = Ui.H(4);
            foreach (var l in x.Etiquetas ?? new()) etiquetas.Children.Add(Ui.Pastilla(l, l == "decision" ? Tono.Warn : Tono.Neutro));
            var numero = Ui.T($"#{x.Numero}", 12, color: Calma.T3);
            numero.FontFamily = new FontFamily("Consolas");
            var fila = Ui.Fila(new[] { "52", "*", "Auto" }, numero, EduUi.Enlace(x.Titulo, x.Url, 13, false), etiquetas);
            fila.Margin = new Thickness(0, 8, 0, 8);
            if (i > 0) caja.Children.Add(Ui.Regla());
            caja.Children.Add(fila);
        }
        _cont.Children.Add(Ui.Tarjeta(caja, relleno: 14));
    }
}
