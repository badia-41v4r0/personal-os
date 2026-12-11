using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>«La portada»: lo importante del día en una página, con el estilo de periódico del diseño aprobado.</summary>
public sealed class InicioPage : PaginaBase
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    private readonly StackPanel _cont = new() { Spacing = 20 };
    private HomeResponse? _home;
    private string? _error;
    private bool _cargando;

    public InicioPage()
    {
        Background = Calma.Paper;
        Content = Ui.Pagina(_cont, 820);
    }

    protected override void AlMostrar()
    {
        M.ConexionCambiada += AlConectar;
        M.ContadoresCambiados += Pintar;
        Lanzar(CargarAsync);
    }

    protected override void AlOcultar()
    {
        M.ConexionCambiada -= AlConectar;
        M.ContadoresCambiados -= Pintar;
    }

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
            _home = await c.HomeAsync();
            _error = null;
        }
        catch (Exception e) { _error = M.Mensaje(e) ?? _error; }
        _cargando = false;
        Pintar();
    }

    private void Pintar()
    {
        _cont.Children.Clear();
        _cont.Children.Add(Cabecera());
        if (_error is { } e) _cont.Children.Add(Ui.Aviso(e, () => Lanzar(CargarAsync)));
        if (_home is { } h) Portada(h);
        else if (_cargando) _cont.Children.Add(Ui.T("Preparando tu portada…", 14, color: Calma.T2));
    }

    // ---- Cabecera ----

    private UIElement Cabecera()
    {
        var ahora = DateTime.Now;
        var fecha = ahora.ToString("ddd d MMM", Es).ToUpper(Es);
        var edicion = ahora.Hour < 15 ? "Edición de la mañana" : ahora.Hour < 20 ? "Edición de la tarde" : "Edición de la noche";
        var inicial = M.NombreUsuario.Length > 0 ? M.NombreUsuario[..1].ToUpper(Es) : "";

        var nombre = Ui.T(M.NombreAsistente, 34, true, serif: true, cursiva: true);
        nombre.TextAlignment = TextAlignment.Center;
        var circulo = new Border
        {
            Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Calma.Ink,
            HorizontalAlignment = HorizontalAlignment.Right,
            Child = new TextBlock
            {
                Text = inicial, Foreground = Calma.Paper, FontWeight = FontWeights.Bold, FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        var cima = Ui.Fila(new[] { "*", "Auto", "*" }, Ui.T(fecha, 12, true, Calma.T2), nombre, circulo);
        return Ui.V(6, cima, Ui.Regla(Calma.Ink, 2), Ui.T($"{edicion} · {ahora:H:mm}", 12, color: Calma.T2), Ui.Regla(Calma.Line2));
    }

    // ---- Portada ----

    private static string Cuando(int dias) => dias <= 0 ? "hoy" : dias == 1 ? "mañana" : $"en {dias} días";

    private void Portada(HomeResponse h)
    {
        var foco = h.Foco ?? new List<string>();
        var principal = foco.Count switch
        {
            0 => "Hoy no tienes nada urgente",
            1 => $"Hoy toca {foco[0]}",
            _ => $"Hoy toca {foco[0]} y {foco[1]}",
        };
        string? acento = null;
        if (h.Estudios?.Proxima is { } p && p["texto"]?.StringValue is { } texto && p["fecha"]?.StringValue is { } f
            && PODate.Dia(f) is { } d)
        {
            var dias = (d.LocalDateTime.Date - DateTime.Today).Days;
            if (dias is >= 0 and <= 7) acento = $"· {texto} {Cuando(dias)}";
        }

        string bajada;
        var n = h.Tareas?.Pendientes ?? 0;
        var atras = h.Tareas?.Atrasadas ?? 0;
        if (h.Insights?.FirstOrDefault() is { Texto: { Length: > 0 } t } ins) bajada = $"{ins.Titulo}. {t}";
        else if (n == 0) bajada = "Sin tareas pendientes.";
        else bajada = $"Tienes {n} {(n == 1 ? "tarea pendiente" : "tareas pendientes")}" + (atras > 0 ? $", {atras} atrasada{(atras == 1 ? "" : "s")}." : ".");

        var titular = new TextBlock
        {
            FontFamily = Ui.Serif, FontSize = 32, FontWeight = FontWeights.SemiBold, Foreground = Calma.Ink,
            TextWrapping = TextWrapping.Wrap,
        };
        titular.Inlines.Add(new Run { Text = principal });
        if (acento is not null)
            titular.Inlines.Add(new Run { Text = " " + acento, Foreground = Calma.Red, FontStyle = Windows.UI.Text.FontStyle.Italic });

        _cont.Children.Add(Ui.V(10,
            Ui.T("PORTADA", 12, true, Calma.Red),
            titular,
            Ui.T(bajada, 18, color: Calma.T2, serif: true, cursiva: true),
            Ui.T($"Por {M.NombreAsistente}", 12, color: Calma.T2)));

        // Cifras
        var cifras = new List<(string, string)>();
        if (h.Gym is { Sesiones: int s, Planificadas: int pl and > 0 }) cifras.Add(($"{s}/{pl}", "entrenos esta semana"));
        if (h.Finanzas?.Ahorro?.DoubleValue is double ah) cifras.Add(($"{Math.Round(ah)} €", "ahorrados este mes"));
        if (h.Estudios?.EntregasSemana is int en) cifras.Add(($"{en}", en == 1 ? "entrega esta semana" : "entregas esta semana"));
        if (h.Carrera?.OfertasNuevas is int o and > 0) cifras.Add(($"{o}", o == 1 ? "oferta nueva" : "ofertas nuevas"));
        if (cifras.Count < 2 && h.Tareas?.Pendientes is int tp) cifras.Add(($"{tp}", "tareas pendientes"));
        if (cifras.Count > 0)
        {
            var fila = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 36, Padding = new Thickness(0, 12, 0, 12) };
            foreach (var (valor, etiqueta) in cifras.Take(4))
                fila.Children.Add(Ui.V(2, Ui.T(valor, 28, true, serif: true), Ui.T(etiqueta, 11, color: Calma.T2)));
            _cont.Children.Add(Ui.V(0, Ui.Regla(Calma.Ink), fila, Ui.Regla(Calma.Line2)));
        }

        if (M.PorDecidir > 0) _cont.Children.Add(Pendientes(M.PorDecidir));
        _cont.Children.Add(Programacion(h.Agenda ?? new(), h.AgendaError));

        if (h.Insights is { Count: > 0 } insights)
        {
            _cont.Children.Add(Ui.Seccion("Lo que merece una mirada"));
            foreach (var i in insights.Take(5)) _cont.Children.Add(InsightTarjeta(i));
        }

        if (h.Tareas is { Pendientes: > 0 } tareas)
        {
            var linea = Ui.V(2, Ui.T($"{tareas.Pendientes} {(tareas.Pendientes == 1 ? "tarea pendiente" : "tareas pendientes")}", 16, true));
            if ((tareas.Atrasadas ?? 0) > 0) linea.Children.Add(Ui.T($"{tareas.Atrasadas} atrasadas", 13, color: Calma.Bad));
            var tarjeta = new Button
            {
                Content = Ui.Tarjeta(linea), Padding = new Thickness(0), Background = Calma.Bg, BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            tarjeta.Click += (_, _) => M.Abrir(new DeepLinkTarget.Agenda());
            _cont.Children.Add(tarjeta);
        }
    }

    private UIElement Pendientes(int n)
    {
        var texto = Ui.V(2,
            Ui.T(n == 1 ? "1 decisión espera tu firma" : $"{n} decisiones esperan tu firma", 16, true, serif: true),
            Ui.T("Jarvis no hará nada de esto sin tu OK.", 12, color: Calma.T2));
        var leer = Ui.Boton("Leer", () => M.Abrir(new DeepLinkTarget.Bandeja()), Calma.Red, Calma.Blanco);
        return new Border
        {
            Background = Calma.RedSoft, BorderBrush = Calma.Red, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4), Padding = new Thickness(14),
            Child = Ui.Fila(new[] { "*", "Auto" }, texto, leer),
        };
    }

    private UIElement Programacion(List<ItemAgenda> items, string? error)
    {
        var s = Ui.V(8);
        var cab = Ui.Fila(new[] { "*", "Auto" }, Ui.Seccion("Programación del día"),
            Ui.Boton("Agenda", () => M.Abrir(new DeepLinkTarget.Agenda()), Calma.Bg, Calma.Red));
        s.Children.Add(cab);
        s.Children.Add(Ui.Regla(Calma.Ink));
        if (items.Count == 0) s.Children.Add(Ui.T(error ?? "Hoy no tienes nada en la agenda.", 13, color: Calma.T2));
        foreach (var it in items)
        {
            var (etq, tono) = it.Tipo switch
            {
                "estudio" => ("Uni", Tono.Info),
                "evento" => ("Calendar", Tono.Neutro),
                _ => (CultureInfo.CurrentCulture.TextInfo.ToTitleCase(it.Tipo ?? ""), Tono.Neutro),
            };
            var hora = Ui.T(it.Hora ?? "Hoy", 16, color: it.Hora is null ? Calma.T3 : Calma.Ink, serif: true);
            var info = Ui.V(2, Ui.T(it.Titulo, 15, true));
            if (it.Fin is { } fin) info.Children.Add(Ui.T($"hasta {fin}", 12, color: Calma.T2));
            s.Children.Add(Ui.Fila(new[] { "56", "*", "Auto" }, hora, info, Ui.Pastilla(etq, tono)));
            s.Children.Add(Ui.Regla());
        }
        return s;
    }

    private UIElement InsightTarjeta(Insight i)
    {
        var tono = i.Tipo switch { "aviso" => Tono.Warn, "bien" => Tono.Acc, "siguiente" => Tono.Info, _ => Tono.Neutro };
        var s = Ui.V(6, Ui.Pastilla(i.Fuente ?? "Jarvis", tono), Ui.T(i.Titulo, 16, true));
        if (i.Texto is { } t) s.Children.Add(Ui.T(t, 13, color: Calma.T2));
        var b = new Button
        {
            Content = Ui.Tarjeta(s), Padding = new Thickness(0), Background = Calma.Bg, BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        b.Click += (_, _) => { if (i.Url is { } u) M.AbrirRuta(u); };
        return b;
    }
}
