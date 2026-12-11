using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PersonalOS.Core;
using PersonalOS.Core.Servidor;

namespace PersonalOS.App.Views;

/// <summary>Tu propio servidor de Personal OS en este PC, dentro de una distro WSL2 llamada «PersonalOS»: instalar, arrancar,
/// parar, actualizar, ver registros, copias y desinstalar. La lógica vive en <see cref="WslServidor"/>; aquí solo está la pantalla.</summary>
public sealed class ServidorPage : PaginaBase
{
    private readonly Action? _volver;
    private readonly StackPanel _cuerpo = new() { Spacing = 16 };
    private InformeServidor? _inf;
    private string? _error;
    private string? _aviso;
    private string _refManual = "";
    private string? _registrosTexto;
    private bool _cargando;

    private readonly TextBlock _paso = Ui.T("", 13, color: Calma.T2);
    private readonly TextBox _log = new()
    {
        IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, MinHeight = 200, MaxHeight = 360,
        FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"), FontSize = 12,
    };
    private DispatcherQueueTimer? _reloj;
    private int _lineasPintadas = -1;

    private static WslServidor S => ServidorLocal.Instancia;

    public ServidorPage(Action? volver = null)
    {
        _volver = volver;
        Content = Ui.Pagina(_cuerpo);
        Pintar();
    }

    // ---- Ciclo de vida ----

    protected override void AlMostrar()
    {
        ServidorLocal.Terminado += AlTerminar;
        S.PasoCambiado += AlPaso;
        _reloj = DispatcherQueue.CreateTimer();
        _reloj.Interval = TimeSpan.FromMilliseconds(600);
        _reloj.Tick += (s, e) => ActualizarLog();
        _reloj.Start();
        Lanzar(RefrescarAsync);
    }

    protected override void AlOcultar()
    {
        ServidorLocal.Terminado -= AlTerminar;
        S.PasoCambiado -= AlPaso;
        _reloj?.Stop();
        _reloj = null;
    }

    private void AlTerminar() => DispatcherQueue.TryEnqueue(() => Lanzar(RefrescarAsync));

    private void AlPaso(string texto) => DispatcherQueue.TryEnqueue(() => _paso.Text = texto);

    private void ActualizarLog()
    {
        var reg = S.Registro;
        if (reg.Count == _lineasPintadas) return;
        _lineasPintadas = reg.Count;
        _log.Text = string.Join("\n", reg.TakeLast(400));
        // Al final del registro, para ver lo último.
        _log.SelectionStart = _log.Text.Length;
    }

    private async Task RefrescarAsync()
    {
        _cargando = true;
        _error = ServidorLocal.UltimoError;
        Pintar();
        try { _inf = await S.ComprobarAsync(); }
        catch (Exception e) { _error = e.Message; }
        _cargando = false;
        _error ??= ServidorLocal.UltimoError;
        Pintar();
    }

