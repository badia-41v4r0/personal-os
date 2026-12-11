using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Entrenamiento: la sesión de hoy, la semana, el historial y el entreno en curso.
/// Lo complejo (progreso por ejercicio, recuperación, rutinas, coach) sigue en el panel, con enlaces directos.</summary>
public sealed class EntrenamientoPage : PaginaBase
{
    private GymResumen? _resumen;
    private List<GymEntrenoResumen> _entrenos = new();
    private string? _error;
    private bool _cargando;
    private bool _cargado;

    private readonly StackPanel _cont = new() { Spacing = 18 };

    public EntrenamientoPage() => Content = Ui.Pagina(_cont, 720);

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

    private int SemanaHechas => _resumen?.Semana?.Sesiones ?? 0;
    private int SemanaPrevistas => _resumen?.Semana?.Previstas ?? 0;

    // ---- Datos ----

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        _cargando = true;
        Pintar();
        try
        {
            var r = c.GymResumenAsync();
            var e = c.GymEntrenosAsync();
            _resumen = await r;
            _entrenos = await e;
            _error = null;
            _cargado = true;
        }
        catch (Exception ex) { _error = M.Mensaje(ex) ?? _error; }
        _cargando = false;
        Pintar();
    }

    // ---- Pantalla ----

    private void Pintar()
    {
        _cont.Children.Clear();
        var previstas = SemanaPrevistas;
        var partes = new[] { _resumen?.Rutina?.Nombre, previstas > 0 ? $"{previstas} sesiones por semana" : null }
            .Where(x => !string.IsNullOrEmpty(x));
        _cont.Children.Add(AreaBasica.Cabecera("Entrenamiento", string.Join(" · ", partes),
            Ui.Boton("Actualizar", () => Lanzar(CargarAsync))));

        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (_cargando && !_cargado) _cont.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28 });
        _cont.Children.Add(TarjetaDeHoy());
        if (_resumen is { } r) _cont.Children.Add(Semana(r));
        _cont.Children.Add(Historial());
        _cont.Children.Add(EnElPanel());
    }

    // ---- Hoy ----

    private static TextBlock Sobretitulo(string texto, Brush? color = null)
    {
        var t = Ui.T(texto.ToUpperInvariant(), 11, true, color ?? Calma.T2);
        t.CharacterSpacing = 100;
        return t;
    }

    private UIElement TarjetaDeHoy()
    {
        var pila = new StackPanel { Spacing = 6 };
        if (EntrenamientoBorrador.Actual is { } curso)
        {
            pila.Children.Add(Ui.Fila(new[] { "*", "Auto" }, Sobretitulo("En curso", Calma.Warn),
                Ui.T($"{curso.SeriesHechas} de {curso.SeriesTotales} series", 12.5, color: Calma.T2)));
            pila.Children.Add(Ui.T(curso.Sesion ?? "Entreno libre", 22, true, serif: true));
            pila.Children.Add(Ui.T($"Empezado {FormatoBasico.DiaRelativo(curso.Fecha).ToLowerInvariant()}. Sigue donde lo dejaste.", 13.5, color: Calma.T2));
            var b = Ui.Principal("Continuar entreno", AbrirEntreno);
            b.Margin = new Thickness(0, 8, 0, 0);
            pila.Children.Add(b);
        }
        else if (_resumen?.SesionDeHoy is { } s)
        {
            var hechas = SemanaHechas;
            var previstas = SemanaPrevistas;
            pila.Children.Add(Ui.Fila(new[] { "*", "Auto" }, Sobretitulo(EtiquetaDeSesion(s)),
                Ui.T(previstas > 0 ? $"sesión {Math.Min(hechas + 1, previstas)} de {previstas}" : "", 12.5, color: Calma.T2)));
            pila.Children.Add(Ui.T(s.Nombre, 22, true, serif: true));
            pila.Children.Add(Ui.T(ResumenEjercicios(s), 13.5, color: Calma.T2));
            if (previstas > 0) pila.Children.Add(Segmentos(hechas, previstas));
            var empezar = Ui.Principal(s.Hecha ? "Repetir" : "Empezar", () => { EntrenamientoBorrador.Empezar(s); AbrirEntreno(); });
            empezar.IsEnabled = M.EsAdmin;
            var ver = Ui.Boton("Ver rutina", () => App.Ventana?.Abrir(new EntrenamientoSesionPage(s)));
            var botones = Ui.H(8, empezar, ver);
            botones.Margin = new Thickness(0, 8, 0, 0);
            pila.Children.Add(botones);
            if (!M.EsAdmin)
                pila.Children.Add(Ui.T("Tu cuenta solo puede ver el entrenamiento. Para apuntar series hace falta una cuenta de administrador.", 12.5, color: Calma.T2));
        }
        else if (_cargado)
        {
            pila.Children.Add(Sobretitulo("Hoy"));
            pila.Children.Add(Ui.T("Sin sesión prevista", 22, true, serif: true));
            pila.Children.Add(Ui.T("No hay una próxima sesión en la rutina. Puedes apuntar un entreno libre.", 13.5, color: Calma.T2));
            var libre = Ui.Suave("Entreno libre", Tono.Acc, () => { EntrenamientoBorrador.Empezar(null); AbrirEntreno(); });
            libre.IsEnabled = M.EsAdmin;
            libre.HorizontalAlignment = HorizontalAlignment.Left;
            libre.Margin = new Thickness(0, 8, 0, 0);
            pila.Children.Add(libre);
        }
        else
        {
            pila.Children.Add(Ui.T("Cargando…", 13.5, color: Calma.T2));
        }
        return Ui.Tarjeta(pila, relleno: 18);
    }

    private static void AbrirEntreno() => App.Ventana?.Abrir(new EntrenoEnCursoPage());

    private static string EtiquetaDeSesion(GymSesionPlan s)
    {
        var dia = FormatoBasico.DiaRelativo(s.Fecha);
        if (s.Hecha) return $"Hecha · {dia}";
        return s.Estado == "recomendacion" || s.Id is null ? $"{dia} · recomendada" : $"{dia} · planificada";
    }

    private static string ResumenEjercicios(GymSesionPlan s)
    {
        var l = s.Lista;
        if (l.Count == 0) return "Sin ejercicios";
        var partes = new List<string>();
        for (var i = 0; i < Math.Min(2, l.Count); i++)
            partes.Add(i == 0 && l[i].SeriesTexto.Length > 0 ? $"{l[i].Nombre} {l[i].SeriesTexto}" : l[i].Nombre);
        if (l.Count > 2) partes.Add($"{l.Count - 2} más");
        return string.Join(" · ", partes);
    }

    private static UIElement Segmentos(int hechas, int total)
    {
        var g = new Grid { ColumnSpacing = 5, Margin = new Thickness(0, 8, 0, 0) };
        for (var i = 0; i < Math.Max(total, 1); i++)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var seg = new Border { Height = 7, CornerRadius = new CornerRadius(4), Background = i < hechas ? Calma.Acc : Calma.Fill };
            Grid.SetColumn(seg, i);
            g.Children.Add(seg);
        }
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(g, $"{hechas} de {total} sesiones esta semana");
        return g;
    }

    // ---- Semana ----

    private UIElement Semana(GymResumen r)
    {
        var semanas = r.Semanas ?? new();
        var maximo = Math.Max(semanas.Select(w => w.Volumen ?? 0).DefaultIfEmpty(0).Max(), 1);
        var pila = new StackPanel { Spacing = 12 };
        var cabecera = Ui.Fila(new[] { "*", "Auto" }, Ui.Seccion("Esta semana"),
            Ui.T(r.Semana?.Volumen is > 0 ? FormatoBasico.Kg(r.Semana!.Volumen) : "", 12.5, true, Calma.AccInk));
        pila.Children.Add(cabecera);

        if (semanas.Count > 0)
        {
            var barras = new Grid { ColumnSpacing = 7, Height = 112 };
            for (var i = 0; i < semanas.Count; i++)
            {
                barras.ColumnDefinitions.Add(new ColumnDefinition());
                var alto = Math.Max(8, (semanas[i].Volumen ?? 0) / maximo * 84);
                var col = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Spacing = 6 };
                col.Children.Add(new Border
                {
                    Height = alto, CornerRadius = new CornerRadius(7),
                    Background = i == semanas.Count - 1 ? Calma.Acc : Calma.Fill,
                });
                var etiqueta = Ui.T(EtiquetaSemana(semanas[i].Semana), 11, color: Calma.T2);
                etiqueta.HorizontalAlignment = HorizontalAlignment.Center;
                col.Children.Add(etiqueta);
                Grid.SetColumn(col, i);
                barras.Children.Add(col);
            }
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(barras,
                $"Volumen de las últimas {semanas.Count} semanas, la actual: {FormatoBasico.Kg(semanas[^1].Volumen)}");
            pila.Children.Add(barras);
        }

        var filas = new StackPanel { Spacing = 0 };
        filas.Children.Add(FilaProgreso("Sesiones esta semana", SemanaHechas, Math.Max(SemanaPrevistas, 1), $"{SemanaHechas}/{SemanaPrevistas}"));
        if (r.Consistencia?.Porcentaje is double p)
        {
            filas.Children.Add(Ui.Regla());
            filas.Children.Add(FilaProgreso("Constancia, últimas 4 semanas", p, 100, $"{(int)Math.Round(p, MidpointRounding.AwayFromZero)} %"));
        }
        pila.Children.Add(Ui.Tarjeta(filas, relleno: 12));
        return pila;
    }

    private static UIElement FilaProgreso(string titulo, double valor, double total, string texto)
    {
        var barra = AreaBasica.Barra(valor, total);
        barra.Width = 92;
        barra.VerticalAlignment = VerticalAlignment.Center;
        var t = Ui.T(texto, 12.5, color: Calma.T2);
        t.MinWidth = 40;
        t.TextAlignment = TextAlignment.Right;
        t.VerticalAlignment = VerticalAlignment.Center;
        var nombre = Ui.T(titulo, 14);
        nombre.VerticalAlignment = VerticalAlignment.Center;
        var fila = Ui.Fila(new[] { "*", "Auto", "Auto" }, nombre, barra, t);
        fila.MinHeight = 48;
        return fila;
    }

    private static string EtiquetaSemana(string clave) =>
        PODate.Dia(clave) is { } d ? "S" + ISOWeek.GetWeekOfYear(d.DateTime).ToString(CultureInfo.InvariantCulture) : "";

    // ---- Historial ----

    private UIElement Historial()
    {
        var pila = new StackPanel { Spacing = 4 };
        pila.Children.Add(Ui.Seccion("Historial reciente"));
        if (_entrenos.Count == 0 && _cargado)
            pila.Children.Add(Ui.T("Todavía no hay entrenos registrados.", 13.5, color: Calma.T2));
        foreach (var e in _entrenos.Take(8)) pila.Children.Add(FilaEntreno(e));
        pila.Children.Add(AreaBasica.EnPanel("Ver todo el historial", "/entrenamiento/?tab=history", "Historial"));
        return pila;
    }

    private static UIElement FilaEntreno(GymEntrenoResumen e)
    {
        var detalle = string.Join(" · ", new[]
        {
            FormatoBasico.FechaConDia(e.Fecha),
            e.Series is int s ? $"{s} series" : null,
            e.Volumen is double v ? FormatoBasico.Kg(v) : null,
        }.Where(x => !string.IsNullOrEmpty(x)));
        var contenido = Ui.Fila(new[] { "*", "Auto" },
            Ui.V(2, Ui.T(e.Nombre, 14.5, true), Ui.T(detalle, 12.5, color: Calma.T2)),
            Ui.T("›", 20, color: Calma.T3));
        var b = new Button
        {
            Content = contenido,
            Padding = new Thickness(4, 8, 4, 8),
            Background = Calma.Bg,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        foreach (var k in new[] { "ButtonBackground", "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) b.Resources[k] = Calma.Fill;
        b.Resources["ButtonBackground"] = Calma.Bg;
        b.Click += (sender, args) => App.Ventana?.Abrir(new EntrenamientoDetallePage(e.Id, e.Nombre));
        return b;
    }

    // ---- Lo que sigue en el panel ----

    private UIElement EnElPanel()
    {
        var pila = new StackPanel { Spacing = 4 };
        pila.Children.Add(Ui.Seccion("En el panel"));
        pila.Children.Add(AreaBasica.EnPanel("Progreso por ejercicio", "/entrenamiento/?tab=progress", "Progreso"));
        pila.Children.Add(AreaBasica.EnPanel("Recuperación", "/entrenamiento/?tab=recovery", "Recuperación"));
        pila.Children.Add(AreaBasica.EnPanel("Rutinas", "/entrenamiento/?tab=routines", "Rutinas"));
        var pendientes = _resumen?.DecisionesPendientes ?? 0;
        pila.Children.Add(AreaBasica.EnPanel(pendientes > 0 ? $"Coach · {pendientes} por revisar" : "Coach", "/entrenamiento/?tab=coach", "Coach"));
        pila.Children.Add(AreaBasica.EnPanel("Ver todo en el panel", "/entrenamiento/", "Entrenamiento"));
        return pila;
    }
}
