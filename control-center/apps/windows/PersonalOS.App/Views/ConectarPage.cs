using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>Dirección del servidor y emparejamiento (código del panel o usuario y contraseña).</summary>
public sealed class ConectarPage : PaginaBase
{
    private enum Paso { Servidor, Emparejar }

    private Paso _paso = Paso.Servidor;
    private bool _conCodigo = true;
    private Uri? _servidor;
    private ServerInfo? _info;
    private bool _trabajando;
    private string? _error;

    private string _direccion = "";
    private string _codigo = "";
    private string _usuario = "";
    private string _contrasena = "";

    private readonly StackPanel _cuerpo = new() { Spacing = 18, MaxWidth = 520 };

    public ConectarPage()
    {
        Content = new ScrollViewer
        {
            Content = new Grid { Padding = new Thickness(24, 56, 24, 32), Children = { _cuerpo } },
        };
        _cuerpo.HorizontalAlignment = HorizontalAlignment.Center;
        Pintar();
    }

    private void Pintar()
    {
        _cuerpo.Children.Clear();
        _cuerpo.Children.Add(Ui.T("Personal OS", 34, true, serif: true));
        _cuerpo.Children.Add(Ui.T(_paso == Paso.Servidor ? "Conecta la app con tu servidor." : "Empareja este equipo.",
            18, color: Calma.T2, cursiva: true));
        if (M.AvisoDeSesion is { } aviso) _cuerpo.Children.Add(Ui.Aviso(aviso));
        _cuerpo.Children.Add(_paso == Paso.Servidor ? PasoServidor() : PasoEmparejar());
        if (_error is { } e) _cuerpo.Children.Add(Ui.Aviso(e));
    }

    // ---- Paso 1 ----

    private UIElement PasoServidor()
    {
        var campo = Ui.Campo("https://jarvis.tu-red.ts.net", _direccion);
        campo.TextChanged += (_, _) => _direccion = campo.Text;
        campo.KeyDown += (s, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter) { e.Handled = true; Lanzar(ComprobarAsync); }
        };
        var boton = Ui.Principal(_trabajando ? "Comprobando…" : "Continuar", () => Lanzar(ComprobarAsync), ancho: true);
        boton.IsEnabled = !_trabajando;
        return Ui.V(12,
            Ui.T("Dirección de tu servidor", 14, true),
            campo,
            Ui.T("La misma que usas en el navegador para abrir el panel, por ejemplo https://mi-pc.mi-red.ts.net:8444. " +
                 "Si no escribes https://, se usa por defecto.", 12, color: Calma.T2),
            boton,
            Ui.Boton("No tengo servidor: instalar uno en este PC", () => App.Ventana?.CambiarMarcoConectar(
                new ServidorPage(() => App.Ventana?.CambiarMarcoConectar(new ConectarPage()))), Calma.Bg, Calma.T2));
    }

    // ---- Paso 2 ----

    private UIElement PasoEmparejar()
    {
        var panel = Ui.V(12);
        if (_info is not null && _servidor is not null)
            panel.Children.Add(Ui.T($"{_info.Producto} {_info.Version} · {_servidor.Host}", 12, color: Calma.T2));

        var modos = new RadioButtons { Header = "Cómo emparejar", MaxColumns = 2 };
        modos.Items.Add("Con un código");
        modos.Items.Add("Con mi cuenta");
        modos.SelectedIndex = _conCodigo ? 0 : 1;
        modos.SelectionChanged += (_, _) =>
        {
            var codigo = modos.SelectedIndex == 0;
            if (codigo == _conCodigo) return;
            _conCodigo = codigo;
            _error = null;
            Pintar();
        };
        panel.Children.Add(modos);

        if (_conCodigo)
        {
            panel.Children.Add(Ui.T("En el panel: Ajustes → Tú y tu cuenta → Dispositivos → Emparejar una app. " +
                                    "Te dará un código de 8 caracteres que vale 5 minutos.", 12, color: Calma.T2));
            var codigo = Ui.Campo("ABCD-2345", _codigo);
            codigo.FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas");
            codigo.FontSize = 18;
            codigo.TextChanged += (_, _) => _codigo = codigo.Text;
            codigo.KeyDown += (s, e) =>
            {
                if (e.Key == Windows.System.VirtualKey.Enter) { e.Handled = true; Lanzar(EmparejarAsync); }
            };
            panel.Children.Add(codigo);
        }
        else
        {
            var usuario = Ui.Campo("Usuario", _usuario);
            usuario.TextChanged += (_, _) => _usuario = usuario.Text;
            var pass = new PasswordBox { PlaceholderText = "Contraseña", Password = _contrasena, MinHeight = 40, CornerRadius = new CornerRadius(10) };
            pass.PasswordChanged += (_, _) => _contrasena = pass.Password;
            pass.KeyDown += (s, e) =>
            {
                if (e.Key == Windows.System.VirtualKey.Enter) { e.Handled = true; Lanzar(EmparejarAsync); }
            };
            panel.Children.Add(usuario);
            panel.Children.Add(pass);
        }

        var boton = Ui.Principal(_trabajando ? "Emparejando…" : "Emparejar", () => Lanzar(EmparejarAsync), ancho: true);
        boton.IsEnabled = !_trabajando;
        panel.Children.Add(boton);
        panel.Children.Add(Ui.Boton("Cambiar de servidor", () => { _paso = Paso.Servidor; _error = null; Pintar(); },
            Calma.Bg, Calma.T2));
        return panel;
    }

    // ---- Acciones ----

    private async Task ComprobarAsync()
    {
        if (_trabajando) return;
        _error = null;
        _trabajando = true;
        Pintar();
        try
        {
            var url = ServerAddress.Normalize(_direccion);
            _info = await new ApiClient(url).InfoAsync();
            _servidor = url;
            M.AvisoDeSesion = null;
            _paso = Paso.Emparejar;
        }
        catch (Exception e) { _error = e.Message; }
        _trabajando = false;
        Pintar();
    }

    private async Task EmparejarAsync()
    {
        if (_trabajando || _servidor is null) return;
        var valido = _conCodigo
            ? _codigo.Count(char.IsLetterOrDigit) >= 8
            : _usuario.Length > 0 && _contrasena.Length > 0;
        if (!valido)
        {
            _error = _conCodigo ? "Escribe el código de 8 caracteres." : "Escribe tu usuario y tu contraseña.";
            Pintar();
            return;
        }
        _error = null;
        _trabajando = true;
        Pintar();
        try
        {
            var cliente = new ApiClient(_servidor);
            var nombre = Environment.MachineName;
            var r = _conCodigo
                ? await cliente.CanjearAsync(_codigo, nombre)
                : await cliente.LoginAsync(_usuario, _contrasena, nombre);
            _contrasena = "";
            await M.EmparejadoAsync(_servidor, r);
            return;   // la ventana cambia a la app; esta página se descarta
        }
        catch (Exception e) { _error = e.Message; }
        _trabajando = false;
        Pintar();
    }
}
