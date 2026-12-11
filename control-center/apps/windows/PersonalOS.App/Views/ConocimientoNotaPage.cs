using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Una nota de la vault: se lee con su formato, se ve quién enlaza a ella y, con cuenta de administrador, se edita.</summary>
public sealed class ConocimientoNotaPage : PaginaBase
{
    private readonly string _ruta;
    private ConocimientoArchivo? _archivo;
    private List<ConocimientoRef> _enlazan = new();
    private string? _error;
    private string? _errorEnlaces;
    private string? _conflicto;
    private string? _avisoEnlace;
    private bool _editando;
    private string _borrador = "";
    private bool _guardando;
    private bool _cargando;
    private Button? _botonGuardar;

    private readonly StackPanel _cont = new() { Spacing = 10 };

    public ConocimientoNotaPage(string ruta)
    {
        _ruta = ruta;
        Content = Ui.Pagina(_cont, 820);
    }

    private string Titulo
    {
        get
        {
            var nombre = _ruta.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? _ruta;
            return nombre.EndsWith(".md", StringComparison.Ordinal) ? nombre[..^3] : nombre;
        }
    }

    private bool HayCambios => _editando && _archivo is not null && _borrador != _archivo.Content;

    protected override void AlMostrar() => Lanzar(CargarAsync);

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        _conflicto = null;
        _avisoEnlace = null;
        Pintar();
        try
        {
            var a = await c.ConocimientoArchivoAsync(_ruta);
            _archivo = a;
            _borrador = a.Content;
            _editando = false;
            _error = null;
        }
        catch (Exception e)
        {
            _archivo = null;
            if (M.Mensaje(e) is { } m) _error = m;
            _cargando = false;
            Pintar();
            return;
        }
        try
        {
            _enlazan = await c.ConocimientoEnlazanAsync(_ruta);
            _errorEnlaces = null;
        }
        catch (Exception e)
        {
            _enlazan = new();
            if (M.Mensaje(e) is { } m) _errorEnlaces = m;
        }
        _cargando = false;
        Pintar();
    }

    private async Task GuardarAsync()
    {
        if (M.Client is not { } c || _archivo is not { } a) return;
        _guardando = true;
        _conflicto = null;
        ActualizarGuardar();
        try
        {
            var r = await c.ConocimientoGuardarAsync(a.Path, _borrador, a.Sha);
            _archivo = a with { Content = _borrador, Sha = r.Sha, Mtime = r.Mtime };
            _editando = false;
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) _conflicto = m;
        }
        _guardando = false;
        Pintar();
    }

    private void CancelarEdicion()
    {
        _editando = false;
        _borrador = _archivo?.Content ?? "";
        _conflicto = null;
        Pintar();
    }

    private void ActualizarGuardar()
    {
        if (_botonGuardar is not null) _botonGuardar.IsEnabled = !_guardando && HayCambios && M.EsAdmin;
    }

    /// <summary>Abre la nota a la que apunta un [[enlace]], o avisa de que no existe.</summary>
    private async Task AbrirEnlaceAsync(string nombre, string desde)
    {
        if (M.Client is not { } c) return;
        try
        {
            var r = await c.ConocimientoResolverAsync(nombre, desde);
            _avisoEnlace = null;
            App.Ventana?.Abrir(new ConocimientoNotaPage(r));
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) _avisoEnlace = $"No existe la nota «{nombre}» ({m})";
            Pintar();
        }
    }

    // ---- Pantalla ----

    private void Pintar()
    {
        _cont.Children.Clear();
        _botonGuardar = null;

        var acciones = new List<UIElement>();
        if (_archivo is { Editable: true })
        {
            if (_editando)
            {
                acciones.Add(Ui.Boton("Cancelar", CancelarEdicion));
                _botonGuardar = Ui.Principal("Guardar", () => Lanzar(GuardarAsync));
                acciones.Add(_botonGuardar);
                ActualizarGuardar();
            }
            else
            {
                var editar = Ui.Boton("Editar", () =>
                {
                    _editando = true;
                    _borrador = _archivo?.Content ?? "";
                    Pintar();
                });
                editar.IsEnabled = M.EsAdmin;
                acciones.Add(editar);
            }
        }
        _cont.Children.Add(EduUi.Cabecera(Titulo, null, "← Atrás", acciones.ToArray()));

        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (_cargando && _archivo is null) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });
        if (_archivo is { } a) Contenido(a);
    }

    private void Contenido(ConocimientoArchivo a)
    {
        var cab = Ui.V(2, Ui.T(a.Path, 12, color: Calma.T3));
        ((TextBlock)cab.Children[0]).FontFamily = new FontFamily("Consolas");
        if (a.Mtime is { } t) cab.Children.Add(Ui.T($"Modificada {EduFechas.HaceUnix(t)}", 12, color: Calma.T3));
        _cont.Children.Add(cab);

        if (!a.Editable) _cont.Children.Add(Ui.T("🔒  Solo lectura", 13, true, Calma.T2));
        else if (!M.EsAdmin) _cont.Children.Add(EduUi.SoloLectura("Para editar notas hace falta una cuenta de administrador."));
        if (!string.IsNullOrEmpty(a.Note))
            _cont.Children.Add(Ui.T((a.Editable ? "⚠  " : "ⓘ  ") + a.Note, 13, color: a.Editable ? Calma.Warn : Calma.T2));

        if (_conflicto is { } c)
        {
            _cont.Children.Add(Ui.Aviso(c));
            _cont.Children.Add(Ui.Suave("Recargar (perderás tus cambios)", Tono.Bad, () => Lanzar(CargarAsync)));
        }

        if (_editando) Editor();
        else Lectura(a);
        Enlazan();
    }

    private void Editor()
    {
        var editor = new TextBox
        {
            Text = _borrador,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            IsSpellCheckEnabled = false,
            MinHeight = 360,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 13,
            Background = Calma.Fill,
            BorderBrush = Calma.Line2,
            CornerRadius = new CornerRadius(10),
        };
        editor.TextChanged += (s, e) =>
        {
            _borrador = editor.Text;
            ActualizarGuardar();
        };
        _cont.Children.Add(editor);
    }

    private void Lectura(ConocimientoArchivo a)
    {
        var (meta, cuerpo) = ConocimientoTexto.SepararCabecera(a.Content);
        if (meta.Count > 0)
        {
            var caja = Ui.V(4);
            foreach (var (k, v) in meta)
                caja.Children.Add(Ui.Fila(new[] { "120", "*" }, Ui.T(k, 12, color: Calma.T2), Ui.T(v, 12)));
            _cont.Children.Add(Ui.Tarjeta(caja, Calma.Fill, 12));
        }

        if (!a.Path.EndsWith(".md", StringComparison.Ordinal))
        {
            var mono = Ui.T(a.Content, 13, seleccionable: true);
            mono.FontFamily = new FontFamily("Consolas");
            _cont.Children.Add(Ui.Tarjeta(mono, Calma.Fill, 12));
            return;
        }

        foreach (var b in ConocimientoTexto.Bloques(cuerpo)) _cont.Children.Add(Bloque(b));

        var destinos = ConocimientoTexto.Enlaces(cuerpo);
        if (destinos.Count == 0) return;
        _cont.Children.Add(Ui.Seccion("Enlaces de la nota"));
        if (_avisoEnlace is { } aviso) _cont.Children.Add(Ui.T(aviso, 13, color: Calma.Bad));
        foreach (var d in destinos)
        {
            var destino = d;
            var b = new HyperlinkButton { Content = "🔗  " + destino, Padding = new Thickness(0, 6, 0, 6) };
            b.Click += (s, e) => Lanzar(() => AbrirEnlaceAsync(destino, a.Path));
            _cont.Children.Add(b);
        }
    }

    private static UIElement Bloque(ConocimientoBloque b)
    {
        switch (b.Tipo)
        {
            case ConocimientoBloqueTipo.Titulo:
            {
                var t = Ui.T(b.Texto, b.Nivel == 1 ? 22 : (b.Nivel == 2 ? 18 : 16), true, seleccionable: true);
                t.Margin = new Thickness(0, b.Nivel <= 2 ? 8 : 2, 0, 0);
                return t;
            }
            case ConocimientoBloqueTipo.Vineta:
            {
                var fila = Ui.Fila(new[] { "14", "*" }, Ui.T("•", 14, color: Calma.T2), Ui.Rico(b.Texto));
                fila.Margin = new Thickness(b.Nivel * 16, 0, 0, 0);
                return fila;
            }
            case ConocimientoBloqueTipo.Tarea:
            {
                var t = Ui.Rico(b.Texto, 14, b.Hecha ? Calma.T2 : Calma.Ink);
                if (b.Hecha) t.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
                return Ui.Fila(new[] { "22", "*" }, Ui.T(b.Hecha ? "☑" : "☐", 14, color: b.Hecha ? Calma.Acc : Calma.T3), t);
            }
            case ConocimientoBloqueTipo.Cita:
            {
                var t = Ui.Rico(b.Texto, 14, Calma.T2);
                t.FontStyle = Windows.UI.Text.FontStyle.Italic;
                return new Border
                {
                    Child = t,
                    BorderBrush = Calma.Line2,
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    Padding = new Thickness(12, 0, 0, 0),
                };
            }
            case ConocimientoBloqueTipo.Codigo:
            {
                var t = Ui.T(b.Texto, 13, seleccionable: true);
                t.FontFamily = new FontFamily("Consolas");
                t.TextWrapping = TextWrapping.NoWrap;
                var scroll = new ScrollViewer
                {
                    Content = t,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    HorizontalScrollMode = ScrollMode.Auto,
                    VerticalScrollMode = ScrollMode.Disabled,
                };
                return Ui.Tarjeta(scroll, Calma.Fill, 10);
            }
            case ConocimientoBloqueTipo.Regla:
                return Ui.Regla();
            default:
                return Ui.Rico(b.Texto);
        }
    }

    private void Enlazan()
    {
        if (_archivo is null || _editando) return;
        _cont.Children.Add(Ui.Seccion("Enlazan aquí"));
        if (_errorEnlaces is { } e) _cont.Children.Add(Ui.T(e, 13, color: Calma.Bad));
        else if (_enlazan.Count == 0) _cont.Children.Add(Ui.T("Ninguna nota", 13, color: Calma.T2));
        foreach (var r in _enlazan)
        {
            var ruta = r.Path;
            var fila = Ui.Fila(new[] { "*", "Auto" }, Ui.T(r.Name, 14, maxLineas: 1), Ui.T("›", 18, color: Calma.T3));
            fila.Margin = new Thickness(0, 8, 0, 8);
            _cont.Children.Add(EduUi.Clicable(fila, () => App.Ventana?.Abrir(new ConocimientoNotaPage(ruta))));
        }
    }
}
