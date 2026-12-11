using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Ocio: pelis y series con carátula, estado, nota y progreso. Las carátulas piden sesión, así que se descargan
/// con el cliente autenticado. Escribir pide cuenta de administrador.</summary>
public sealed class OcioPage : PaginaBase
{
    private List<OcioItem> _items = new();
    private bool _tmdb;
    private string? _error;
    private string? _errorAccion;
    private string? _errorBusqueda;
    private List<OcioResultado> _resultados = new();
    private bool _buscando;
    private bool _cargando;
    private bool _cargado;
    private bool _ocupado;

    private OcioEstado? _filtro;
    private string? _tipoFiltro;   // null = todos, «pelicula» o «serie»
    private CancellationTokenSource? _busqueda;

    private readonly StackPanel _cont = new() { Spacing = 14 };
    private readonly StackPanel _avisos = new() { Spacing = 10 };
    private readonly StackPanel _filtros = new() { Spacing = 10 };
    private readonly StackPanel _lista = new() { Spacing = 14 };

    // El buscador se crea una vez: así no pierde el texto ni el foco al repintar la lista.
    private readonly Border _buscador;
    private readonly TextBlock _avisoTmdb = Ui.T("Falta la clave de TMDB en el servidor: de momento se añaden a mano (elige Pelis o Series), sin carátula ni información.", 12, color: Calma.T2);
    private readonly TextBox _texto = Ui.Campo("Busca una peli o serie…");
    private readonly ComboBox _tipoBusqueda;
    private readonly ComboBox _anadirComo;
    private readonly Button _anadirAMano;
    private readonly TextBlock _textoError = Ui.T("", 13, color: Calma.Bad);
    private readonly StackPanel _resultadosPanel = new() { Spacing = 8 };

    private static readonly string[] TiposBusqueda = { "", "pelicula", "serie" };

    public OcioPage()
    {
        _tipoBusqueda = PiezasFCO.Lista(new[] { "Pelis y series", "Pelis", "Series" }, 0, i => BuscarConEspera());
        _anadirComo = PiezasFCO.Lista(OcioEstadoTexto.Todos.Select(e => "Añadir como: " + e.Titulo()), 1);
        _anadirAMano = Ui.Principal("Añadir", () => Lanzar(AnadirAManoAsync));
        _texto.TextChanged += (s, ev) =>
        {
            _anadirAMano.IsEnabled = PuedeAnadirAMano;
            BuscarConEspera();
        };

        _buscador = Ui.Tarjeta(Ui.V(10,
            _avisoTmdb,
            _texto,
            Ui.Fila(new[] { "*", "*" }, _tipoBusqueda, _anadirComo),
            _anadirAMano,
            _textoError,
            _resultadosPanel));
        _buscador.Visibility = Visibility.Collapsed;
        _tipoBusqueda.HorizontalAlignment = HorizontalAlignment.Stretch;
        _anadirComo.HorizontalAlignment = HorizontalAlignment.Stretch;

        _cont.Children.Add(_avisos);
        _cont.Children.Add(_buscador);
        _cont.Children.Add(_filtros);
        _cont.Children.Add(_lista);
        Content = Ui.Pagina(_cont, 860);
    }

    protected override void AlMostrar()
    {
        M.ConexionCambiada += AlConectar;
        Lanzar(CargarAsync);
    }

