using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Educación: hoy, asignaturas, plan por semanas y repaso espaciado. Lo pesado (cruces con ofertas y salud,
/// archivos de la uni, simulacros y gestión de tarjetas) sigue en el panel. Marcar y escribir piden cuenta de administrador.</summary>
public sealed partial class EducacionPage : PaginaBase
{
    private EduResumen? _resumen;
    private EduHoy? _hoy;
    /// <summary>Las entregas de los próximos 45 días, con su estado fino.</summary>
    private List<EduEntrega> _entregas = new();
    private EduTemporizador? _cronometro;
    private List<EduCambioCanvas> _cambiosCanvas = new();
    private EduRepasoStats? _repaso;

    private string? _error;
    private bool _cargando;
    private bool _cargado;
    private bool _ocupado;
    /// <summary>Un mensaje de lo último que se hizo («Plan recalculado…»).</summary>
    private string? _aviso;
    private int _pestana;   // 0 hoy, 1 asignaturas, 2 plan, 3 repaso

    private readonly StackPanel _cont = new() { Spacing = 12 };
    private readonly DispatcherTimer _reloj = new() { Interval = TimeSpan.FromSeconds(1) };
    private TextBlock? _relojTb;

    public EducacionPage()
    {
        Content = Ui.Pagina(_cont, 820);
        _reloj.Tick += (s, e) => ActualizarReloj();
    }

    private bool Admin => M.EsAdmin && !_ocupado;

    protected override void AlMostrar()
    {
        M.ConexionCambiada += AlConectar;
        _reloj.Start();
        Lanzar(CargarAsync);
        if (_pestana == 2 && _semana.Count == 0) Lanzar(CargarSemanaAsync);
    }

    protected override void AlOcultar()
    {
        M.ConexionCambiada -= AlConectar;
        _reloj.Stop();
    }

    private void AlConectar()
    {
        if (M.Conectado) Lanzar(CargarAsync);
    }

    // ---- Carga ----

    private static async Task<(T? Valor, Exception? Error)> Intentar<T>(Func<Task<T>> f) where T : class
    {
        try { return (await f(), null); }
        catch (Exception e) { return (null, e); }
    }

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        Pintar();
        var r = Intentar(() => c.EduResumenAsync());
        var h = Intentar(() => c.EduHoyAsync());
        var p = Intentar(() => c.EduPlanAsync(null, 45));
        var t = Intentar(() => c.EduTemporizadorAsync());
        var s = Intentar(() => c.EduRepasoStatsAsync());
        await Task.WhenAll(r, h, p, t, s);

        string? primero = null;
        void Anota(Exception? ex)
        {
            if (primero is null && ex is not null && M.Mensaje(ex) is { } m) primero = m;
        }
        var rr = await r;
        var hr = await h;
        var pr = await p;
        var tr = await t;
        var sr = await s;
        if (rr.Valor is not null) _resumen = rr.Valor; else Anota(rr.Error);
        if (hr.Valor is not null) _hoy = hr.Valor; else Anota(hr.Error);
        if (pr.Valor is not null) _entregas = pr.Valor.Dias.SelectMany(d => d.Entregas ?? new()).ToList(); else Anota(pr.Error);
        if (tr.Valor is not null) _cronometro = tr.Valor.Activo ? tr.Valor : null; else Anota(tr.Error);
        if (sr.Valor is not null) _repaso = sr.Valor; else Anota(sr.Error);
        _error = primero;
        if (primero is null || _resumen is not null) _cargado = true;
        if ((_resumen?.CanvasNuevos ?? 0) > 0) await CargarCanvasAsync(c); else _cambiosCanvas = new();
        _cargando = false;
        Pintar();
    }

    private async Task CargarCanvasAsync(ApiClient c)
    {
        try
        {
            _cambiosCanvas = (await c.EduCambiosCanvasAsync()).Where(x => x.Visto != true).ToList();
        }
        catch (Exception e) { _ = M.Mensaje(e); }
    }

    /// <summary>Hace un cambio y recarga lo que se ve.</summary>
    private async Task EscribirAsync(Func<ApiClient, Task> accion)
    {
        if (M.Client is not { } c) return;
        _ocupado = true;
        try
        {
            await accion(c);
            _error = null;
            _aviso = null;
            await CargarAsync();
            if (_semana.Count > 0) await CargarSemanaAsync();
        }
        catch (Exception e)
        {
            if (M.Mensaje(e) is { } m) _error = m;
        }
        _ocupado = false;
        Pintar();
    }

    private Task MarcarAsync(string clave, bool hecho) => EscribirAsync(c => c.EduMarcarAsync(clave, hecho));

    /// <summary>Recalcula el plan desde hoy. Devuelve null si fue bien o el texto del error.</summary>
    private async Task<string?> ReprogramarAsync()
    {
        if (M.Client is not { } c) return "Sin conexión con el servidor.";
        _ocupado = true;
        try
        {
            var r = await c.EduReprogramarAsync();
            var avisos = r.Avisos ?? new();
            _aviso = avisos.Count == 0
                ? "Plan recalculado desde hoy con lo que has marcado."
                : "Plan recalculado con avisos: " + string.Join(" · ", avisos.Take(2));
            _error = null;
            await CargarAsync();
            await CargarSemanaAsync();
        }
        catch (Exception e)
        {
            _ocupado = false;
            return M.Mensaje(e) ?? "No se ha podido recalcular el plan.";
        }
        _ocupado = false;
        Pintar();
        return null;
    }

    // ---- Pantalla ----

    private static readonly string[] Pestanas = { "Hoy", "Asignaturas", "Plan", "Repaso" };

    private void Pintar()
    {
        _cont.Children.Clear();
        _relojTb = null;
        _cont.Children.Add(EduUi.Cabecera("Educación",
            "Tu plan, tus entregas y el repaso. Marcar aquí cuenta igual que en el Panel de Obsidian.", "← Áreas",
            Ui.Boton("Actualizar", () => Lanzar(CargarAsync))));
        _cont.Children.Add(Ui.Segmentos(Pestanas, _pestana, i =>
        {
            _pestana = i;
            Pintar();
            if (i == 2 && _semana.Count == 0) Lanzar(CargarSemanaAsync);
        }));
        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (!M.EsAdmin)
            _cont.Children.Add(EduUi.SoloLectura("Tu cuenta solo puede ver Educación. Para marcar o cambiar cosas hace falta una cuenta de administrador."));
        if (_cargando && !_cargado) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });

        switch (_pestana)
        {
            case 0: PestanaHoy(); break;
            case 1: PestanaAsignaturas(); break;
            case 2: PestanaPlan(); break;
            default: PestanaRepaso(); break;
        }
        EnElPanel();
    }

    private void EnElPanel()
    {
        _cont.Children.Add(Ui.Seccion("En el panel"));
        _cont.Children.Add(EnlacePanel("Cruces: ofertas, energía y coste", "/educacion/?tab=cruces", "Cruces"));
        _cont.Children.Add(EnlacePanel("Archivos de la uni", "/educacion/?tab=archivos", "Archivos"));
        _cont.Children.Add(EnlacePanel("Simulacros y gestión de tarjetas", "/educacion/?tab=repaso", "Repaso"));
    }

    private static UIElement EnlacePanel(string texto, string ruta, string titulo)
    {
        var fila = Ui.Fila(new[] { "*", "Auto" }, Ui.T(texto, 14, color: Calma.AccInk), Ui.T("›", 18, color: Calma.T3));
        fila.Margin = new Thickness(0, 8, 0, 8);
        return EduUi.Clicable(fila, () => App.Ventana?.Abrir(new PanelPage(new PanelArgs(ruta, titulo))));
    }

    // ---- Hoy ----

    private void PestanaHoy()
    {
        if (_cronometro is { } cr) _cont.Children.Add(TarjetaCronometro(cr));
        if (_cambiosCanvas.Count > 0) _cont.Children.Add(TarjetaCanvas());
        if (_resumen is { } r) _cont.Children.Add(ComoVas(r));
        PlanDeHoy();
        Entregas();
        Objetivos();
        Tareas();
        Acciones();
    }

    private int SegundosCronometro()
    {
        if (_cronometro is not { } c) return 0;
        if (PODate.Parse(c.Desde) is { } d) return Math.Max(0, (int)(DateTimeOffset.UtcNow - d).TotalSeconds);
        return c.Segundos ?? 0;
    }

    private void ActualizarReloj()
    {
        if (_relojTb is not null && _cronometro is not null) _relojTb.Text = EduFechas.Reloj(SegundosCronometro());
    }

    private UIElement TarjetaCronometro(EduTemporizador c)
    {
        _relojTb = Ui.T(EduFechas.Reloj(SegundosCronometro()), 22, true, serif: true);
        var info = Ui.V(2);
        if (!string.IsNullOrEmpty(c.Asignatura)) info.Children.Add(Ui.T(c.Asignatura!, 12, true, Calma.Info));
        info.Children.Add(Ui.T(string.IsNullOrEmpty(c.Label) ? "Sesión de estudio" : c.Label!, 14));
        var terminar = Ui.Suave("Terminar", Tono.Acc, () => Lanzar(() => EscribirAsync(x => x.EduPararTemporizadorAsync())));
        terminar.IsEnabled = Admin;
        _relojTb.VerticalAlignment = VerticalAlignment.Center;
        info.VerticalAlignment = VerticalAlignment.Center;
        return Ui.Tarjeta(Ui.Fila(new[] { "Auto", "*", "Auto" }, _relojTb, info, terminar), Calma.AccSoft, 14);
    }

    private UIElement TarjetaCanvas()
    {
        var caja = Ui.V(8, EduUi.Sobretitulo("Canvas ha cambiado", Calma.Warn));
        foreach (var x in _cambiosCanvas.Take(8)) caja.Children.Add(Ui.T(TextoCambio(x), 13));
        caja.Children.Add(Ui.T("Sale del calendario de Canvas en Google. Compruébalo en el aula antes de mover nada.", 12, color: Calma.T2));
        var vistos = Ui.Suave("Marcar vistos", Tono.Warn, () => Lanzar(() => EscribirAsync(x => x.EduCanvasVistosAsync())));
        vistos.IsEnabled = Admin;
        caja.Children.Add(vistos);
        return Ui.Tarjeta(caja, Calma.WarnSoft, 14);
    }

    private static string TextoCambio(EduCambioCanvas x)
    {
        var antes = EduFechas.Corta((x.Antes ?? "").Length >= 10 ? x.Antes![..10] : x.Antes ?? "");
        var ahora = EduFechas.Corta((x.Ahora ?? "").Length >= 10 ? x.Ahora![..10] : x.Ahora ?? "");
        return x.Tipo switch
        {
            "nuevo" => $"Nuevo: {x.Titulo} ({ahora})",
            "movido" => $"{x.Titulo}: {antes} → {ahora}",
            _ => $"Retirado: {x.Titulo} ({antes})",
        };
    }

    private UIElement ComoVas(EduResumen r)
    {
        var p = r.Progreso;
        var margen = p?.Margen ?? 0;
        var fin = EduFechas.Corta(p?.Fin);
        var texto = (p?.Estado ?? "") switch
        {
            "no_cabe" => $"Faltan {-margen} bloques de hueco: el plan no cabe hasta el {fin}.",
            "justo" => $"Te sobran solo {margen} bloques hasta el {fin}.",
            _ => $"Te sobran {margen} bloques hasta el {fin}.",
        };
        var cifras = Ui.Fila(new[] { "*", "*", "*" },
            EduUi.Cifra($"{p?.Hechos ?? 0}/{p?.PlanificadosHastaHoy ?? 0}", "hechos hasta hoy"),
            EduUi.Cifra($"{p?.Restantes ?? 0}", $"por hacer · caben {p?.Capacidad ?? 0}"),
            EduUi.Cifra(margen > 0 ? $"+{margen}" : $"{margen}", "margen"));
        var caja = Ui.V(10, EduUi.Sobretitulo("Cómo vas"), cifras,
            EduUi.Barra(Math.Min(p?.Hechos ?? 0, Math.Max(p?.PlanificadosHastaHoy ?? 0, 1)), Math.Max(p?.PlanificadosHastaHoy ?? 0, 1)));
        if (p is not null) caja.Children.Add(Ui.T(texto, 12, color: p.Estado == "no_cabe" ? Calma.Bad : Calma.T2));
        if (p?.Avisos is int avisos && avisos > 0)
            caja.Children.Add(Ui.T($"El planificador no encuentra hueco antes del límite para {avisos} tareas. «Reprogramar desde hoy» las recoloca y te lo detalla.", 12, color: Calma.T2));
        if (r.Tiempo is { } ti && ti.Sesiones is int sesiones && sesiones > 0 && ti.MediaMin is double media && ti.PlanMin is int plan)
            caja.Children.Add(Ui.T($"Tus {sesiones} sesiones cronometradas (30 días) duran de media {(int)Math.Round(media)} min frente a los {plan} que supone el plan.", 12, color: Calma.T2));
        return Ui.Tarjeta(caja, relleno: 14);
    }

    private void PlanDeHoy()
    {
        _cont.Children.Add(Ui.Seccion("Plan de hoy"));
        var bloques = _hoy?.BloquesHoy ?? new();
        if (bloques.Count == 0 && _cargado) _cont.Children.Add(Ui.T("Nada planificado hoy.", 13, color: Calma.T2));
        foreach (var b in bloques)
        {
            var bloque = b;
            UIElement? extra = null;
            if (_cronometro is null && bloque.Hecho != true)
            {
                var play = Ui.Suave("▶", Tono.Acc, () => Lanzar(() => EscribirAsync(x => x.EduIniciarTemporizadorAsync(bloque.Texto))));
                play.IsEnabled = Admin;
                ToolTipService.SetToolTip(play, $"Empezar el cronómetro de «{bloque.Texto}»");
                extra = play;
            }
            _cont.Children.Add(EduUi.FilaMarca(bloque.Texto, bloque.Hecho == true, Admin,
                v => Lanzar(() => MarcarAsync(bloque.Clave, v)), extra: extra));
        }
    }

    private void Entregas()
    {
        _cont.Children.Add(Ui.Seccion("Entregas"));
        var atrasadas = (_hoy?.Entregas ?? new()).Where(x => x.Atrasada == true && x.Hecho != true).ToList();
        foreach (var x in atrasadas)
        {
            var entrega = x;
            var detalle = string.Join(" ", new[] { EduFechas.Corta(entrega.Fecha), entrega.Hora }.Where(s => !string.IsNullOrEmpty(s)));
            _cont.Children.Add(EduUi.FilaMarca(entrega.Texto, false, Admin, v => Lanzar(() => MarcarAsync(entrega.Clave, true)),
                detalle, "Sin marcar"));
        }
        var proximas = _entregas.Where(x => x.Hecha != true && (x.Dias ?? 0) <= 14).ToList();
        if (proximas.Count == 0 && atrasadas.Count == 0 && _cargado)
            _cont.Children.Add(Ui.T("Sin entregas en los próximos 14 días.", 13, color: Calma.T2));
        foreach (var x in proximas)
        {
            var entrega = x;
            var cuando = string.Join(" · ", new[] { EduFechas.Corta(entrega.Fecha), entrega.Hora, EduFechas.CuentaAtras(entrega.Dias) }
                .Where(s => !string.IsNullOrEmpty(s)));
            var linea = Ui.H(6);
            if (!string.IsNullOrEmpty(entrega.Asig)) linea.Children.Add(Ui.Pastilla(entrega.Asig!, Tono.Info));
            linea.Children.Add(Ui.T(EduFechas.SinAsignatura(entrega.Texto), 14));
            var info = Ui.V(3, linea, Ui.T(cuando, 12, color: (entrega.Dias ?? 9) <= 2 ? Calma.Bad : Calma.T2));
            _cont.Children.Add(Ui.Tarjeta(Ui.Fila(new[] { "*", "Auto" }, info, MenuEstado(entrega)), relleno: 10));
        }
    }

    private UIElement MenuEstado(EduEntrega x)
    {
        var actual = x.Estado ?? "sin_empezar";
        var menu = new MenuFlyout();
        foreach (var (clave, titulo) in EduEstados.Todos)
        {
            var k = clave;
            var item = new MenuFlyoutItem { Text = (k == actual ? "✓  " : "      ") + titulo };
            item.Click += (s, e) => Lanzar(() => EscribirAsync(c => c.EduEstadoEntregaAsync(x.Clave, k)));
            menu.Items.Add(item);
        }
        var boton = Ui.Boton(EduEstados.Titulo(x.Estado) + " ▾", () => { });
        boton.Flyout = menu;
        boton.IsEnabled = Admin;
        boton.VerticalAlignment = VerticalAlignment.Center;
        return boton;
    }

    private void Objetivos()
    {
        _cont.Children.Add(Ui.Seccion("Objetivos de la semana"));
        var lista = _hoy?.ObjetivosSemana ?? new();
        if (lista.Count == 0 && _cargado) _cont.Children.Add(Ui.T("Sin objetivos esta semana.", 13, color: Calma.T2));
        foreach (var o in lista)
        {
            var objetivo = o;
            _cont.Children.Add(EduUi.FilaMarca(objetivo.Texto, objetivo.Hecho == true, Admin, v => Lanzar(() => MarcarAsync(objetivo.Clave, v))));
        }
    }

    private void Tareas()
    {
        _cont.Children.Add(Ui.Seccion("Tareas de la uni"));
        var lista = _hoy?.Tareas ?? new();
        if (lista.Count == 0 && _cargado) _cont.Children.Add(Ui.T("Ninguna pendiente.", 13, color: Calma.T2));
        foreach (var t in lista)
        {
            var tarea = t;
            var atrasada = tarea.Atrasada == true;
            _cont.Children.Add(EduUi.FilaMarca(tarea.Texto, false, Admin,
                v => Lanzar(() => EscribirAsync(c => c.MarcarTareaAsync(tarea.Texto, true))),
                tarea.Fecha is not null && !atrasada ? EduFechas.Corta(tarea.Fecha) : null,
                atrasada ? "Atrasada" : null));
        }
    }

    private void Acciones()
    {
        var reprogramar = Ui.Boton("✨  Reprogramar desde hoy", () => Lanzar(ConfirmarReprogramarAsync));
        reprogramar.IsEnabled = Admin;
        reprogramar.HorizontalAlignment = HorizontalAlignment.Left;
        _cont.Children.Add(reprogramar);
        if (_aviso is { } a) _cont.Children.Add(Ui.T(a, 13, color: Calma.T2));
    }

    private async Task ConfirmarReprogramarAsync()
    {
        await EduUi.Formulario(XamlRoot, "¿Recalcular el plan desde hoy?",
            Ui.T("Reescribe el «Plan diario» de las notas semanales con lo que has marcado.", 14),
            "Sí, recalcular", ReprogramarAsync, puedeGuardar: M.EsAdmin);
    }

    // ---- Asignaturas ----

    private static Brush ColorSemaforo(string? s) => s switch
    {
        "rojo" => Calma.Bad,
        "ambar" => Calma.Warn,
        _ => Calma.Acc,
    };

    private static string NombreSemaforo(string? s) => s switch
    {
        "rojo" => "Atención",
        "ambar" => "Entrega cerca",
        _ => "Al día",
    };

    private void PestanaAsignaturas()
    {
        var lista = _resumen?.Asignaturas ?? new();
        if (lista.Count == 0 && _cargado)
            _cont.Children.Add(Ui.Vacio("Sin asignaturas", "Cuando el plan tenga asignaturas, aparecerán aquí."));
        foreach (var a in lista) _cont.Children.Add(Ficha(a));
    }

    private UIElement Ficha(EduAsignatura a)
    {
        var punto = new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 8, Height = 8, Fill = ColorSemaforo(a.Semaforo), VerticalAlignment = VerticalAlignment.Center };
        var semaforo = Ui.H(5, punto, Ui.T(NombreSemaforo(a.Semaforo), 12, color: Calma.T2));
        semaforo.VerticalAlignment = VerticalAlignment.Center;
        var cab = Ui.Fila(new[] { "Auto", "*", "Auto" }, Ui.Pastilla(a.Codigo, Tono.Info), Ui.T(a.Nombre, 16, true), semaforo);
        var caja = Ui.V(10, cab);

        if (!string.IsNullOrEmpty(a.Formula))
        {
            var minimos = a.Minimos ?? "";
            caja.Children.Add(Ui.T(a.Formula + (minimos.Length == 0 || minimos == "—" ? "" : $" · mínimos: {minimos}"), 12, color: Calma.T2));
        }
        var nota = string.IsNullOrEmpty(a.NotaActual) ? "—" : a.NotaActual!;
        caja.Children.Add(Ui.Fila(new[] { "*", "*", "*" },
            EduUi.Cifra(nota, "nota actual", 18),
            EduUi.Cifra($"{a.Pendientes ?? 0}", (a.Atrasadas ?? 0) > 0 ? $"{a.Atrasadas} sin marcar" : "entregas", 18),
            EduUi.Cifra($"{a.TarjetasHoy ?? 0}", "repaso hoy", 18)));
        if (!string.IsNullOrEmpty(a.Estado)) caja.Children.Add(Ui.T(a.Estado!, 14));

        if (a.Siguiente is { } s)
        {
            var cuando = string.Join(" · ", new[] { EduFechas.Corta(s.Fecha), s.Hora, EduFechas.CuentaAtras(s.Dias) }.Where(x => !string.IsNullOrEmpty(x)));
            var sig = Ui.V(2, EduUi.Sobretitulo("Siguiente"), Ui.T(EduFechas.SinAsignatura(s.Texto), 14),
                Ui.T(cuando, 12, color: (s.Dias ?? 9) <= 3 ? Calma.Bad : Calma.T2));
            caja.Children.Add(Ui.Tarjeta(sig, Calma.Fill, 12));
        }

        var pasados = a.BloquesPasados ?? 0;
        caja.Children.Add(Ui.Fila(new[] { "*", "Auto" }, Ui.T("Bloques hechos", 12, color: Calma.T2),
            Ui.T($"{a.BloquesHechos ?? 0}/{pasados} · quedan {a.BloquesFuturos ?? 0}", 12, color: Calma.T2)));
        caja.Children.Add(EduUi.Barra(Math.Min(a.BloquesHechos ?? 0, Math.Max(pasados, 1)), Math.Max(pasados, 1)));
        caja.Children.Add(EduUi.VerEnPanel($"Archivos de {a.Codigo}", $"/educacion/?tab=archivos&ruta={Uri.EscapeDataString(a.Codigo)}", $"Archivos de {a.Codigo}"));
        return Ui.Tarjeta(caja, relleno: 16);
    }
}
