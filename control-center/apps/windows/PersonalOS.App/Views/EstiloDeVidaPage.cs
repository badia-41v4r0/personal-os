using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Estilo de vida: viajes, actividades, compras, garantías, suscripciones e intereses. Escribir pide cuenta de administrador.</summary>
public sealed class EstiloDeVidaPage : PaginaBase
{
    private List<EstiloElemento> _elementos = new();
    private string? _error;
    private bool _cargando;
    private bool _cargado;

    private readonly StackPanel _cont = new() { Spacing = 16 };

    public EstiloDeVidaPage() => Content = Ui.Pagina(_cont, 720);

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

    private static string Icono(string tipo) => tipo switch
    {
        "viaje" => "✈",
        "actividad" => "🚶",
        "compra" => "🛍",
        "garantia" => "🛡",
        "suscripcion" => "🔄",
        "interes" => "⭐",
        _ => "🌿",
    };

    // ---- Datos ----

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        Pintar();
        try
        {
            _elementos = await c.EstiloListaAsync();
            _error = null;
            _cargado = true;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargando = false;
        Pintar();
    }

    private async Task<string?> CrearAsync(string tipo, string titulo, string? dia)
    {
        if (M.Client is not { } c) return "No hay conexión con el servidor.";
        try
        {
            await c.EstiloCrearAsync(tipo, titulo, dia);
            _error = null;
        }
        catch (Exception e)
        {
            _error = M.Mensaje(e) ?? _error;
            Pintar();
            return M.Mensaje(e) ?? "No se ha podido guardar.";
        }
        await CargarAsync();
        return null;
    }

    private async Task BorrarAsync(EstiloElemento el)
    {
        if (!await AreaBasica.Confirmar(XamlRoot, "¿Quitar este elemento?", $"Se quitará «{el.Titulo}».", "Quitar")) return;
        if (M.Client is not { } c) return;
        try
        {
            await c.EstiloBorrarAsync(el.Id);
            _elementos.RemoveAll(x => x.Id == el.Id);
            _error = null;
            Pintar();
        }
        catch (Exception e)
        {
            _error = M.Mensaje(e) ?? _error;
            await CargarAsync();
        }
    }

    // ---- Pantalla ----

    private void Pintar()
    {
        _cont.Children.Clear();
        var anadir = Ui.Principal("Añadir", () => Lanzar(AnadirAsync));
        anadir.IsEnabled = M.EsAdmin;
        var detalle = _elementos.Count == 0 ? "Viajes, actividades, compras, garantías y lo que te interesa."
            : $"{_elementos.Count} {(_elementos.Count == 1 ? "elemento" : "elementos")}";
        _cont.Children.Add(AreaBasica.Cabecera("Estilo de vida", detalle, Ui.Boton("Actualizar", () => Lanzar(CargarAsync)), anadir));

        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (!M.EsAdmin)
            _cont.Children.Add(AreaBasica.SoloLectura("Tu cuenta solo puede ver esta lista. Para cambiarla hace falta una cuenta de administrador."));
        if (_cargando && !_cargado) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });
        if (_elementos.Count == 0 && _cargado)
            _cont.Children.Add(Ui.Tarjeta(Ui.Vacio("Aún no has añadido nada", "Viajes, actividades, compras, garantías…")));
        foreach (var g in EstiloTipos.Agrupar(_elementos)) _cont.Children.Add(Grupo(g));
    }

    private UIElement Grupo(EstiloGrupo g)
    {
        var lista = new StackPanel { Spacing = 0 };
        for (var i = 0; i < g.Elementos.Count; i++)
        {
            var el = g.Elementos[i];
            var icono = Ui.T(Icono(el.Tipo), 16);
            icono.VerticalAlignment = VerticalAlignment.Center;
            var info = Ui.V(2, Ui.T(el.Titulo, 14));
            if (!string.IsNullOrEmpty(el.Nota)) info.Children.Add(Ui.T(el.Nota!, 12, color: Calma.T2));
            info.VerticalAlignment = VerticalAlignment.Center;
            var derecha = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            if (!string.IsNullOrEmpty(el.Dia)) derecha.Children.Add(Ui.T(FormatoBasico.FechaCorta(el.Dia), 12, color: Calma.T2));
            if (M.EsAdmin)
                derecha.Children.Add(AreaBasica.BotonIcono("", "Quitar " + el.Titulo, () => Lanzar(() => BorrarAsync(el)), Calma.T3));
            var fila = Ui.Fila(new[] { "28", "*", "Auto" }, icono, info, derecha);
            fila.MinHeight = 44;
            lista.Children.Add(fila);
            if (i < g.Elementos.Count - 1) lista.Children.Add(Ui.Regla());
        }
        return Ui.V(10, Ui.Seccion(g.Titulo), Ui.Tarjeta(lista));
    }

    // ---- Añadir ----

    private async Task AnadirAsync()
    {
        var tipo = new ComboBox { Header = "Tipo", HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var t in EstiloTipos.Todos) tipo.Items.Add(t.Titulo);
        tipo.SelectedIndex = 0;
        var titulo = Ui.Campo("Título");
        var fecha = new AreaBasica.FechaOpcional();

        var f = new AreaBasica.FormularioDialogo(XamlRoot, "Añadir", "Guardar", tipo, titulo, fecha.Vista);
        f.PuedeGuardar = false;
        titulo.TextChanged += (s, e) => f.PuedeGuardar = M.EsAdmin && titulo.Text.Trim().Length > 0;
        await f.MostrarAsync(() =>
            CrearAsync(EstiloTipos.Todos[Math.Max(tipo.SelectedIndex, 0)].Clave, titulo.Text.Trim(), fecha.Clave));
    }
}
