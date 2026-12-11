using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Compras: lo que quieres comprar, en carpetas. Se ven las fotos; subir una foto nueva se hace en el panel.
/// Escribir pide cuenta de administrador.</summary>
public sealed class ComprasPage : PaginaBase
{
    private static readonly string[] Estados = { "pendiente", "comprado", "descartado" };
    private static readonly string[] Iconos = { "🛍️", "👕", "👟", "🏋️", "🎯", "🪖", "🛋️", "🪴", "💻", "🎧", "📚", "🎁", "🧴", "🚲" };
    private static readonly string[] Colores = { "", "rojo", "naranja", "ambar", "verde", "azul", "violeta", "rosa" };
    private static readonly string[] NombresColor = { "Sin color", "Rojo", "Naranja", "Ámbar", "Verde", "Azul", "Violeta", "Rosa" };

    private List<ComprasCarpeta> _carpetas = new();
    private List<ComprasCosa> _cosas = new();
    private string? _error;
    private string? _errorAccion;
    private bool _cargando;
    private bool _cargado;
    private bool _ocupado;

    private int? _elegida;
    private string _estado = "pendiente";
    private ComprasOrden _orden = ComprasOrden.Prioridad;
    private bool _conSubcarpetas = true;
    private ComprasCosa? _comprada;

    private readonly StackPanel _cont = new() { Spacing = 14 };

    public ComprasPage() => Content = Ui.Pagina(_cont, 760);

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

    // ---- Datos ----

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        Pintar();
        try
        {
            var d = await c.ComprasDatosAsync();
            _carpetas = d.Carpetas;
            _cosas = d.Cosas;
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

    private ComprasCarpeta? Carpeta(int? id) => id is int i ? _carpetas.FirstOrDefault(c => c.Id == i) : null;

    /// <summary>Si la carpeta elegida desaparece (borrada o movida), se vuelve a «Todo».</summary>
    private ComprasCarpeta? Actual => Carpeta(_elegida);

    private List<ComprasCosa> EnCarpeta()
    {
        if (Actual is not { } a) return _cosas;
        if (_conSubcarpetas)
        {
            var ids = ComprasLista.IdsDentro(_carpetas, a.Id);
            return _cosas.Where(c => ids.Contains(c.CarpetaId)).ToList();
        }
        return _cosas.Where(c => c.CarpetaId == a.Id).ToList();
    }

    private static string TituloDeEstado(string e) => e switch { "comprado" => "Comprado", "descartado" => "Descartado", _ => "Pendiente" };

    private static string EtiquetaDeCarpeta(ComprasCarpeta c) =>
        string.Concat(Enumerable.Repeat("– ", c.Nivel)) + (c.Icono.Length == 0 ? "" : c.Icono + " ") + c.Nombre;

    // ---- Pantalla ----

    private void Pintar()
    {
        _cont.Children.Clear();
        var anadir = Ui.Principal("+ Añadir", () => Lanzar(() => CosaAsync(null)));
        anadir.IsEnabled = M.EsAdmin && _carpetas.Count > 0;
        _cont.Children.Add(PiezasFCO.Cabecera("Compras", Ui.Boton("Actualizar", () => Lanzar(CargarAsync)), anadir));
        if (!M.EsAdmin) _cont.Children.Add(PiezasFCO.SoloLectura("las compras"));
        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (_errorAccion is { } ea) _cont.Children.Add(Ui.Aviso(ea));
        if (_cargando && !_cargado) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });

        if (_carpetas.Count == 0 && _cargado)
        {
            _cont.Children.Add(Ui.Tarjeta(Ui.Vacio("Aún no hay carpetas",
                "Crea una carpeta para empezar: Ropa, Muebles, una afición… Dentro puedes hacer subcarpetas.")));
            var primera = Ui.Principal("Crear la primera carpeta", () => Lanzar(() => CarpetaAsync(null, null)));
            primera.IsEnabled = M.EsAdmin;
            _cont.Children.Add(primera);
        }

