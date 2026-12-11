using Microsoft.UI.Dispatching;
using PersonalOS.Core;

namespace PersonalOS.App;

/// <summary>El estado de toda la app: sesión, conexión en tiempo real y contadores. Las páginas se suscriben a sus
/// eventos (siempre se lanzan en el hilo de la interfaz).</summary>
public sealed class AppModel
{
    public SesionGuardada? Sesion { get; private set; }
    public string? Token { get; private set; }
    public Instancia? Instancia { get; private set; }
    public int AvisosSinLeer { get; private set; }
    public int PorDecidir { get; private set; }
    public bool Conectado { get; private set; }
    /// <summary>Mensaje para la pantalla de emparejar cuando la sesión se cerró sola.</summary>
    public string? AvisoDeSesion { get; set; }
    /// <summary>Conversación que pidió un enlace; la página de Jarvis la recoge al abrirse.</summary>
    public string? ConversacionPendiente { get; set; }

    public event Action? SesionCambiada;
    public event Action? ContadoresCambiados;
    public event Action? ConexionCambiada;
    public event Action? InstanciaCambiada;
    public event Action<LiveEvent>? EventoEnVivo;
    public event Action<DeepLinkTarget>? Navegar;

    private DispatcherQueue? _ui;
    private RealtimeClient? _tiempoReal;
    private CancellationTokenSource? _escucha;

    public int PendientesBandeja => AvisosSinLeer + PorDecidir;
    public bool EsAdmin => Sesion?.Rol == "admin";

    public ApiClient? Client =>
        Sesion is { } s && Token is { } t && Uri.TryCreate(s.Servidor, UriKind.Absolute, out var u) ? new ApiClient(u, t) : null;

    public string NombreAsistente => string.IsNullOrEmpty(Instancia?.Asistente) ? "Jarvis" : Instancia!.Asistente!;
    public string NombreUsuario => string.IsNullOrEmpty(Instancia?.Nombre) ? Sesion?.Usuario ?? "" : Instancia!.Nombre!;

    // ---- Arranque ----

    public AppModel()
    {
        if (AlmacenSesion.Leer() is { } guardada)
        {
            Sesion = guardada.Sesion;
            Token = guardada.Token;
        }
    }

    /// <summary>Se llama desde el hilo de la interfaz al abrir la app.</summary>
    public async Task IniciarAsync()
    {
        _ui = DispatcherQueue.GetForCurrentThread();
        await ArrancarAsync();
    }

    public async Task ArrancarAsync()
    {
        if (Sesion is null) return;
        await RefrescarContadoresAsync();
        if (Instancia is null) await CargarInstanciaAsync();
        await ConectarTiempoRealAsync();
    }

    public void Detener()
    {
        _escucha?.Cancel();
        _escucha = null;
        _tiempoReal?.Stop();
        _tiempoReal = null;
        SetConectado(false);
    }

    // ---- Sesión ----

    public async Task EmparejadoAsync(Uri servidor, PairingResult r)
    {
        var s = new SesionGuardada(ServerAddress.Texto(servidor), r.Username, r.Role, r.DeviceId, r.MustChangePassword);
        AlmacenSesion.Guardar(s, r.Token);
        AvisoDeSesion = null;
        Sesion = s;
        Token = r.Token;
        SesionCambiada?.Invoke();
        await ArrancarAsync();
    }

    public async Task CerrarSesionAsync()
    {
        if (Client is { } c && Sesion is { } s)
        {
            try { await c.CerrarSesionAsync(s.DispositivoId); } catch { /* aunque falle, se olvida en este equipo */ }
        }
        Olvidar(null);
    }

    public void Olvidar(string? mensaje)
    {
        var id = Sesion?.DispositivoId;
        Detener();
        AlmacenSesion.Borrar();
        if (id is int d) AlmacenSesion.BorrarCursor(d);
        Sesion = null;
        Token = null;
        Instancia = null;
        AvisosSinLeer = 0;
        PorDecidir = 0;
        ConversacionPendiente = null;
        AvisoDeSesion = mensaje;
        SesionCambiada?.Invoke();
    }

    /// <summary>Convierte un error en texto para la pantalla. Si el servidor dice 401, la sesión ya no vale y se cierra.
    /// Devuelve null si no hay nada que enseñar (petición cancelada).</summary>
    public string? Mensaje(Exception e)
    {
        if (e is OperationCanceledException) return null;
        if (e is ApiException { EsNoAutorizado: true } && Sesion is not null)
        {
            Olvidar("Tu sesión ha caducado o se ha cerrado desde el panel. Vuelve a emparejar este equipo.");
            return null;
        }
        return e.Message;
    }

