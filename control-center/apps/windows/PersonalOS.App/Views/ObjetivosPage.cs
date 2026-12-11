using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Objetivos: los que persigues (con hitos y progreso) y los hábitos de hoy. Escribir pide cuenta de administrador.</summary>
public sealed class ObjetivosPage : PaginaBase
{
    private static readonly string[] Areas = { "personal", "carrera", "fitness", "educacion", "finanzas" };
    private static readonly string[] Plazos = { "corto", "medio", "largo" };

    private List<ObjetivosMeta> _objetivos = new();
    private List<ObjetivosHabito> _habitos = new();
    private string? _error;
    private bool _cargando;
    private bool _cargado;

    private readonly StackPanel _cont = new() { Spacing = 16 };

    public ObjetivosPage() => Content = Ui.Pagina(_cont, 720);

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

    // ---- Datos ----

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        Pintar();
        string? fallo = null;
        try { _objetivos = await c.ObjetivosListaAsync(); }
        catch (Exception e) { fallo = M.Mensaje(e); }
        try { _habitos = await c.ObjetivosHabitosAsync(); }
        catch (Exception e) { fallo ??= M.Mensaje(e); }
        _error = fallo;
        if (fallo is null) _cargado = true;
        _cargando = false;
        Pintar();
    }

    /// <summary>Ejecuta un cambio en el servidor y recarga. Devuelve null si fue bien o el mensaje de error.</summary>
    private async Task<string?> CambiarAsync(Func<ApiClient, Task> accion)
    {
        if (M.Client is not { } c) return "No hay conexión con el servidor.";
        try
        {
            await accion(c);
            _error = null;
        }
        catch (Exception e)
        {
            var m = M.Mensaje(e);
            _error = m ?? _error;
            Pintar();
            return m ?? "No se ha podido guardar.";
        }
        await CargarAsync();
        return null;
    }

    // ---- Pantalla ----

    private void Pintar()
    {
        _cont.Children.Clear();
        var nuevo = Ui.Principal("Nuevo objetivo", () => Lanzar(NuevoObjetivoAsync));
        nuevo.IsEnabled = M.EsAdmin;
        _cont.Children.Add(AreaBasica.Cabecera("Objetivos", "Lo que persigues y los hábitos que te acercan. El progreso sale de hitos reales.",
            Ui.Boton("Actualizar", () => Lanzar(CargarAsync)), nuevo));

        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (!M.EsAdmin)
            _cont.Children.Add(AreaBasica.SoloLectura("Tu cuenta solo puede ver los objetivos. Para cambiarlos hace falta una cuenta de administrador."));
        if (_cargando && !_cargado) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });

        _cont.Children.Add(Habitos());

        var activos = _objetivos.Where(o => o.Activo).ToList();
        var seccion = new StackPanel { Spacing = 10 };
        seccion.Children.Add(Ui.Seccion("En marcha"));
        if (activos.Count == 0 && _cargado)
            seccion.Children.Add(Ui.Tarjeta(Ui.Vacio("Sin objetivos activos", "Crea el primero con el botón «Nuevo objetivo».")));
        foreach (var o in activos) seccion.Children.Add(TarjetaObjetivo(o));
        _cont.Children.Add(seccion);

        var cerrados = _objetivos.Where(o => !o.Activo).ToList();
        if (cerrados.Count > 0) _cont.Children.Add(Cerrados(cerrados));
    }

    // ---- Hábitos ----

    private UIElement Habitos()
    {
        var nuevo = Ui.Boton("Nuevo hábito", () => Lanzar(NuevoHabitoAsync));
        nuevo.IsEnabled = M.EsAdmin;
        var titulo = Ui.Fila(new[] { "*", "Auto" }, Ui.Seccion("Hábitos de hoy"), nuevo);

        var lista = new StackPanel { Spacing = 0 };
        if (_habitos.Count == 0) lista.Children.Add(Ui.T("Sin hábitos todavía.", 13, color: Calma.T2));
        for (var i = 0; i < _habitos.Count; i++)
        {
            var h = _habitos[i];
            var caja = new CheckBox { IsChecked = h.Hoy, IsEnabled = M.EsAdmin, MinWidth = 0, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(caja, h.Hoy ? $"Desmarcar «{h.Nombre}» de hoy" : $"Marcar «{h.Nombre}» como hecho hoy");
            caja.Click += (s, e) => Lanzar(() => CambiarAsync(c => c.ObjetivosAlternarHabitoAsync(h.Id)));
            var nombre = Ui.T(h.Nombre, 14);
            nombre.VerticalAlignment = VerticalAlignment.Center;
            var racha = Ui.T(h.Racha > 0 ? $"{h.Racha} d" : "", 12, true, Calma.T2);
            racha.VerticalAlignment = VerticalAlignment.Center;
            racha.MinWidth = 30;
            racha.TextAlignment = TextAlignment.Right;
            var fila = Ui.Fila(new[] { "32", "*", "Auto", "Auto" }, caja, nombre, Semana(h.Semana), racha);
            fila.MinHeight = 40;
            lista.Children.Add(fila);
            if (i < _habitos.Count - 1) lista.Children.Add(Ui.Regla());
        }
        return Ui.V(10, titulo, Ui.Tarjeta(lista));
    }

    private static UIElement Semana(IReadOnlyList<bool> dias)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        foreach (var hecho in dias)
            p.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 8, Height = 8, Fill = hecho ? Calma.Acc : Calma.Fill });
        return p;
    }

    // ---- Un objetivo ----

    private UIElement TarjetaObjetivo(ObjetivosMeta o)
    {
        var partes = new List<string> { FormatoBasico.Capital(o.Area), ObjetivosTexto.Horizonte(o.Horizonte) };
        if (!string.IsNullOrEmpty(o.Fecha)) partes.Add(FormatoBasico.FechaCorta(o.Fecha));
        var cab = Ui.Fila(new[] { "*", "Auto" },
            Ui.V(3, Ui.T(o.Titulo, 16, true), Ui.T(string.Join(" · ", partes), 12, color: Calma.T2)),
            Ui.T(o.Progreso is int p ? $"{p} %" : "Sin hitos", 14, true, Calma.T2));

        var pila = Ui.V(12, cab);
        if (o.Progreso is int pr) pila.Children.Add(AreaBasica.Barra(pr, 100));

        foreach (var h in o.Hitos)
        {
            var texto = Ui.T(h.Titulo, 14, color: h.Hecho ? Calma.T2 : Calma.Ink);
            if (h.Hecho) texto.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
            var caja = new CheckBox { Content = texto, IsChecked = h.Hecho, IsEnabled = M.EsAdmin, MinWidth = 0 };
            caja.Click += (s, e) => Lanzar(() => CambiarAsync(c => c.ObjetivosAlternarHitoAsync(h.Id)));
            pila.Children.Add(caja);
        }

        if (M.EsAdmin)
        {
            var hito = Ui.Campo("Nuevo hito");
            var anadir = Ui.Boton("Añadir", () => { });
            async Task AnadirAsync()
            {
                var t = hito.Text.Trim();
                if (t.Length == 0) return;
                await CambiarAsync(c => c.ObjetivosNuevoHitoAsync(o.Id, t));
            }
            hito.KeyDown += (s, e) =>
            {
                if (e.Key == Windows.System.VirtualKey.Enter) { e.Handled = true; Lanzar(AnadirAsync); }
            };
            anadir.Click += (s, e) => Lanzar(AnadirAsync);
            pila.Children.Add(Ui.Fila(new[] { "*", "Auto" }, hito, anadir));
            pila.Children.Add(Ui.H(8,
                Ui.Suave("Conseguido", Tono.Acc, () => Lanzar(() => CambiarAsync(c => c.ObjetivosCambiarEstadoAsync(o.Id, "done")))),
                Ui.Boton("Abandonar", () => Lanzar(() => CambiarAsync(c => c.ObjetivosCambiarEstadoAsync(o.Id, "abandoned"))))));
        }
        return Ui.Tarjeta(pila);
    }

    private UIElement Cerrados(List<ObjetivosMeta> cerrados)
    {
        var lista = new StackPanel { Spacing = 0 };
        for (var i = 0; i < cerrados.Count; i++)
        {
            var o = cerrados[i];
            var titulo = Ui.T(o.Titulo, 14, color: Calma.T2);
            if (o.Estado == "abandoned") titulo.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
            titulo.VerticalAlignment = VerticalAlignment.Center;
            var acciones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            acciones.Children.Add(Ui.Pastilla(ObjetivosTexto.Estado(o.Estado), o.Estado == "done" ? Tono.Acc : Tono.Neutro));
            if (M.EsAdmin)
                acciones.Children.Add(Ui.Boton("Reabrir", () => Lanzar(() => CambiarAsync(c => c.ObjetivosCambiarEstadoAsync(o.Id, "active")))));
            var fila = Ui.Fila(new[] { "*", "Auto" }, titulo, acciones);
            fila.MinHeight = 44;
            lista.Children.Add(fila);
            if (i < cerrados.Count - 1) lista.Children.Add(Ui.Regla());
        }
        return Ui.V(10, Ui.Seccion("Cerrados"), Ui.Tarjeta(lista));
    }

    // ---- Formularios ----

    private async Task NuevoObjetivoAsync()
    {
        var titulo = Ui.Campo("¿Qué quieres conseguir?");
        titulo.AcceptsReturn = true;
        titulo.TextWrapping = TextWrapping.Wrap;
        var area = new ComboBox { Header = "Área", HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var a in Areas) area.Items.Add(FormatoBasico.Capital(a));
        area.SelectedIndex = 0;
        var plazo = new ComboBox { Header = "Plazo", HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var p in Plazos) plazo.Items.Add(FormatoBasico.Capital(ObjetivosTexto.Horizonte(p)));
        plazo.SelectedIndex = 1;
        var fecha = new AreaBasica.FechaOpcional();

        var f = new AreaBasica.FormularioDialogo(XamlRoot, "Nuevo objetivo", "Crear", titulo, area, plazo, fecha.Vista);
        f.PuedeGuardar = false;
        titulo.TextChanged += (s, e) => f.PuedeGuardar = M.EsAdmin && titulo.Text.Trim().Length > 0;
        await f.MostrarAsync(() =>
            CambiarAsync(c => c.ObjetivosCrearAsync(titulo.Text.Trim(), Areas[Math.Max(area.SelectedIndex, 0)],
                Plazos[Math.Max(plazo.SelectedIndex, 0)], fecha.Clave)));
    }

    private async Task NuevoHabitoAsync()
    {
        var nombre = Ui.Campo("Nombre del hábito");
        var f = new AreaBasica.FormularioDialogo(XamlRoot, "Nuevo hábito", "Añadir", nombre);
        f.PuedeGuardar = false;
        nombre.TextChanged += (s, e) => f.PuedeGuardar = M.EsAdmin && nombre.Text.Trim().Length > 0;
        await f.MostrarAsync(() => CambiarAsync(c => c.ObjetivosCrearHabitoAsync(nombre.Text.Trim())));
    }
}
