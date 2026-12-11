using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Ajustes de la app: a qué servidor está unida, esta cuenta, avisos y cerrar sesión.</summary>
public sealed class AjustesPage : PaginaBase
{
    private readonly StackPanel _cont = new() { Spacing = 12 };
    private ServerInfo? _info;
    private List<Dispositivo> _dispositivos = new();

    public AjustesPage() => Content = Ui.Pagina(_cont, 720);

    protected override void AlMostrar()
    {
        M.ConexionCambiada += Pintar;
        Pintar();
        Lanzar(CargarAsync);
    }

    protected override void AlOcultar() => M.ConexionCambiada -= Pintar;

    private async Task CargarAsync()
    {
        if (M.Client is not { } c) return;
        try { _info = await c.InfoAsync(); } catch { }
        try { _dispositivos = await c.DispositivosAsync(); } catch (Exception e) { M.Mensaje(e); }
        Pintar();
    }

    private static UIElement Linea(string etiqueta, string valor) =>
        Ui.Fila(new[] { "150", "*" }, Ui.T(etiqueta, 13, color: Calma.T2), Ui.T(valor, 13, seleccionable: true));

    private static string Version
    {
        get
        {
            var v = typeof(AjustesPage).Assembly.GetName().Version;
            return v is null ? "?" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    private void Pintar()
    {
        _cont.Children.Clear();
        _cont.Children.Add(Ui.T("Ajustes", 28, true, serif: true));
        var s = M.Sesion;
        var host = s is not null && Uri.TryCreate(s.Servidor, UriKind.Absolute, out var u) ? u.Authority : "—";

        _cont.Children.Add(Ui.Seccion("Servidor"));
        _cont.Children.Add(Ui.Tarjeta(Ui.V(8,
            Linea("Dirección", host),
            Linea("Producto", _info is null ? "—" : $"{_info.Producto} {_info.Version}"),
            Linea("Tiempo real", M.Conectado ? "Conectado" : "Sin conexión"))));

        _cont.Children.Add(Ui.Seccion("Cuenta"));
        var cuenta = Ui.V(8,
            Linea("Usuario", s?.Usuario ?? "—"),
            Linea("Permisos", M.EsAdmin ? "Administrador" : s?.Rol ?? "—"));
        if (s?.DebeCambiarContrasena == true)
            cuenta.Children.Add(Ui.Boton("Cambia tu contraseña en el panel", () => M.AbrirRuta("/ajustes/"), Calma.WarnSoft, Calma.Warn));
        _cont.Children.Add(Ui.Tarjeta(cuenta));

        _cont.Children.Add(Ui.Seccion("Avisos"));
        var interruptor = new ToggleSwitch
        {
            Header = "Avisos de Windows",
            IsOn = AlmacenSesion.AvisosActivados,
            OnContent = "Activados", OffContent = "Desactivados",
        };
        interruptor.Toggled += (_, _) => AlmacenSesion.AvisosActivados = interruptor.IsOn;
        _cont.Children.Add(Ui.Tarjeta(Ui.V(8, interruptor,
            Ui.T("Los avisos llegan como notificaciones de Windows mientras la app está abierta (también minimizada). " +
                 "Los verás siempre en la Bandeja.", 12, color: Calma.T2))));

        if (_dispositivos.Count > 0)
        {
            _cont.Children.Add(Ui.Seccion("Dispositivos con sesión"));
            var lista = Ui.V(10);
            foreach (var d in _dispositivos)
            {
                var fila = Ui.V(2, Ui.T((d.Nombre ?? "Dispositivo") + (d.Actual == true ? " (este)" : ""), 14, d.Actual == true));
                if (PODate.Parse(d.UltimoUso) is { } uso) fila.Children.Add(Ui.T($"Último uso {PODate.Hace(uso)}", 11, color: Calma.T2));
                lista.Children.Add(fila);
            }
            _cont.Children.Add(Ui.Tarjeta(lista));
        }

        _cont.Children.Add(Ui.Seccion("Esta app"));
        _cont.Children.Add(Ui.Tarjeta(Linea("Versión", Version)));

        _cont.Children.Add(Ui.Boton("Cerrar sesión en este equipo", () => Lanzar(CerrarSesionAsync), Calma.BadSoft, Calma.Bad));
        _cont.Children.Add(Ui.T("Se borra el acceso de este equipo y se revoca en el servidor. Tus datos siguen en tu servidor.",
            12, color: Calma.T2));
    }

    private async Task CerrarSesionAsync()
    {
        var d = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "¿Cerrar sesión?",
            Content = "Tendrás que volver a emparejar este equipo para usarlo.",
            PrimaryButtonText = "Cerrar sesión",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await d.ShowAsync() == ContentDialogResult.Primary) await M.CerrarSesionAsync();
    }
}
