using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Conocimiento: busca y recorre la vault, abre y edita notas y revisa lo que el asistente sabe de ti.</summary>
public sealed class ConocimientoPage : PaginaBase
{
    private List<ConocimientoEntrada> _raiz = new();
    private List<ConocimientoRef> _recientes = new();
    /// <summary>null = no se está mostrando una búsqueda.</summary>
    private List<ConocimientoHallazgo>? _hallazgos;
    private string? _error;
    private string? _errorBusqueda;
    private bool _cargando;
    private bool _cargado;
    private bool _buscando;

    private readonly TextBox _caja = Ui.Campo("Buscar en la vault");
    private readonly StackPanel _cont = new() { Spacing = 10 };

    public ConocimientoPage()
    {
        _caja.KeyDown += (s, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter) Lanzar(BuscarAsync);
        };
        _caja.TextChanged += (s, e) =>
        {
            if (_caja.Text.Length == 0 && _hallazgos is not null) LimpiarBusqueda();
        };

        var actualizar = Ui.Boton("Actualizar", () => Lanzar(CargarAsync));
        var buscar = Ui.Principal("Buscar", () => Lanzar(BuscarAsync));
        var fijo = Ui.V(10,
            EduUi.Cabecera("Conocimiento", $"Tu vault: notas, resúmenes y lo que {M.NombreAsistente} guarda.", "← Áreas", actualizar),
            Ui.Fila(new[] { "*", "Auto" }, _caja, buscar));
        Content = Ui.Pagina(Ui.V(10, fijo, _cont), 820);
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
            _raiz = (await c.ConocimientoArbolAsync()).Items;
            _recientes = await c.ConocimientoRecientesAsync();
            _error = null;
            _cargado = true;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargando = false;
        Pintar();
    }

    private async Task BuscarAsync()
    {
        if (M.Client is not { } c) return;
        var q = _caja.Text.Trim();
        if (q.Length == 0)
        {
            LimpiarBusqueda();
            return;
        }
        _buscando = true;
        Pintar();
        try
        {
            _hallazgos = await c.ConocimientoBuscarAsync(q);
            _errorBusqueda = null;
        }
        catch (Exception e)
        {
            _hallazgos = new();
            if (M.Mensaje(e) is { } m) _errorBusqueda = m;
        }
        _buscando = false;
        Pintar();
    }

    private void LimpiarBusqueda()
    {
        _hallazgos = null;
        _errorBusqueda = null;
        _caja.Text = "";
        Pintar();
    }

    private void Pintar()
    {
        _cont.Children.Clear();
        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if ((_cargando && !_cargado) || _buscando) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });

        _cont.Children.Add(ConocimientoVista.Fila("🧠", "Qué sé de ti",
            $"Lo que {M.NombreAsistente} da por cierto. Confirma o descarta lo que propone.",
            () => App.Ventana?.Abrir(new ConocimientoSobreTiPage())));

        if (_hallazgos is { } hallazgos) Resultados(hallazgos);
        else
        {
            Recientes();
            _cont.Children.Add(Ui.Seccion("Vault"));
            if (_raiz.Count == 0 && _cargado) _cont.Children.Add(Ui.Vacio("La vault está vacía"));
            else if (_raiz.Count > 0) _cont.Children.Add(ConocimientoVista.Entradas(_raiz));
        }
        _cont.Children.Add(EduUi.VerEnPanel("Ver en el panel", "/conocimiento/", "Conocimiento"));
    }

    private void Resultados(List<ConocimientoHallazgo> hallazgos)
    {
        _cont.Children.Add(Ui.Fila(new[] { "*", "Auto" }, Ui.Seccion($"{hallazgos.Count} resultados"),
            Ui.Boton("Cerrar", LimpiarBusqueda)));
        if (_errorBusqueda is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(BuscarAsync)));
        else if (hallazgos.Count == 0 && !_buscando)
            _cont.Children.Add(Ui.Vacio("Sin resultados", "Prueba con otras palabras (mínimo 2 letras)."));
        foreach (var h in hallazgos)
        {
            var ruta = h.Path;
            var info = Ui.V(3, Ui.T(h.Name, 15, true), Ui.T(h.Path, 12, color: Calma.T3, maxLineas: 1));
            if (!string.IsNullOrEmpty(h.Snippet)) info.Children.Add(Ui.T(h.Snippet!, 12, color: Calma.T2, maxLineas: 3));
            _cont.Children.Add(EduUi.Clicable(Ui.Tarjeta(info, relleno: 12), () => App.Ventana?.Abrir(new ConocimientoNotaPage(ruta))));
        }
    }

    private void Recientes()
    {
        if (_recientes.Count == 0) return;
        _cont.Children.Add(Ui.Seccion("Recientes"));
        var caja = Ui.V(0);
        for (var i = 0; i < _recientes.Count; i++)
        {
            var r = _recientes[i];
            var ruta = r.Path;
            var hace = r.Mtime is { } t ? EduFechas.HaceUnix(t) : "";
            var fila = Ui.Fila(new[] { "*", "Auto" }, Ui.T(r.Name, 14, maxLineas: 1), Ui.T(hace, 12, color: Calma.T3));
            fila.Margin = new Thickness(0, 10, 0, 10);
            if (i > 0) caja.Children.Add(Ui.Regla());
            caja.Children.Add(EduUi.Clicable(fila, () => App.Ventana?.Abrir(new ConocimientoNotaPage(ruta))));
        }
        _cont.Children.Add(Ui.Tarjeta(caja, relleno: 14));
    }
}

