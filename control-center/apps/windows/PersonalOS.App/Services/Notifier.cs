using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using PersonalOS.Core;

namespace PersonalOS.App;

/// <summary>Avisos de Windows (toast) para los avisos del servidor mientras la app está abierta.</summary>
public static class Notifier
{
    private static bool _registrado;

    public static void Configurar(Action<string, int?> alAbrir)
    {
        try
        {
            var m = AppNotificationManager.Default;
            m.NotificationInvoked += (s, e) =>
            {
                var ruta = e.Arguments.TryGetValue("ruta", out var r) ? r : "/";
                int? aviso = e.Arguments.TryGetValue("aviso", out var a) && int.TryParse(a, out var n) ? n : null;
                alAbrir(ruta, aviso);
            };
            m.Register();
            _registrado = true;
        }
        catch
        {
            // Sin avisos de Windows la app funciona igual (los avisos siguen en la Bandeja).
            _registrado = false;
        }
    }

    public static void Mostrar(AvisoEnVivo aviso)
    {
        if (!_registrado) return;
        try
        {
            var b = new AppNotificationBuilder()
                .AddArgument("ruta", string.IsNullOrEmpty(aviso.Url) ? "/" : aviso.Url)
                .AddArgument("aviso", aviso.Id.ToString())
                .AddText(aviso.Title);
            if (!string.IsNullOrWhiteSpace(aviso.Body)) b.AddText(aviso.Body);
            AppNotificationManager.Default.Show(b.BuildNotification());
        }
        catch { /* un aviso que falla no debe romper la app */ }
    }

    public static void Cerrar()
    {
        if (!_registrado) return;
        try { AppNotificationManager.Default.Unregister(); } catch { }
    }
}