    // ---- Datos compartidos ----

    public async Task CargarInstanciaAsync()
    {
        if (Client is not { } c) return;
        try
        {
            Instancia = await c.InstanciaAsync();
            InstanciaCambiada?.Invoke();
        }
        catch (Exception e) { Mensaje(e); }
    }

    public async Task RefrescarContadoresAsync()
    {
        if (Client is not { } c) return;
        try
        {
            var n = await c.ContarAvisosAsync();
            AvisosSinLeer = n.Unread;
            PorDecidir = n.PorDecidir;
            ContadoresCambiados?.Invoke();
        }
        catch (Exception e) { Mensaje(e); }
    }

    public string TituloDeArea(string ruta) =>
        Instancia?.Modulos.FirstOrDefault(m => m.Web?.Contains(ruta) == true)?.Nombre ?? "Panel";

    // ---- Tiempo real ----

    private void SetConectado(bool ok)
    {
        if (Conectado == ok) return;
        Conectado = ok;
        ConexionCambiada?.Invoke();
    }

    private async Task ConectarTiempoRealAsync()
    {
        if (_tiempoReal is not null || Sesion is not { } s || Token is not { } token) return;
        if (!Uri.TryCreate(s.Servidor, UriKind.Absolute, out var url)) return;
        var desde = AlmacenSesion.LeerCursor(s.DispositivoId);
        if (desde == 0 && Client is { } c)
        {
            try { desde = await c.CursorEventosAsync(); } catch { }
        }
        if (_tiempoReal is not null || Sesion?.DispositivoId != s.DispositivoId) return;

        var rt = new RealtimeClient(url, token, desde);
        _tiempoReal = rt;
        var cts = new CancellationTokenSource();
        _escucha = cts;
        var lector = rt.Start();
        _ = EscucharAsync(rt, lector, s.DispositivoId, cts.Token);
    }

    private async Task EscucharAsync(RealtimeClient rt, System.Threading.Channels.ChannelReader<RealtimeMessage> lector,
        int dispositivo, CancellationToken ct)
    {
        try
        {
            // Esta continuación vuelve al hilo de la interfaz (se inició en él).
            await foreach (var m in lector.ReadAllAsync(ct))
            {
                switch (m)
                {
                    case RealtimeMessage.Conectado c:
                        SetConectado(c.Ok);
                        // Si el servidor ya no reconoce el token, esta llamada cierra la sesión.
                        if (!c.Ok) await RefrescarContadoresAsync();
                        break;
                    case RealtimeMessage.Evento e:
                        AlmacenSesion.GuardarCursor(dispositivo, rt.UltimoEvento);
                        await ProcesarAsync(e.Valor.Live());
                        break;
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    private async Task ProcesarAsync(LiveEvent ev)
    {
        switch (ev)
        {
            case LiveEvent.Aviso a:
                AvisosSinLeer++;
                ContadoresCambiados?.Invoke();
                if (a.Valor.Level != "silent" && AlmacenSesion.AvisosActivados) Notifier.Mostrar(a.Valor);
                break;
            case LiveEvent.Configuracion:
                await CargarInstanciaAsync();
                break;
            case LiveEvent.Otro o when o.Tipo.StartsWith("action") || o.Tipo.StartsWith("approval"):
                await RefrescarContadoresAsync();
                break;
        }
        EventoEnVivo?.Invoke(ev);
    }

    // ---- Navegación ----

    public void AbrirDesdeAviso(string ruta, int? aviso)
    {
        void Hacer() => Abrir(DeepLink.Target(ruta, aviso));
        if (_ui is null) Hacer(); else _ui.TryEnqueue(Hacer);
    }

    public void Abrir(DeepLinkTarget destino)
    {
        if (Sesion is null) return;
        switch (destino)
        {
            case DeepLinkTarget.Bandeja { Aviso: int id }:
                _ = MarcarLeidaAsync(id);
                break;
            case DeepLinkTarget.Jarvis { Conversacion: { } conv }:
                ConversacionPendiente = conv;
                break;
        }
        Navegar?.Invoke(destino);
    }

    public void AbrirRuta(string ruta) => Abrir(DeepLink.Target(ruta));

    private async Task MarcarLeidaAsync(int id)
    {
        if (Client is not { } c) return;
        try
        {
            await c.MarcarLeidaAsync(id);
            await RefrescarContadoresAsync();
        }
        catch (Exception e) { Mensaje(e); }
    }
}