    protected override void AlOcultar()
    {
        M.ConexionCambiada -= AlConectar;
        _busqueda?.Cancel();
    }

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
        try
        {
            var l = await c.OcioListaAsync();
            _items = l.Items;
            _tmdb = l.Tmdb;
            _error = null;
            _cargado = true;
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) _error = m;
        }
        _cargando = false;
        Pintar();
    }

    /// <summary>Ejecuta un cambio y, si sale bien, vuelve a leer todo.</summary>
    private async Task<bool> AccionAsync(Func<ApiClient, Task> operacion)
    {
        if (M.Client is not { } c) return false;
        _ocupado = true;
        try
        {
            await operacion(c);
            _errorAccion = null;
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) _errorAccion = m;
            _ocupado = false;
            Pintar();
            return false;
        }
        _ocupado = false;
        await CargarAsync();
        return true;
    }

    // ---- Búsqueda ----

    private string? TipoBuscado => TiposBusqueda[Math.Max(0, _tipoBusqueda.SelectedIndex)] is { Length: > 0 } t ? t : null;

    private string EstadoAnadir => OcioEstadoTexto.Todos[Math.Max(0, _anadirComo.SelectedIndex)].Clave();

    private bool PuedeAnadirAMano => M.EsAdmin && !_ocupado && _texto.Text.Trim().Length > 0 && TipoBuscado is not null;

    private void BuscarConEspera()
    {
        _busqueda?.Cancel();
        var cts = new CancellationTokenSource();
        _busqueda = cts;
        Lanzar(() => BuscarAsync(cts.Token));
    }

    /// <summary>Espera a que se deje de escribir antes de buscar.</summary>
    private async Task BuscarAsync(CancellationToken ct)
    {
        try { await Task.Delay(350, ct); }
        catch (OperationCanceledException) { return; }
        var texto = _texto.Text.Trim();
        if (!_tmdb || texto.Length < 2)
        {
            _resultados = new();
            _errorBusqueda = null;
            _buscando = false;
            PintarResultados();
            return;
        }
        if (M.Client is not { } c) return;
        _buscando = true;
        PintarResultados();
        try
        {
            var r = await c.OcioBuscarAsync(texto, TipoBuscado, ct);
            if (ct.IsCancellationRequested) return;
            _resultados = r;
            _errorBusqueda = null;
        }
        catch (Exception e)
        {
            if (ct.IsCancellationRequested) return;
            if (M.Mensaje(e) is { } m) _errorBusqueda = m;
        }
        _buscando = false;
        PintarResultados();
    }

    private async Task AnadirAManoAsync()
    {
        if (TipoBuscado is not { } tipo) return;
        var titulo = _texto.Text.Trim();
        if (await AccionAsync(c => c.OcioAnadirAsync(tipo, null, titulo, EstadoAnadir))) _texto.Text = "";
    }

    private async Task AnadirResultadoAsync(OcioResultado r)
    {
        if (await AccionAsync(c => c.OcioAnadirAsync(r.Tipo, r.TmdbId, "", EstadoAnadir))) _texto.Text = "";
    }

    // ---- Pantalla ----

    private void Pintar()
    {
        _avisos.Children.Clear();
        _avisos.Children.Add(PiezasFCO.Cabecera("Ocio", Ui.Boton("Actualizar", () => Lanzar(CargarAsync))));
        if (!M.EsAdmin) _avisos.Children.Add(PiezasFCO.SoloLectura("tu lista"));
        if (_error is { } e) _avisos.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (_errorAccion is { } ea) _avisos.Children.Add(Ui.Aviso(ea));
        if (_cargando && !_cargado) _avisos.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });

        _buscador.Visibility = _cargado ? Visibility.Visible : Visibility.Collapsed;
        _avisoTmdb.Visibility = _tmdb ? Visibility.Collapsed : Visibility.Visible;
        _texto.PlaceholderText = _tmdb ? "Busca una peli o serie…" : "Título";
        _anadirAMano.Visibility = _tmdb ? Visibility.Collapsed : Visibility.Visible;
        _anadirAMano.IsEnabled = PuedeAnadirAMano;
        _anadirComo.IsEnabled = M.EsAdmin;
        PintarResultados();

        PintarFiltros();
        PintarLista();
    }

    private void PintarResultados()
    {
        _textoError.Text = _errorBusqueda ?? "";
        _textoError.Visibility = _errorBusqueda is null ? Visibility.Collapsed : Visibility.Visible;
        _resultadosPanel.Children.Clear();
        if (!_tmdb || _texto.Text.Trim().Length < 2) return;
        if (_buscando && _resultados.Count == 0)
            _resultadosPanel.Children.Add(new ProgressRing { IsActive = true, Width = 24, Height = 24 });
        else if (_resultados.Count == 0 && !_buscando && _errorBusqueda is null)
            _resultadosPanel.Children.Add(Ui.T("Sin resultados.", 13, color: Calma.T2));
        foreach (var r in _resultados) _resultadosPanel.Children.Add(FilaResultado(r));
    }

    private UIElement FilaResultado(OcioResultado r)
    {
        var poster = new ImagenRemotaFCO(r.Tipo == "serie" ? "📺" : "🎞", ancho: 37, alto: 56, radio: 6);
        poster.Cargar(r.Poster.Length == 0 ? "" : "ocio-w92-" + r.Poster, c => c.OcioImagenAsync("w92", r.Poster));
        var info = Ui.V(2, Ui.T(r.Titulo + (r.Anio is int a ? $" ({a})" : ""), 14, true, maxLineas: 1),
            Ui.T(r.Tipo == "serie" ? "Serie" : "Peli", 12, color: Calma.T2));
        if (r.Sinopsis.Length > 0) info.Children.Add(Ui.T(r.Sinopsis, 12, color: Calma.T2, maxLineas: 2));
        var mas = Ui.T("＋", 20, color: Calma.AccInk);
        mas.VerticalAlignment = VerticalAlignment.Center;
        var boton = new Button
        {
            Content = Ui.Fila(new[] { "Auto", "*", "Auto" }, poster, info, mas),
            Background = Calma.Surface,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            IsEnabled = M.EsAdmin && !_ocupado,
        };
        foreach (var k in new[] { "ButtonBackground", "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) boton.Resources[k] = Calma.Surface;
        boton.Click += (s, ev) => Lanzar(() => AnadirResultadoAsync(r));
        return boton;
    }

    private int Cuenta(OcioEstado e) =>
        _items.Count(i => i.Estado == e.Clave() && (_tipoFiltro is null || i.Tipo == _tipoFiltro));

    private void PintarFiltros()
    {
        _filtros.Children.Clear();
        var chips = Ui.H(8, PiezasFCO.Chip("Todo", _filtro is null, () => { _filtro = null; PintarFiltros(); PintarLista(); }));
        foreach (var e in OcioEstadoTexto.Todos)
        {
            var estado = e;
            chips.Children.Add(PiezasFCO.Chip($"{e.Titulo()} {Cuenta(e)}", _filtro == e, () => { _filtro = estado; PintarFiltros(); PintarLista(); }));
        }
        var tipos = new[] { null, "pelicula", "serie" };
        var tipo = PiezasFCO.Lista(new[] { "Pelis y series", "Solo pelis", "Solo series" }, Array.IndexOf(tipos, _tipoFiltro), i =>
        {
            if (tipos[i] == _tipoFiltro) return;
            _tipoFiltro = tipos[i];
            PintarFiltros();
            PintarLista();
        });
        _filtros.Children.Add(Ui.Fila(new[] { "*", "Auto" }, chips, tipo));
    }

    private void PintarLista()
    {
        _lista.Children.Clear();
        var visibles = OcioFiltros.Visibles(_items, _filtro, _tipoFiltro);
        if (_items.Count == 0 && _cargado)
            _lista.Children.Add(Ui.Tarjeta(Ui.Vacio("Aún no has añadido nada", "Busca arriba una peli o serie.")));
        else if (visibles.Count == 0 && _cargado)
            _lista.Children.Add(Ui.T("Nada con este filtro.", 13, color: Calma.T2));
        var rejilla = new RejillaFCO { AnchoMinimo = 150, Espacio = 16 };
        foreach (var i in visibles) rejilla.Children.Add(Tarjeta(i));
        _lista.Children.Add(rejilla);
    }

    // ---- Tarjeta ----

    private UIElement Tarjeta(OcioItem item)
    {
        var icono = item.EsSerie ? "📺" : "🎞";
        var poster = new ImagenRemotaFCO(icono, radio: 12) { HorizontalAlignment = HorizontalAlignment.Stretch };
        poster.Cargar(item.Poster.Length == 0 ? "" : "ocio-w342-" + item.Poster, c => c.OcioImagenAsync("w342", item.Poster));

        // La carátula es 2:3: la altura se ajusta al ancho que le toque.
        var marco = new Grid();
        marco.Children.Add(poster);
        marco.SizeChanged += (s, ev) =>
        {
            var alto = ev.NewSize.Width * 1.5;
            if (ev.NewSize.Width > 0 && Math.Abs(poster.Height - alto) > 0.5) poster.Height = alto;
        };
        if (item.Valoracion is int v)
            marco.Children.Add(Insignia("★ " + v, HorizontalAlignment.Right, VerticalAlignment.Top));
        if (item.Estado != "viendo")
            marco.Children.Add(Insignia(OcioEstadoTexto.Leer(item.Estado)?.Titulo() ?? item.Estado, HorizontalAlignment.Left, VerticalAlignment.Bottom));

        var abrir = new Button
        {
            Content = marco,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            Background = Calma.Bg,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(12),
        };
        foreach (var k in new[] { "ButtonBackground", "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) abrir.Resources[k] = Calma.Bg;
        abrir.Click += (s, ev) => Lanzar(() => FichaAsync(item));

        var partes = new List<string>();
        if (item.Anio is int anio) partes.Add(anio.ToString());
        partes.Add(item.EsSerie ? "Serie" : "Peli");
        if (item.Progreso is { } progreso) partes.Add(progreso);

        var v1 = Ui.V(6, abrir, Ui.T(item.Titulo, 14, true, maxLineas: 1), Ui.T(string.Join(" · ", partes), 12, color: Calma.T2, maxLineas: 1));
        if (item.Estado == "viendo" && item.EsSerie)
        {
            var siguiente = Ui.Suave("＋ Capítulo", Tono.Acc, () => Lanzar(() => SiguienteCapituloAsync(item)));
            siguiente.IsEnabled = M.EsAdmin && !_ocupado;
            v1.Children.Add(siguiente);
        }
        return v1;
    }

    private static Border Insignia(string texto, HorizontalAlignment h, VerticalAlignment v) => new()
    {
        Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(180, 0, 0, 0)),
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(6, 2, 6, 3),
        Margin = new Thickness(6),
        HorizontalAlignment = h,
        VerticalAlignment = v,
        IsHitTestVisible = false,
        Child = new TextBlock { Text = texto, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = Calma.Blanco },
    };

    /// <summary>Un capítulo más (y pasa de temporada si se acaba la actual).</summary>
    private async Task SiguienteCapituloAsync(OcioItem item)
    {
        var s = item.Siguiente;
        await AccionAsync(c => c.OcioCambiarAsync(item.Id, new OcioCambios { Temporada = s.Temporada, Capitulo = s.Capitulo }));
    }

    // ---- Ficha ----

    private async Task FichaAsync(OcioItem item)
    {
        var poster = new ImagenRemotaFCO(item.EsSerie ? "📺" : "🎞", ancho: 110, alto: 165, radio: 10);
        poster.Cargar(item.Poster.Length == 0 ? "" : "ocio-w342-" + item.Poster, c => c.OcioImagenAsync("w342", item.Poster));

        var datos = new List<string> { item.EsSerie ? "Serie" : "Peli" };
        if (item.TituloOriginal.Length > 0 && item.TituloOriginal != item.Titulo) datos.Add(item.TituloOriginal);
        if (item.Anio is int a) datos.Add(a.ToString());
        if (item.EsSerie)
        {
            if (item.Temporadas is int t) datos.Add($"{t} temporada{(t == 1 ? "" : "s")}");
            if (item.Capitulos is int n) datos.Add($"{n} capítulos");
            if (item.Duracion is int d) datos.Add($"~{d} min/cap.");
        }
        else if (item.Duracion is int min) datos.Add($"{min} min");
        if (item.Emision.Length > 0) datos.Add(item.Emision);

        var info = Ui.V(6, Ui.T(item.Titulo, 16, true), Ui.T(string.Join(" · ", datos), 12, color: Calma.T2));
        if (item.NotaTmdb is double nt) info.Children.Add(Ui.T($"★ {FormatoFCO.Numero(nt, 1)} en TMDB", 12));
        if (item.Generos.Count > 0) info.Children.Add(Ui.T(string.Join(", ", item.Generos), 12, color: Calma.T2));
        if (item.Plataformas.Count > 0) info.Children.Add(Ui.T("Dónde verla: " + string.Join(", ", item.Plataformas), 12));

        var contenido = Ui.V(12, Ui.Fila(new[] { "Auto", "*" }, poster, info));
        if (item.Sinopsis.Length > 0) contenido.Children.Add(Ui.T(item.Sinopsis, 13, color: Calma.T2));
        else if (item.TmdbId is null) contenido.Children.Add(Ui.T("Añadida a mano, sin información de TMDB.", 13, color: Calma.T2));
        if (item.Empezada is not null || item.Terminada is not null)
        {
            var fechas = new List<string>();
            if (item.Empezada is { } em) fechas.Add("Empezada el " + FormatoFCO.FechaCorta(em));
            if (item.Terminada is { } te) fechas.Add("terminada el " + FormatoFCO.FechaCorta(te));
            contenido.Children.Add(Ui.T(string.Join(" · ", fechas), 12, color: Calma.T2));
        }

        var estado = PiezasFCO.Lista(OcioEstadoTexto.Todos.Select(e => e.Titulo()),
            Math.Max(0, Array.IndexOf(OcioEstadoTexto.Todos, OcioEstadoTexto.Leer(item.Estado) ?? OcioEstado.Pendiente)));
        estado.Header = "Estado";
        var notas = new List<string> { "—" };
        for (var i = 10; i >= 1; i--) notas.Add(i.ToString());
        var valoracion = PiezasFCO.Lista(notas, item.Valoracion is int vl && vl >= 1 && vl <= 10 ? 11 - vl : 0);
        valoracion.Header = "Tu nota";
        var temporada = Ui.Campo("Temporada", item.Temporada?.ToString() ?? "");
        var capitulo = Ui.Campo("Capítulo", item.Capitulo?.ToString() ?? "");
        var nota = Ui.Campo("Qué te pareció, quién te la recomendó…", item.Nota);
        nota.AcceptsReturn = true;
        nota.TextWrapping = TextWrapping.Wrap;
        nota.MinHeight = 70;

        contenido.Children.Add(estado);
        contenido.Children.Add(valoracion);
        if (item.EsSerie) contenido.Children.Add(Ui.Fila(new[] { "*", "*" }, temporada, capitulo));
        contenido.Children.Add(Ui.V(6, Ui.Seccion("Notas"), nota));

        var actualizar = false;
        var dialogo = new ContentDialog();
        if (item.TmdbId is not null)
        {
            var info2 = Ui.Boton("Actualizar información", () => { actualizar = true; dialogo.Hide(); });
            info2.IsEnabled = M.EsAdmin && !_ocupado;
            contenido.Children.Add(info2);
        }
        contenido.MinWidth = 440;
        dialogo.IsSecondaryButtonEnabled = M.EsAdmin;
        var desplazable = new ScrollViewer { Content = contenido, MaxHeight = 540, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        var r = await PiezasFCO.Dialogo(XamlRoot, item.Titulo, desplazable, "Guardar", secundario: "Quitar de la lista",
            primarioActivo: M.EsAdmin && !_ocupado, ya: dialogo);

        if (actualizar && r == ContentDialogResult.None)
        {
            await AccionAsync(c => c.OcioActualizarAsync(item.Id));
            return;
        }
        if (r == ContentDialogResult.Secondary)
        {
            if (M.EsAdmin && await PiezasFCO.Confirmar(XamlRoot, $"¿Quitar «{item.Titulo}» de la lista?", "Se borra de tu lista.", "Sí, quitar"))
                await AccionAsync(c => c.OcioQuitarAsync(item.Id));
            return;
        }
        if (r != ContentDialogResult.Primary) return;

        var nuevoEstado = OcioEstadoTexto.Todos[Math.Max(0, estado.SelectedIndex)].Clave();
        var cambios = new OcioCambios
        {
            Estado = nuevoEstado == item.Estado ? null : nuevoEstado,
            Valoracion = valoracion.SelectedIndex <= 0 ? null : 11 - valoracion.SelectedIndex,
            Nota = nota.Text,
        };
        if (item.EsSerie)
            cambios = cambios with
            {
                Temporada = int.TryParse(temporada.Text.Trim(), out var tt) ? tt : null,
                Capitulo = int.TryParse(capitulo.Text.Trim(), out var cc) ? cc : null,
            };
        await AccionAsync(c => c.OcioCambiarAsync(item.Id, cambios));
    }
}