        if (_carpetas.Count > 0)
        {
            var enCarpeta = EnCarpeta();
            _cont.Children.Add(SelectorDeCarpeta());
            _cont.Children.Add(Resumen(enCarpeta));
            if (_comprada is { } c) _cont.Children.Add(AvisoDeCompra(c));
            _cont.Children.Add(Filtros(enCarpeta));

            var visibles = ComprasLista.Ordenar(enCarpeta, _estado, _orden);
            if (visibles.Count == 0)
            {
                var vacio = Ui.T(_estado == "pendiente" ? "Nada pendiente aquí. Pulsa «+ Añadir» para apuntar algo."
                    : _estado == "comprado" ? "Aún no has comprado nada de aquí." : "Nada descartado.", 13, color: Calma.T2);
                vacio.HorizontalAlignment = HorizontalAlignment.Center;
                vacio.Margin = new Thickness(0, 24, 0, 24);
                _cont.Children.Add(vacio);
            }
            else
            {
                var lista = Ui.V(0);
                for (var i = 0; i < visibles.Count; i++)
                {
                    lista.Children.Add(FilaCosa(visibles[i]));
                    if (i < visibles.Count - 1) lista.Children.Add(Ui.Regla());
                }
                _cont.Children.Add(Ui.Tarjeta(lista, relleno: 8));
            }
        }