    /// <summary>Hace algo desde un botón y enseña el error en la página si falla.</summary>
    private async void Hacer(Func<Task> tarea)
    {
        try { await tarea(); }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            _error = M.Mensaje(e) ?? e.Message;
            Pintar();
        }
    }

    // ---- Pantalla ----

    private void Pintar()
    {
        _cuerpo.Children.Clear();
        if (_volver is not null)
            _cuerpo.Children.Add(Ui.Boton("‹ Volver", _volver, Calma.Bg, Calma.T2));
        _cuerpo.Children.Add(Ui.T("Servidor", 28, true, serif: true));
        _cuerpo.Children.Add(Ui.T("Tu propio Personal OS, en este PC, sin tocar la terminal. Corre en una mini-instalación de Linux " +
                                  "(WSL2) que solo es para esto; tus datos se quedan en tu ordenador.", 14, color: Calma.T2));

        if (_error is { } e) _cuerpo.Children.Add(Ui.Aviso(e, ServidorLocal.Trabajando ? null : () => Lanzar(RefrescarAsync)));
        if (_aviso is { } a) _cuerpo.Children.Add(Ui.Tarjeta(Ui.T(a, 14), Calma.AccSoft));

        if (ServidorLocal.Trabajando) { _cuerpo.Children.Add(TarjetaTrabajando()); _cuerpo.Children.Add(TarjetaRegistro(true)); return; }
        if (_cargando && _inf is null) { _cuerpo.Children.Add(Ui.T("Comprobando…", 14, color: Calma.T2)); return; }
        if (_inf is null) return;

        switch (_inf.Fase)
        {
            case FaseServidor.WslFalta: _cuerpo.Children.Add(TarjetaWsl()); break;
            case FaseServidor.SinDistro: _cuerpo.Children.Add(TarjetaInstalar(false)); break;
            case FaseServidor.SinInstalar: _cuerpo.Children.Add(TarjetaInstalar(true)); break;
            default: _cuerpo.Children.Add(TarjetaEstado()); break;
        }
        if (_inf.Fase is FaseServidor.Parado or FaseServidor.Arrancando or FaseServidor.EnMarcha or FaseServidor.SinInstalar)
        {
            if (_inf.Fase == FaseServidor.EnMarcha) _cuerpo.Children.Add(TarjetaRed());
            _cuerpo.Children.Add(TarjetaOpciones());
            _cuerpo.Children.Add(TarjetaRegistro(false));
            _cuerpo.Children.Add(TarjetaDelicada());
        }
        else if (S.Registro.Count > 0) _cuerpo.Children.Add(TarjetaRegistro(false));
    }

    /// <summary>Un elemento que se reutiliza entre pintados debe soltarse de su padre antes de ponerlo en otro.</summary>
    private static void Soltar(FrameworkElement e)
    {
        if (e.Parent is Panel p) p.Children.Remove(e);
    }

    private UIElement TarjetaTrabajando()
    {
        Soltar(_paso);
        _paso.Text = S.PasoActual.Length > 0 ? S.PasoActual : "Trabajando…";
        return Ui.Tarjeta(Ui.V(10,
            Ui.H(12, new ProgressRing { IsActive = true, Width = 22, Height = 22 }, Ui.T("En marcha", 16, true)),
            _paso,
            Ui.T("Puedes cambiar de pantalla: sigue en segundo plano. La primera instalación tarda un buen rato (descarga de " +
                 "Ubuntu, paquetes y la web de Personal OS).", 12, color: Calma.T2)));
    }

    private UIElement TarjetaWsl()
    {
        return Ui.Tarjeta(Ui.V(10,
            Ui.H(10, Ui.T("WSL no está instalado", 16, true), Ui.Pastilla("Falta", Tono.Warn)),
            Ui.T("WSL2 es la parte de Windows que permite correr Linux. Hay que instalarla una vez:", 14),
            Ui.T("• Windows pedirá permiso de administrador.\n• Después hay que reiniciar Windows y volver aquí.\n" +
                 "• Hace falta tener activada la virtualización (en la BIOS, casi siempre ya lo está) y Windows 10 (2004 o posterior) u 11.",
                13, color: Calma.T2),
            Ui.Principal("Instalar WSL", () => Hacer(InstalarWslAsync)),
            Ui.Boton("Ya lo he instalado: comprobar otra vez", () => Lanzar(RefrescarAsync), Calma.Bg, Calma.T2)));
    }

    private async Task InstalarWslAsync()
    {
        if (!await Confirmar("Instalar WSL",
                "Se abrirá el aviso de Windows para pedir permiso de administrador y se instalará WSL sin ninguna distro (unos minutos). " +
                "Al terminar tendrás que reiniciar Windows. ¿Seguimos?", "Instalar WSL")) return;
        _error = null;
        _aviso = null;
        ServidorLocal.Lanzar(async s =>
        {
            await s.InstalarWslAsync().ConfigureAwait(false);
            _aviso = "WSL instalado. Reinicia Windows, abre la app y vuelve a esta página para seguir con el servidor.";
        });
        Pintar();
    }

    private UIElement TarjetaInstalar(bool reanudar)
    {
        var campo = Ui.Campo("Vacío = la última versión publicada", _refManual);
        campo.TextChanged += (s, e) => _refManual = campo.Text;
        var avanzado = new Expander
        {
            Header = "Avanzado",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = Ui.V(6, Ui.T("Versión o rama de Personal OS a instalar (por ejemplo v0.1.1 o main):", 13, color: Calma.T2), campo),
        };
        return Ui.Tarjeta(Ui.V(12,
            Ui.H(10, Ui.T(reanudar ? "Instalación a medias" : "Instalar tu servidor", 16, true), Ui.Pastilla(reanudar ? "Pendiente" : "Nuevo", Tono.Info)),
            Ui.T(reanudar
                ? "La instalación empezó pero no terminó. Lo que ya está hecho se salta, así que puedes reintentarla."
                : "Se hará todo solo: crear el sistema «PersonalOS» (Ubuntu 26.04 oficial, ~350 MB), instalar lo necesario (Docker, " +
                  "Node, Python) y Personal OS. Cuenta con unos 15–30 minutos, unos 10 GB de disco y, mejor, 8 GB de memoria.", 14),
            Ui.T("La primera vez que entres, el usuario es «admin» con contraseña «admin»: te pedirá una nueva.", 12, color: Calma.T2),
            avanzado,
            Ui.Principal(reanudar ? "Reintentar la instalación" : "Instalar el servidor", () =>
            {
                _error = null;
                _aviso = null;
                var r = _refManual;
                ServidorLocal.Lanzar(async s =>
                {
                    await s.InstalarTodoAsync(r).ConfigureAwait(false);
                    s.Configurar(a => a.Mantener = true);
                });
                Pintar();
            })));
    }

    private UIElement TarjetaEstado()
    {
        var f = _inf!.Fase;
        var (texto, tono) = f switch
        {
            FaseServidor.EnMarcha => ("En marcha", Tono.Acc),
            FaseServidor.Arrancando => ("Arrancando…", Tono.Warn),
            _ => ("Parado", Tono.Neutro),
        };
        var panel = Ui.V(10,
            Ui.H(10, Ui.T("Tu servidor", 16, true), Ui.Pastilla(texto, tono)),
            Ui.T(f == FaseServidor.EnMarcha
                ? $"Responde en {_inf.Url.Host}:{_inf.Puerto} (solo desde este PC; para el móvil, ver más abajo)."
                : f == FaseServidor.Arrancando
                    ? "El sistema está encendido pero el servidor aún no responde. Si tarda mucho, mira los registros."
                    : "El servidor está apagado. Mientras esté encendido, esta app lo mantiene vivo.", 13, color: Calma.T2));
        var fila = Ui.H(10);
        if (f == FaseServidor.EnMarcha)
        {
            fila.Children.Add(Ui.Principal(M.Sesion is null ? "Usar este servidor" : "Usar este servidor en la app", () => Hacer(UsarAsync)));
            fila.Children.Add(Ui.Boton("Abrir el panel", () => Lanzar(async () =>
                await Windows.System.Launcher.LaunchUriAsync(_inf.Url))));
            fila.Children.Add(Ui.Boton("Parar", () => Hacer(PararAsync)));
        }
        else if (f == FaseServidor.Parado)
        {
            fila.Children.Add(Ui.Principal("Arrancar", () => Hacer(ArrancarAsync)));
        }
        else
        {
            fila.Children.Add(Ui.Boton("Comprobar otra vez", () => Lanzar(RefrescarAsync)));
            fila.Children.Add(Ui.Boton("Parar", () => Hacer(PararAsync)));
        }
        panel.Children.Add(fila);
        return Ui.Tarjeta(panel);
    }

    private UIElement TarjetaRed() => Ui.Tarjeta(Ui.V(8,
        Ui.T("Usarlo desde el móvil u otros equipos", 16, true),
        Ui.T("Este servidor solo se ve desde este PC (127.0.0.1). Para el móvil, lo más sencillo es Tailscale: instálalo en el PC y " +
             "en el móvil con la misma cuenta, y en una terminal de Windows ejecuta  tailscale serve --bg " + _inf!.Puerto +
             "  (o usa «tailscale serve» dentro de la distro: wsl -d PersonalOS). Te dará una dirección https://… que pones en la app del móvil.",
            13, color: Calma.T2)));

    private UIElement TarjetaOpciones()
    {
        var f = _inf!.Fase;
        var inicio = new ToggleSwitch
        {
            Header = "Arrancar el servidor al iniciar sesión en Windows",
            OnContent = "Sí", OffContent = "No",
            IsOn = ServidorLocal.ArrancarConWindows,
        };
        inicio.Toggled += (s, e) =>
        {
            try { ServidorLocal.ArrancarConWindows = inicio.IsOn; }
            catch (Exception ex) { _error = "No se pudo cambiar el arranque con Windows: " + ex.Message; Pintar(); }
        };
        var filas = Ui.V(10, Ui.Seccion("Mantenimiento"), inicio);
        var botones = Ui.H(10);
        if (f != FaseServidor.SinInstalar)
        {
            botones.Children.Add(Ui.Boton("Actualizar", () => Hacer(ActualizarAsync)));
            botones.Children.Add(Ui.Boton("Ver registros", () => Hacer(VerRegistrosAsync)));
            botones.Children.Add(Ui.Boton("Copia de seguridad", () => Hacer(CopiaAsync)));
        }
        filas.Children.Add(botones);
        filas.Children.Add(Ui.T("La app mantiene el sistema encendido con un proceso oculto; sigue aunque cierres la app y se detiene al pulsar «Parar» " +
                                "o al apagar Windows.", 12, color: Calma.T2));
        return Ui.Tarjeta(filas);
    }

    private UIElement TarjetaRegistro(bool abierto)
    {
        Soltar(_log);
        _lineasPintadas = -1;
        ActualizarLog();
        var contenido = Ui.V(8, _log);
        if (_registrosTexto is { } t)
        {
            var caja = new TextBox
            {
                Text = t, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, MaxHeight = 360,
                FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"), FontSize = 12,
            };
            contenido.Children.Insert(0, Ui.T("Registros del servidor (últimas 200 líneas)", 13, true));
            contenido.Children.Insert(1, caja);
            contenido.Children.Insert(2, Ui.T("Registro de esta página", 13, true));
        }
        return new Expander
        {
            Header = "Registro",
            IsExpanded = abierto || _registrosTexto is not null,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = contenido,
        };
    }

    private UIElement TarjetaDelicada() => Ui.Tarjeta(Ui.V(8,
        Ui.Seccion("Zona delicada"),
        Ui.T("Desinstalar borra el sistema «PersonalOS» entero, con todos tus datos de Personal OS dentro. Haz antes una copia.", 13, color: Calma.T2),
        Ui.Suave("Desinstalar el servidor…", Tono.Bad, () => Hacer(DesinstalarAsync))), Calma.Bg);

    // ---- Acciones ----

    private Task ArrancarAsync()
    {
        _error = null;
        S.Configurar(a => a.Mantener = true);
        ServidorLocal.Lanzar(s => s.ArrancarAsync());
        Pintar();
        return Task.CompletedTask;
    }

    private async Task PararAsync()
    {
        if (!await Confirmar("Parar el servidor", "Se apaga el servidor (y el móvil dejará de verlo hasta que lo arranques otra vez).", "Parar")) return;
        _error = null;
        S.Configurar(a => a.Mantener = false);
        ServidorLocal.Lanzar(s => s.PararAsync());
        Pintar();
    }

    private async Task ActualizarAsync()
    {
        if (!await Confirmar("Actualizar", "Vuelve a ejecutar el instalador: actualiza Personal OS a la versión indicada (en «Avanzado» " +
                                           "al instalar) o a la última publicada, con copia de seguridad previa. El servidor se reiniciará.", "Actualizar")) return;
        _error = null;
        var r = _refManual;
        ServidorLocal.Lanzar(s => s.ActualizarAsync(r));
        Pintar();
    }

    private async Task VerRegistrosAsync()
    {
        _registrosTexto = "Cargando…";
        Pintar();
        _registrosTexto = await S.RegistrosAsync();
        Pintar();
    }

    private async Task CopiaAsync()
    {
        var carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PersonalOS-copias");
        if (!await Confirmar("Copia de seguridad",
                $"Se guarda una copia de todo el servidor en:\n{carpeta}\n\nPara que sea coherente, el servidor se para unos minutos y " +
                "se vuelve a arrancar. Ocupa varios GB.", "Hacer la copia")) return;
        _error = null;
        _aviso = null;
        ServidorLocal.Lanzar(async s =>
        {
            var ruta = await s.CopiaAsync(carpeta).ConfigureAwait(false);
            _aviso = "Copia guardada en " + ruta;
        });
        Pintar();
    }

    private async Task DesinstalarAsync()
    {
        var campo = Ui.Campo("Escribe PersonalOS para confirmar");
        var d = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Desinstalar el servidor",
            Content = Ui.V(10,
                Ui.T("Se borrará el sistema «PersonalOS» con TODOS los datos de Personal OS que hay dentro (tareas, vault, conversaciones). " +
                     "No se puede deshacer. Si no tienes una copia, cancela y haz antes una.", 14),
                campo),
            PrimaryButtonText = "Desinstalar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Close,
            IsPrimaryButtonEnabled = false,
        };
        campo.TextChanged += (s, e) => d.IsPrimaryButtonEnabled = campo.Text.Trim() == WslServidor.NombreDistro;
        if (await d.ShowAsync() != ContentDialogResult.Primary) return;
        _error = null;
        _aviso = null;
        _registrosTexto = null;
        ServidorLocal.Lanzar(async s =>
        {
            await s.DesinstalarAsync().ConfigureAwait(false);
            _aviso = "Servidor desinstalado.";
        });
        Pintar();
    }

    // ---- Conectar la app con este servidor ----

    private async Task UsarAsync()
    {
        if (_inf is null) return;
        var url = _inf.Url;
        var api = new ApiClient(url);
        await api.InfoAsync();
        var usuario = "admin";
        var clave = "admin";
        PairingResult r;
        try
        {
            r = await api.LoginAsync(usuario, clave, Environment.MachineName);
        }
        catch (ApiException e) when (e.EsNoAutorizado)
        {
            // Ya no es admin/admin: pide la cuenta.
            var cuenta = await PedirCuentaAsync();
            if (cuenta is null) return;
            (usuario, clave) = cuenta.Value;
            r = await api.LoginAsync(usuario, clave, Environment.MachineName);
        }

        if (r.MustChangePassword)
        {
            var nueva = await PedirNuevaAsync();
            var autenticado = new ApiClient(url, r.Token);
            if (nueva is null)
            {
                try { await autenticado.CerrarSesionAsync(r.DeviceId); } catch (ApiException) { }
                return;
            }
            await autenticado.CambiarContrasenaAsync(clave, nueva);
            r = r with { MustChangePassword = false };
        }

        if (M.Sesion is not null) await M.CerrarSesionAsync();   // sale de la sesión anterior; la ventana vuelve a «Conectar»
        await M.EmparejadoAsync(url, r);
    }

    private async Task<(string Usuario, string Clave)?> PedirCuentaAsync()
    {
        var u = Ui.Campo("Usuario", "admin");
        var p = new PasswordBox { PlaceholderText = "Contraseña", MinHeight = 40 };
        var d = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Cuenta del servidor",
            Content = Ui.V(10, Ui.T("Ya no es admin/admin. Escribe tu usuario y contraseña de este servidor.", 14), u, p),
            PrimaryButtonText = "Continuar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
        };
        return await d.ShowAsync() == ContentDialogResult.Primary && u.Text.Trim().Length > 0 && p.Password.Length > 0
            ? (u.Text.Trim(), p.Password)
            : null;
    }

    private async Task<string?> PedirNuevaAsync()
    {
        var a = new PasswordBox { PlaceholderText = "Contraseña nueva", MinHeight = 40 };
        var b = new PasswordBox { PlaceholderText = "Repítela", MinHeight = 40 };
        var aviso = Ui.T("", 12, color: Calma.Bad);
        var d = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Elige tu contraseña",
            Content = Ui.V(10, Ui.T("Es la primera vez que entras: por seguridad hay que cambiar la contraseña «admin». " +
                                    "Apúntala en un sitio seguro.", 14), a, b, aviso),
            PrimaryButtonText = "Guardar y conectar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
        };
        d.PrimaryButtonClick += (s, e) =>
        {
            if (a.Password.Length < 8) { aviso.Text = "Mínimo 8 caracteres."; e.Cancel = true; }
            else if (a.Password != b.Password) { aviso.Text = "Las dos contraseñas no coinciden."; e.Cancel = true; }
            else if (a.Password.Equals("admin", StringComparison.OrdinalIgnoreCase)) { aviso.Text = "Elige una distinta de «admin»."; e.Cancel = true; }
        };
        return await d.ShowAsync() == ContentDialogResult.Primary ? a.Password : null;
    }

    private async Task<bool> Confirmar(string titulo, string texto, string si)
    {
        var d = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = titulo,
            Content = Ui.T(texto, 14),
            PrimaryButtonText = si,
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Close,
        };
        return await d.ShowAsync() == ContentDialogResult.Primary;
    }
}