/// <summary>Piezas de la vault compartidas por la portada y las carpetas.</summary>
internal static class ConocimientoVista
{
    /// <summary>Una fila con icono, título y detalle, dentro de una tarjeta que se pulsa.</summary>
    public static UIElement Fila(string icono, string titulo, string? detalle, Action alPulsar)
    {
        var emoji = new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(12), Background = Calma.AccSoft,
            Child = new TextBlock { Text = icono, FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var info = Ui.V(2, Ui.T(titulo, 15, true));
        if (!string.IsNullOrEmpty(detalle)) info.Children.Add(Ui.T(detalle!, 12, color: Calma.T2, maxLineas: 2));
        return EduUi.Clicable(Ui.Tarjeta(Ui.Fila(new[] { "Auto", "*", "Auto" }, emoji, info, Ui.T("›", 20, color: Calma.T3)), relleno: 12), alPulsar);
    }

    /// <summary>Carpetas y archivos de una carpeta de la vault: las carpetas se abren, las notas se leen.</summary>
    public static UIElement Entradas(IReadOnlyList<ConocimientoEntrada> entradas)
    {
        var caja = Ui.V(0);
        for (var i = 0; i < entradas.Count; i++)
        {
            var e = entradas[i];
            var ruta = e.Path;
            var nombre = e.Name;
            var fila = Ui.Fila(new[] { "28", "*", "Auto" },
                Ui.T(e.Dir ? "📁" : "📄", 14),
                Ui.T(e.Titulo, 14, maxLineas: 1),
                Ui.T(e.Dir ? "›" : "", 18, color: Calma.T3));
            fila.Margin = new Thickness(0, 10, 0, 10);
            Action abrir = e.Dir
                ? () => App.Ventana?.Abrir(new ConocimientoCarpetaPage(ruta, nombre))
                : () => App.Ventana?.Abrir(new ConocimientoNotaPage(ruta));
            if (i > 0) caja.Children.Add(Ui.Regla());
            caja.Children.Add(EduUi.Clicable(fila, abrir));
        }
        return Ui.Tarjeta(caja, relleno: 14);
    }
}

/// <summary>El contenido de una carpeta de la vault.</summary>
public sealed class ConocimientoCarpetaPage : PaginaBase
{
    private readonly string _ruta;
    private readonly string _nombre;
    private List<ConocimientoEntrada> _entradas = new();
    private string? _error;
    private bool _cargado;

    private readonly StackPanel _cont = new() { Spacing = 10 };

    public ConocimientoCarpetaPage(string ruta, string nombre)
    {
        _ruta = ruta;
        _nombre = nombre;
        Content = Ui.Pagina(_cont, 820);
    }

    protected override void AlMostrar() => Lanzar(CargarAsync);

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        try
        {
            _entradas = (await c.ConocimientoArbolAsync(_ruta)).Items;
            _error = null;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargado = true;
        Pintar();
    }

    private void Pintar()
    {
        _cont.Children.Clear();
        _cont.Children.Add(EduUi.Cabecera(_nombre, _ruta, "← Atrás", Ui.Boton("Actualizar", () => Lanzar(CargarAsync))));
        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (_entradas.Count == 0 && _cargado && _error is null) _cont.Children.Add(Ui.Vacio("Carpeta vacía"));
        else if (_entradas.Count > 0) _cont.Children.Add(ConocimientoVista.Entradas(_entradas));
        if (!_cargado && _error is null) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });
    }
}
