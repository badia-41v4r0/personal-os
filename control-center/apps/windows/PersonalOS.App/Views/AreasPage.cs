using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Los apartados de tu instancia. Cada uno abre su pantalla del panel dentro de la app, ya con la sesión puesta.</summary>
public sealed class AreasPage : PaginaBase
{
    private readonly StackPanel _cont = new() { Spacing = 10 };

    public AreasPage() => Content = Ui.Pagina(_cont, 760);

    protected override void AlMostrar()
    {
        M.InstanciaCambiada += Pintar;
        Pintar();
        if (M.Instancia is null) Lanzar(M.CargarInstanciaAsync);
    }

    protected override void AlOcultar() => M.InstanciaCambiada -= Pintar;

    private static string Icono(string ruta) => (ruta.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "") switch
    {
        "educacion" => "🎓",
        "entrenamiento" => "🏋",
        "salud" => "❤",
        "finanzas" => "€",
        "carrera" => "💼",
        "objetivos" => "🎯",
        "estilo-de-vida" => "🌿",
        "ocio" => "🎬",
        "compras" => "🛍",
        "conocimiento" => "📚",
        "proyectos" => "🔨",
        "ajustes" => "🖥",
        _ => "▦",
    };

    private void Pintar()
    {
        _cont.Children.Clear();
        _cont.Children.Add(Ui.T("Áreas", 28, true, serif: true));
        _cont.Children.Add(Ui.Seccion("Tus áreas"));
        var modulos = (M.Instancia?.Modulos ?? new()).Where(m => m.Activo && m.Nucleo != true && m.RutaPrincipal is not null).ToList();
        if (modulos.Count == 0)
            _cont.Children.Add(Ui.T(M.Instancia is null ? "Cargando…" : "No hay áreas activadas. Actívalas en el panel (Ajustes → Módulos).", 13, color: Calma.T2));
        foreach (var m in modulos) _cont.Children.Add(Fila(m.Nombre, m.Descripcion, Icono(m.RutaPrincipal!), m.RutaPrincipal!));

        _cont.Children.Add(Ui.Seccion("Panel completo"));
        _cont.Children.Add(Fila("Abrir el panel", "Todo el panel web de tu servidor", "🌐", "/"));
        _cont.Children.Add(Fila("Ajustes del panel", "Módulos, motor de IA, conexiones…", "⚙", "/ajustes/"));
    }

    private UIElement Fila(string titulo, string? detalle, string icono, string ruta)
    {
        var emoji = new Border
        {
            Width = 40, Height = 40, CornerRadius = new CornerRadius(12), Background = Calma.AccSoft,
            Child = new TextBlock { Text = icono, FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var info = Ui.V(2, Ui.T(titulo, 15, true));
        if (!string.IsNullOrEmpty(detalle)) info.Children.Add(Ui.T(detalle!, 12, color: Calma.T2, maxLineas: 2));
        var b = new Button
        {
            Content = Ui.Tarjeta(Ui.Fila(new[] { "Auto", "*", "Auto" }, emoji, info, Ui.T("›", 20, color: Calma.T3)), relleno: 12),
            Padding = new Thickness(0), Background = Calma.Bg, BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        b.Click += (_, _) => App.Ventana?.Abrir(AreasNativas.Crear(ruta, titulo));
        return b;
    }
}

/// <summary>Las áreas con pantalla nativa; el resto abre el panel dentro de la app.</summary>
public static class AreasNativas
{
    public static Page Crear(string ruta, string titulo)
    {
        var clave = (ruta.Split('?', '#')[0].Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "");
        return clave switch
        {
            "tareas" => new TareasPage(),
            "entrenamiento" => new EntrenamientoPage(),
            "salud" => new SaludPage(),
            "objetivos" => new ObjetivosPage(),
            "estilo-de-vida" => new EstiloDeVidaPage(),
            "finanzas" => new FinanzasPage(),
            "compras" => new ComprasPage(),
            "ocio" => new OcioPage(),
            "carrera" => new CarreraPage(),
            "educacion" => new EducacionPage(),
            "conocimiento" => new ConocimientoPage(),
            "proyectos" => new ProyectosPage(),
            _ => new PanelPage(new PanelArgs(ruta, titulo)),
        };
    }
}
