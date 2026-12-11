using Microsoft.Win32;
using PersonalOS.Core.Servidor;

namespace PersonalOS.App;

/// <summary>El servidor propio de este PC (WSL2): una sola instancia para toda la app, para que una instalación larga siga
/// aunque cambies de pantalla. La lógica está en <see cref="WslServidor"/> (PersonalOS.Core).</summary>
internal static class ServidorLocal
{
    public static WslServidor Instancia { get; } = new(new ProcesosReales(), new HttpClient(), AlmacenSesion.Carpeta);

    /// <summary>Hay una operación larga en marcha (instalar, actualizar, copiar…).</summary>
    public static bool Trabajando { get; private set; }
    /// <summary>El error de la última operación, hasta que se lance otra.</summary>
    public static string? UltimoError { get; private set; }
    /// <summary>Se lanza (en un hilo de fondo) cuando termina una operación.</summary>
    public static event Action? Terminado;

    /// <summary>Lanza una operación en segundo plano sin bloquear la interfaz. Si ya hay una, no hace nada.</summary>
    public static void Lanzar(Func<WslServidor, Task> trabajo)
    {
        if (Trabajando) return;
        Trabajando = true;
        UltimoError = null;
        _ = Task.Run(async () =>
        {
            try { await trabajo(Instancia).ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            catch (Exception e) { UltimoError = e.Message; }
            finally
            {
                Trabajando = false;
                Terminado?.Invoke();
            }
        });
    }

    /// <summary>Al abrir la app: si el servidor estaba encendido (o se pidió con <c>--servidor</c>), lo arranca.</summary>
    public static void AlAbrirLaApp(bool pedidoPorArgumento)
    {
        if (!pedidoPorArgumento && !Instancia.Ajustes.Mantener) return;
        Lanzar(async s =>
        {
            var inf = await s.ComprobarAsync().ConfigureAwait(false);
            if (inf.Fase is FaseServidor.Parado or FaseServidor.Arrancando)
            {
                s.Configurar(a => a.Mantener = true);
                await s.ArrancarAsync().ConfigureAwait(false);
            }
            else if (inf.Fase == FaseServidor.EnMarcha)
            {
                s.IniciarMantenimiento();
            }
        });
    }

    // ---- Arrancar con Windows: una entrada en HKCU\...\Run (sin permisos de administrador ni tareas programadas) ----

    private const string ClaveRun = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string NombreRun = "PersonalOS";

    public static bool ArrancarConWindows
    {
        get
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(ClaveRun);
                return k?.GetValue(NombreRun) is string;
            }
            catch { return false; }
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(ClaveRun);
            if (value)
            {
                var exe = Environment.ProcessPath ?? throw new InvalidOperationException("No se conoce la ruta de la app.");
                k.SetValue(NombreRun, $"\"{exe}\" --servidor");
            }
            else
            {
                k.DeleteValue(NombreRun, throwOnMissingValue: false);
            }
        }
    }
}
