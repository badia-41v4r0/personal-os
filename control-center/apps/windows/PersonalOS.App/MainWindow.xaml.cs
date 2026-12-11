using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PersonalOS.Core;

namespace PersonalOS.App;

public sealed partial class MainWindow : Window
{
    /// <summary>Etiqueta del menú → página. Para añadir una página (p. ej. «Servidor») basta una línea aquí y su entrada en el XAML.</summary>
    private static readonly Dictionary<string, Func<Page>> Paginas = new()
    {
        ["inicio"] = () => new Views.InicioPage(),
        ["jarvis"] = () => new Views.JarvisPage(),
        ["bandeja"] = () => new Views.BandejaPage(),
        ["agenda"] = () => new Views.AgendaPage(),
        ["areas"] = () => new Views.AreasPage(),
        ["servidor"] = () => new Views.ServidorPage(),
        ["ajustes"] = () => new Views.AjustesPage(),
    };

    private bool _hayShell;
    private readonly Stack<object?> _atras = new();

    /// <summary>Muestra una pantalla; con <paramref name="apilar"/> se puede volver a la anterior con <see cref="Atras"/>.</summary>
    private void Mostrar(Page pagina, bool apilar)
    {
        if (apilar) _atras.Push(Contenido.Content);
        else _atras.Clear();
        Contenido.Content = pagina;
    }

    /// <summary>Abre una pantalla encima de la actual (p. ej. un área del panel).</summary>
    public void Abrir(Page pagina) => Mostrar(pagina, true);

    /// <summary>Cambia lo que se ve en la pantalla de conectar (p. ej. para enseñar la del servidor propio y volver).</summary>
    public void CambiarMarcoConectar(Page pagina) => MarcoConectar.Content = pagina;

    public void Atras()
    {
        if (_atras.Count > 0) Contenido.Content = _atras.Pop();
    }

    public MainWindow()
    {
        InitializeComponent();
        Title = "Personal OS";
        SystemBackdrop = new MicaBackdrop();
        try
        {
            AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "PersonalOS.ico"));
            AppWindow.Resize(new Windows.Graphics.SizeInt32(1200, 800));
        }
        catch { /* el icono o el tamaño no son esenciales */ }

        var m = App.Model;
        m.SesionCambiada += AlCambiarSesion;
        m.ContadoresCambiados += ActualizarInsignia;
        m.Navegar += Navegar;
        Closed += (_, _) =>
        {
            m.SesionCambiada -= AlCambiarSesion;
            m.ContadoresCambiados -= ActualizarInsignia;
            m.Navegar -= Navegar;
            m.Detener();
            Notifier.Cerrar();
        };
        AlCambiarSesion();
    }

    private void AlCambiarSesion()
    {
        if (App.Model.Sesion is null)
        {
            _hayShell = false;
            Nav.Visibility = Visibility.Collapsed;
            MarcoConectar.Visibility = Visibility.Visible;
            MarcoConectar.Content = new Views.ConectarPage();
            Contenido.Content = null;
            _atras.Clear();
        }
        else
        {
            MarcoConectar.Visibility = Visibility.Collapsed;
            MarcoConectar.Content = null;
            Nav.Visibility = Visibility.Visible;
            if (!_hayShell)
            {
                _hayShell = true;
                Seleccionar("inicio");
            }
        }
        ActualizarInsignia();
    }

    private void ActualizarInsignia()
    {
        var n = App.Model.PendientesBandeja;
        InsigniaBandeja.Value = n;
        InsigniaBandeja.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is string tag && Paginas.TryGetValue(tag, out var crear))
            Mostrar(crear(), false);
    }

    private NavigationViewItem? Buscar(string tag) =>
        Nav.MenuItems.Concat(Nav.FooterMenuItems).OfType<NavigationViewItem>().FirstOrDefault(i => i.Tag as string == tag);

    private void Seleccionar(string tag)
    {
        var item = Buscar(tag);
        if (item is null) return;
        if (ReferenceEquals(Nav.SelectedItem, item))
            Mostrar(Paginas[tag](), false);   // ya estaba seleccionada: se vuelve a abrir desde cero
        else
            Nav.SelectedItem = item;
    }

    private void Navegar(DeepLinkTarget destino)
    {
        Activate();
        switch (destino)
        {
            case DeepLinkTarget.Inicio: Seleccionar("inicio"); break;
            case DeepLinkTarget.Bandeja: Seleccionar("bandeja"); break;
            case DeepLinkTarget.Agenda: Seleccionar("agenda"); break;
            case DeepLinkTarget.Jarvis: Seleccionar("jarvis"); break;
            case DeepLinkTarget.Area a:
                Seleccionar("areas");
                Abrir(Views.AreasNativas.Crear(a.Ruta, App.Model.TituloDeArea(a.Ruta)));
                break;
        }
    }
}
