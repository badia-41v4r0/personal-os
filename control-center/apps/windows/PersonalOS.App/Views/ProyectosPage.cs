using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Proyectos: las repos del programador, su estado y sus encargos. Solo lectura (los encargos se piden desde el chat).</summary>
public sealed class ProyectosPage : PaginaBase
{
    private List<ProyectoResumen> _repos = new();
    private string? _error;
    private bool _cargando;
    private bool _cargado;

    private readonly StackPanel _cont = new() { Spacing = 10 };

    public ProyectosPage() => Content = Ui.Pagina(_cont, 820);

    protected override void AlMostrar()
    {
        M.ConexionCambiada += AlConectar;
        Lanzar(() => CargarAsync(false));
    }

    protected override void AlOcultar() => M.ConexionCambiada -= AlConectar;

    private void AlConectar()
    {
        if (M.Conectado) Lanzar(() => CargarAsync(false));
    }

    /// <summary><paramref name="refrescar"/> salta la caché de GitHub (10 min).</summary>
    private async Task CargarAsync(bool refrescar)
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        Pintar();
        try
        {
            _repos = await c.ProyectosListaAsync(refrescar);
            _error = null;
            _cargado = true;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargando = false;
        Pintar();
    }

    private static string TextoDelCommit(ProyectoCommit c) =>
        PODate.Parse(c.Date) is { } f ? c.Subject + " · " + PODate.Hace(f) : c.Subject;

    private static string TextoDePr(ProyectoResumen r)
    {
        var baseTexto = $"{r.Github.Prs.Count} PR";
        return r.Github.PrStaging is not null ? baseTexto + " (staging)" : baseTexto;
    }

    private static string TextoDeEncargos(ProyectoResumen r)
    {
        var baseTexto = $"{r.Encargos} encargos";
        return r.EncargosPendientes > 0 ? baseTexto + $" · {r.EncargosPendientes} en marcha" : baseTexto;
    }

    private void Pintar()
    {
        _cont.Children.Clear();
        var actualizar = Ui.Boton("Actualizar GitHub", () => Lanzar(() => CargarAsync(true)));
        actualizar.IsEnabled = !_cargando;
        var detalle = _repos.Count == 0
            ? "Repos del programador, su estado y los encargos."
            : $"{_repos.Count} {(_repos.Count == 1 ? "repo" : "repos")} del programador";
        _cont.Children.Add(EduUi.Cabecera("Proyectos", detalle, "← Áreas", actualizar));

        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(() => CargarAsync(false))));
        if (_cargando && !_cargado) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });
        if (_repos.Count == 0 && _cargado && _error is null)
            _cont.Children.Add(Ui.Vacio("No hay repos configuradas", "Se configuran en programador/repos.json, en tu servidor."));
        foreach (var r in _repos)
        {
            var repo = r;
            _cont.Children.Add(EduUi.Clicable(Tarjeta(repo), () => App.Ventana?.Abrir(new ProyectoDetallePage(repo.Nombre))));
        }
    }

    private UIElement Tarjeta(ProyectoResumen r)
    {
        var titulo = Ui.H(8, Ui.T("📦", 14), Ui.T(r.Nombre, 15, true, maxLineas: 1));
        UIElement derecha = new Grid();
        if (!string.IsNullOrEmpty(r.Area))
            derecha = Ui.Pastilla(M.Instancia?.Areas is { } areas && areas.TryGetValue(r.Area!, out var nombreArea) ? nombreArea : r.Area!);
        var info = Ui.V(6, Ui.Fila(new[] { "*", "Auto" }, titulo, derecha));

        info.Children.Add(r.Local.UltimoCommit is { } c
            ? Ui.T(TextoDelCommit(c), 12, color: Calma.T2, maxLineas: 2)
            : Ui.T("Sin clonar", 12, color: Calma.T3));

        info.Children.Add(Ui.H(14,
            Ui.T(TextoDePr(r), 12, color: r.Github.PrStaging is not null ? Calma.AccInk : Calma.T2),
            Ui.T($"{r.Github.Issues.Count} issues", 12, color: Calma.T2)));

        var linea = Ui.H(14, Ui.T(TextoDeEncargos(r), 12, color: Calma.T2));
        if (r.Local.Staging == true && r.Local.StagingPorDelante is int delante && delante > 0)
            linea.Children.Add(Ui.T($"staging +{delante}", 12, color: Calma.Warn));
        info.Children.Add(linea);

        if (!string.IsNullOrEmpty(r.Github.Error))
            info.Children.Add(Ui.T($"GitHub: {r.Github.Error}", 12, color: Calma.Bad, maxLineas: 2));
        return Ui.Tarjeta(info, relleno: 14);
    }
}