        _cont.Children.Add(Ui.Boton("Subir fotos y ordenar a mano en el panel",
            () => App.Ventana?.Abrir(new PanelPage(new PanelArgs("/compras/", "Compras"))), Calma.AccSoft, Calma.AccInk));
    }

    private UIElement SelectorDeCarpeta()
    {
        var textos = new List<string> { "📁 Todo" };
        textos.AddRange(_carpetas.Select(EtiquetaDeCarpeta));
        var indice = _elegida is int id ? _carpetas.FindIndex(c => c.Id == id) + 1 : 0;
        if (indice < 0) indice = 0;
        var lista = PiezasFCO.Lista(textos, indice, i =>
        {
            var nueva = i == 0 ? (int?)null : _carpetas[i - 1].Id;
            if (nueva == _elegida) return;
            _elegida = nueva;
            Pintar();
        });
        lista.HorizontalAlignment = HorizontalAlignment.Stretch;

        var menu = new MenuFlyout();
        var nuevaCarpeta = new MenuFlyoutItem { Text = "Nueva carpeta" };
        nuevaCarpeta.Click += (s, ev) => Lanzar(() => CarpetaAsync(null, null));
        menu.Items.Add(nuevaCarpeta);
        if (Actual is { } a)
        {
            var sub = new MenuFlyoutItem { Text = $"Nueva subcarpeta de «{a.Nombre}»" };
            sub.Click += (s, ev) => Lanzar(() => CarpetaAsync(null, a.Id));
            menu.Items.Add(sub);
            var editar = new MenuFlyoutItem { Text = $"Editar «{a.Nombre}»" };
            editar.Click += (s, ev) => Lanzar(() => CarpetaAsync(a, null));
            menu.Items.Add(editar);
        }
        var boton = new DropDownButton { Content = "Carpetas", Flyout = menu, IsEnabled = M.EsAdmin };
        return Ui.Fila(new[] { "*", "Auto" }, lista, boton);
    }

    private UIElement Resumen(List<ComprasCosa> enCarpeta)
    {
        var pendientes = enCarpeta.Where(c => c.Estado == "pendiente").ToList();
        var total = Actual?.TotalPendiente ?? ComprasLista.TotalGlobal(_carpetas);
        var n = Actual?.Pendientes ?? pendientes.Count;
        var sinPrecio = Actual?.SinPrecio ?? pendientes.Count(c => c.Total is null);
        var cifra = ComprasFormato.Totales(total);
        var detalle = $"pendiente en {n} cosa{(n == 1 ? "" : "s")}"
            + (sinPrecio > 0 ? $" · {sinPrecio} sin precio (el total se queda corto)" : "");
        return Ui.Tarjeta(Ui.V(4,
            Ui.T(cifra.Length == 0 ? ComprasFormato.Dinero(0) : cifra, 22, true, serif: true),
            Ui.T(detalle, 12, color: Calma.T2)));
    }

    private UIElement AvisoDeCompra(ComprasCosa c)
    {
        var texto = Ui.T($"✓  «{c.Nombre}» pasa a Comprado.", 13);
        texto.VerticalAlignment = VerticalAlignment.Center;
        var pagado = Ui.Boton("Poner lo que pagué", () => { _comprada = null; Lanzar(() => CosaAsync(c)); }, Calma.AccSoft, Calma.AccInk);
        var cerrar = Ui.Boton("✕", () => { _comprada = null; Pintar(); }, Calma.AccSoft, Calma.T2);
        return new Microsoft.UI.Xaml.Controls.Border
        {
            Background = Calma.AccSoft,
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(12, 6, 6, 6),
            Child = Ui.Fila(new[] { "*", "Auto", "Auto" }, texto, pagado, cerrar),
        };
    }

    private UIElement Filtros(List<ComprasCosa> enCarpeta)
    {
        var chips = Ui.H(8);
        foreach (var clave in Estados)
        {
            var k = clave;
            var n = enCarpeta.Count(c => c.Estado == k);
            chips.Children.Add(PiezasFCO.Chip($"{TituloDeEstado(k)} {n}", _estado == k, () => { _estado = k; Pintar(); }));
        }

        var derecha = Ui.H(10);
        if (Actual is { Subcarpetas: > 0 })
        {
            var sub = new ToggleSwitch { Header = "Con subcarpetas", IsOn = _conSubcarpetas };
            sub.Toggled += (s, ev) => { _conSubcarpetas = sub.IsOn; Pintar(); };
            derecha.Children.Add(sub);
        }
        var ordenes = Enum.GetValues<ComprasOrden>();
        var orden = PiezasFCO.Lista(ordenes.Select(o => o.Titulo()), Array.IndexOf(ordenes, _orden), i =>
        {
            if (ordenes[i] == _orden) return;
            _orden = ordenes[i];
            Pintar();
        });
        derecha.Children.Add(orden);
        return Ui.V(10, chips, derecha);
    }

    // ---- Fila ----

    private UIElement FilaCosa(ComprasCosa cosa)
    {
        var pendiente = cosa.Estado == "pendiente";
        var precio = cosa.Estado == "comprado" && cosa.Pagado is { } pg ? ComprasFormato.Dinero(pg, cosa.Moneda)
            : cosa.Total is { } t ? ComprasFormato.Dinero(t, cosa.Moneda) : "Sin precio";

        var detalle = new List<string>();
        if (cosa.Variante.Length > 0) detalle.Add(cosa.Variante);
        if (cosa.Cantidad > 1) detalle.Add("×" + cosa.Cantidad);
        if (cosa.Tienda.Length > 0) detalle.Add(cosa.Tienda);

        var foto = new ImagenRemotaFCO("🛍", llenar: false, ancho: 56, alto: 56, radio: 10);
        foto.Background = Calma.Blanco;
        foto.Cargar(cosa.Imagen.Length == 0 ? "" : "compras-" + cosa.Imagen, c => c.ComprasImagenAsync(cosa.Imagen));

        var info = Ui.V(3, Ui.T(cosa.Nombre, 14, true, pendiente ? Calma.Ink : Calma.T2, maxLineas: 2));
        if (detalle.Count > 0) info.Children.Add(Ui.T(string.Join(" · ", detalle), 12, color: Calma.T2, maxLineas: 1));
        if (cosa.CarpetaId != Actual?.Id && Carpeta(cosa.CarpetaId) is { } carpeta)
            info.Children.Add(Ui.T(string.Join(" / ", carpeta.Ruta), 11, color: Calma.T3, maxLineas: 1));
        var linea = Ui.H(8, Ui.T(precio, 13, color: cosa.Total is null && cosa.Pagado is null ? Calma.T2 : Calma.Ink));
        if (cosa.Prioridad == "alta" && pendiente) linea.Children.Add(Ui.Pastilla("La quiero ya", Tono.Bad));
        if (cosa.Prioridad == "baja" && pendiente) linea.Children.Add(Ui.Pastilla("Algún día"));
        info.Children.Add(linea);

        var abrir = new Button
        {
            Content = Ui.Fila(new[] { "Auto", "*" }, foto, info),
            Background = Calma.Surface,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        foreach (var k in new[] { "ButtonBackground", "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) abrir.Resources[k] = Calma.Surface;
        abrir.Click += (s, ev) => Lanzar(() => CosaAsync(cosa));

        var acciones = Ui.H(4);
        if (cosa.Enlace.Length > 0 && Uri.TryCreate(cosa.Enlace, UriKind.Absolute, out var url) && (url.Scheme == "https" || url.Scheme == "http"))
            acciones.Children.Add(new HyperlinkButton { Content = "↗ Tienda", NavigateUri = url });
        var estado = Ui.Suave(pendiente ? "✓ Comprada" : "↩ Pendiente", Tono.Acc, () => Lanzar(() => CambiarEstadoAsync(cosa, pendiente ? "comprado" : "pendiente")));
        estado.IsEnabled = M.EsAdmin && !_ocupado;
        acciones.Children.Add(estado);
        acciones.VerticalAlignment = VerticalAlignment.Center;

        return Ui.Fila(new[] { "*", "Auto" }, abrir, acciones);
    }

    private async Task CambiarEstadoAsync(ComprasCosa cosa, string nuevo)
    {
        var ok = await AccionAsync(c => c.ComprasCambiarEstadoAsync(cosa.Id, nuevo));
        if (ok) { _comprada = nuevo == "comprado" ? cosa : null; Pintar(); }
    }

    // ---- Formulario de una cosa ----

    /// <summary>Añadir una cosa (<paramref name="cosa"/> null) o ver y editar una que ya está.</summary>
    private async Task CosaAsync(ComprasCosa? cosa)
    {
        if (_carpetas.Count == 0) return;
        var enlace = Ui.Campo("https://…", cosa?.Enlace ?? "");
        var leer = Ui.Suave("Rellenar desde el enlace", Tono.Acc, () => { });
        var aviso = Ui.T("", 12, color: Calma.T2);
        var nombre = Ui.Campo("Qué es", cosa?.Nombre ?? "");
        var inicial = cosa?.CarpetaId ?? Actual?.Id ?? _carpetas[0].Id;
        var carpeta = PiezasFCO.Lista(_carpetas.Select(EtiquetaDeCarpeta), Math.Max(0, _carpetas.FindIndex(c => c.Id == inicial)));
        var imagen = cosa?.Imagen ?? "";
        var panelImagen = Ui.H(12);
        var precio = Ui.Campo("Precio (unidad)", cosa?.Precio is { } p ? FormatoFCO.Numero(p, 2) : "");
        var moneda = Ui.Campo("Moneda", cosa?.Moneda ?? "EUR");
        moneda.Width = 80;
        var cantidad = new NumberBox
        {
            Header = "Cantidad", Minimum = 1, Maximum = 999, Value = cosa?.Cantidad ?? 1,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        };
        var prioridades = new[] { "alta", "normal", "baja" };
        var prioridad = PiezasFCO.Lista(new[] { "La quiero ya", "Normal", "Algún día" },
            Math.Max(0, Array.IndexOf(prioridades, cosa?.Prioridad ?? "normal")));
        var variante = Ui.Campo("Talla, color o modelo", cosa?.Variante ?? "");
        var tienda = Ui.Campo("Tienda", cosa?.Tienda ?? "");
        var nota = Ui.Campo("Para qué, alternativas, esperar a rebajas…", cosa?.Nota ?? "");
        nota.AcceptsReturn = true;
        nota.TextWrapping = TextWrapping.Wrap;
        nota.MinHeight = 70;

        var estado = PiezasFCO.Lista(Estados.Select(TituloDeEstado), Math.Max(0, Array.IndexOf(Estados, cosa?.Estado ?? "pendiente")));
        var pagado = Ui.Campo("Pagado (total)", cosa?.Pagado is { } pg ? FormatoFCO.Numero(pg, 2) : "");
        var fecha = new CalendarDatePicker
        {
            Header = "Comprado el",
            Language = "es-ES",
            Date = (cosa?.CompradoEl is { } ce ? PODate.Dia(ce) : null) ?? DateTimeOffset.Now,
        };
        var datosCompra = Ui.V(8, pagado, fecha);
        void MostrarCompra() => datosCompra.Visibility = estado.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        estado.SelectionChanged += (s, ev) => MostrarCompra();
        MostrarCompra();

        var dialogo = new ContentDialog();
        void Validar() =>
            dialogo.IsPrimaryButtonEnabled = M.EsAdmin && nombre.Text.Trim().Length > 0;
        nombre.TextChanged += (s, ev) => Validar();

        void PintarImagen()
        {
            panelImagen.Children.Clear();
            if (imagen.Length == 0) return;
            var nombreImg = imagen;
            var mini = new ImagenRemotaFCO("🛍", llenar: false, ancho: 72, alto: 72, radio: 10) { Background = Calma.Blanco };
            mini.Cargar("compras-" + nombreImg, c => c.ComprasImagenAsync(nombreImg));
            panelImagen.Children.Add(mini);
            var quitar = Ui.Suave("Quitar foto", Tono.Bad, () => { imagen = ""; PintarImagen(); });
            quitar.VerticalAlignment = VerticalAlignment.Center;
            panelImagen.Children.Add(quitar);
        }
        PintarImagen();

        var leyendo = false;
        leer.IsEnabled = M.EsAdmin;
        leer.Click += async (s, ev) =>
        {
            var url = enlace.Text.Trim();
            if (leyendo || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase) || M.Client is not { } cliente) return;
            leyendo = true;
            leer.IsEnabled = false;
            aviso.Text = "Leyendo…";
            aviso.Foreground = Calma.T2;
            try
            {
                var d = await cliente.ComprasLeerEnlaceAsync(url);
                if (nombre.Text.Length == 0) nombre.Text = d.Nombre;
                if (tienda.Text.Length == 0) tienda.Text = d.Tienda;
                if (d.Imagen.Length > 0) { imagen = d.Imagen; PintarImagen(); }
                if (precio.Text.Length == 0 && d.Precio is { } pr)
                {
                    precio.Text = FormatoFCO.Numero(pr, 2);
                    if (d.Moneda.Length > 0) moneda.Text = d.Moneda;
                }
                var falta = new List<string>();
                if (d.Nombre.Length == 0) falta.Add("el nombre");
                if (d.Precio is null) falta.Add("el precio");
                if (d.Imagen.Length == 0) falta.Add("la imagen");
                aviso.Text = falta.Count > 0 ? $"La tienda no da {string.Join(", ", falta)}: ponlo a mano." : "";
            }
            catch (Exception ex)
            {
                if (M.Mensaje(ex) is { } m) { aviso.Text = m; aviso.Foreground = Calma.Bad; }
                else aviso.Text = "";
            }
            leyendo = false;
            leer.IsEnabled = M.EsAdmin;
        };

        var contenido = Ui.V(10,
            Ui.Seccion("Enlace"), enlace, leer, aviso,
            Ui.Seccion("La cosa"), nombre, carpeta, panelImagen,
            Ui.Seccion("Precio"),
            Ui.Fila(new[] { "*", "Auto" }, precio, moneda),
            cantidad, prioridad, variante, tienda);
        if (cosa is not null) contenido.Children.Add(Ui.V(8, Ui.Seccion("Estado"), estado, datosCompra));
        contenido.Children.Add(Ui.V(6, Ui.Seccion("Notas"), nota));
        contenido.MinWidth = 440;
        var desplazable = new ScrollViewer { Content = contenido, MaxHeight = 520, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        dialogo.IsSecondaryButtonEnabled = M.EsAdmin;
        var r = await PiezasFCO.Dialogo(XamlRoot, cosa is null ? "Añadir a la lista" : "Cosa", desplazable, "Guardar",
            secundario: cosa is null ? null : "Borrar", primarioActivo: M.EsAdmin && nombre.Text.Trim().Length > 0, ya: dialogo);
        if (r == ContentDialogResult.Secondary && cosa is not null)
        {
            if (!M.EsAdmin) return;
            if (await PiezasFCO.Confirmar(XamlRoot, "¿Borrar esta cosa?", $"«{cosa.Nombre}» se borra de la lista.", "Sí, borrar"))
                await AccionAsync(c => c.ComprasBorrarCosaAsync(cosa.Id));
            return;
        }
        if (r != ContentDialogResult.Primary) return;

        var mon = moneda.Text.Trim().ToUpperInvariant();
        var carpetaId = _carpetas[Math.Max(0, carpeta.SelectedIndex)].Id;
        var form = new ComprasCosaForm
        {
            CarpetaId = carpetaId,
            Nombre = nombre.Text.Trim(),
            Enlace = enlace.Text.Trim(),
            Tienda = tienda.Text.Trim(),
            Precio = FormatoFCO.LeerNumero(precio.Text),
            Moneda = mon.Length == 3 ? mon : "EUR",
            Cantidad = (int)Math.Clamp(double.IsNaN(cantidad.Value) ? 1 : cantidad.Value, 1, 999),
            Variante = variante.Text.Trim(),
            Prioridad = prioridades[Math.Max(0, prioridad.SelectedIndex)],
            Nota = nota.Text,
            Imagen = imagen,
        };
        if (cosa is not null)
        {
            var est = Estados[Math.Max(0, estado.SelectedIndex)];
            form = form with { Estado = est };
            if (est == "comprado")
                form = form with
                {
                    Pagado = FormatoFCO.LeerNumero(pagado.Text),
                    CompradoEl = PODate.ClaveDia(fecha.Date ?? DateTimeOffset.Now),
                };
        }
        await AccionAsync(c => cosa is null ? c.ComprasNuevaCosaAsync(form) : c.ComprasEditarCosaAsync(cosa.Id, form));
    }

    // ---- Formulario de una carpeta ----

    /// <summary>Crear una carpeta (<paramref name="carpeta"/> null, con un padre opcional) o editar una que ya está.</summary>
    private async Task CarpetaAsync(ComprasCarpeta? carpeta, int? padreInicial)
    {
        var nombre = Ui.Campo("Ropa, Airsoft, Muebles…", carpeta?.Nombre ?? "");
        var destinos = ComprasLista.Destinos(_carpetas, carpeta?.Id);
        var padreActual = carpeta is not null ? carpeta.PadreId : padreInicial;
        var textosPadre = new List<string> { "Arriba del todo" };
        textosPadre.AddRange(destinos.Select(EtiquetaDeCarpeta));
        var indicePadre = padreActual is int pid ? destinos.FindIndex(c => c.Id == pid) + 1 : 0;
        var padre = PiezasFCO.Lista(textosPadre, Math.Max(0, indicePadre));

        var icono = carpeta?.Icono ?? "";
        var filaIconos = Ui.H(6);
        void PintarIconos()
        {
            filaIconos.Children.Clear();
            filaIconos.Children.Add(PiezasFCO.Chip("📁", icono.Length == 0, () => { icono = ""; PintarIconos(); }));
            foreach (var i in Iconos)
            {
                var ic = i;
                filaIconos.Children.Add(PiezasFCO.Chip(ic, icono == ic, () => { icono = ic; PintarIconos(); }));
            }
        }
        PintarIconos();
        var iconos = new ScrollViewer
        {
            Content = filaIconos,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Auto,
        };
        var color = PiezasFCO.Lista(NombresColor, Math.Max(0, Array.IndexOf(Colores, carpeta?.Color ?? "")));

        var dialogo = new ContentDialog();
        void Validar() => dialogo.IsPrimaryButtonEnabled = M.EsAdmin && nombre.Text.Trim().Length > 0;
        nombre.TextChanged += (s, ev) => Validar();

        var contenido = Ui.V(10, nombre, padre, Ui.Seccion("Icono"), iconos, color);
        contenido.MinWidth = 420;
        dialogo.IsSecondaryButtonEnabled = M.EsAdmin;
        var r = await PiezasFCO.Dialogo(XamlRoot, carpeta?.Nombre ?? "Nueva carpeta", contenido, "Guardar",
            secundario: carpeta is null ? null : "Borrar carpeta…", primarioActivo: M.EsAdmin && nombre.Text.Trim().Length > 0, ya: dialogo);

        if (r == ContentDialogResult.Secondary && carpeta is not null)
        {
            if (M.EsAdmin) await BorrarCarpetaAsync(carpeta);
            return;
        }
        if (r != ContentDialogResult.Primary) return;

        var padreId = padre.SelectedIndex <= 0 ? (int?)null : destinos[padre.SelectedIndex - 1].Id;
        var colorElegido = Colores[Math.Max(0, color.SelectedIndex)];
        var limpio = nombre.Text.Trim();
        var icon = icono;
        await AccionAsync(c => carpeta is { } existente
            ? c.ComprasEditarCarpetaAsync(existente.Id, limpio, padreId, icon, colorElegido)
            : c.ComprasNuevaCarpetaAsync(limpio, padreId, icon, colorElegido));
    }

    private async Task BorrarCarpetaAsync(ComprasCarpeta carpeta)
    {
        var conContenido = carpeta.Cosas > 0 || carpeta.Subcarpetas > 0;
        if (!conContenido)
        {
            if (await PiezasFCO.Confirmar(XamlRoot, "¿Borrar la carpeta?", $"«{carpeta.Nombre}» está vacía.", "Sí, borrar la carpeta")
                && await AccionAsync(c => c.ComprasBorrarCarpetaAsync(carpeta.Id)))
                if (_elegida == carpeta.Id) { _elegida = null; Pintar(); }
            return;
        }

        var destinos = ComprasLista.Destinos(_carpetas, carpeta.Id);
        var textos = new List<string> { "Elige una carpeta" };
        textos.AddRange(destinos.Select(EtiquetaDeCarpeta));
        var destino = PiezasFCO.Lista(textos, 0);
        var dialogo = new ContentDialog();
        destino.SelectionChanged += (s, ev) => dialogo.IsPrimaryButtonEnabled = destino.SelectedIndex > 0;
        var contenido = Ui.V(10,
            Ui.T($"Tiene {carpeta.Cosas} cosa{(carpeta.Cosas == 1 ? "" : "s")} y {carpeta.Subcarpetas} subcarpeta{(carpeta.Subcarpetas == 1 ? "" : "s")}. ¿Qué hago con ellas?", 14),
            destino);
        var r = await PiezasFCO.Dialogo(XamlRoot, "Borrar «" + carpeta.Nombre + "»", contenido, "Mover y borrar la carpeta",
            secundario: "Borrar todo lo que tiene", primarioActivo: false, ya: dialogo);

        if (r == ContentDialogResult.Primary && destino.SelectedIndex > 0)
        {
            var moverA = destinos[destino.SelectedIndex - 1].Id;
            if (await AccionAsync(c => c.ComprasBorrarCarpetaAsync(carpeta.Id, moverA)) && _elegida == carpeta.Id) { _elegida = null; Pintar(); }
        }
        else if (r == ContentDialogResult.Secondary)
        {
            if (await PiezasFCO.Confirmar(XamlRoot, "¿Borrar la carpeta con todo lo que tiene?", "No se puede deshacer.", "Sí, borrarlo todo")
                && await AccionAsync(c => c.ComprasBorrarCarpetaAsync(carpeta.Id, borrarTodo: true)) && _elegida == carpeta.Id)
            {
                _elegida = null;
                Pintar();
            }
        }
    }
}
