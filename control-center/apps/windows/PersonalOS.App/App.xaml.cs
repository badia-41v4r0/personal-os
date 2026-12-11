using Microsoft.UI.Xaml;

namespace PersonalOS.App;

public partial class App : Application
{
    /// <summary>El estado de toda la app (sesión, tiempo real, contadores). Una sola instancia.</summary>
    public static AppModel Model { get; } = new();

    public static MainWindow? Ventana { get; private set; }

    public App()
    {
        // WebView2 guarda sus datos en una carpeta nuestra (no junto al .exe, que puede no ser escribible).
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", AlmacenSesion.CarpetaWebView);
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Ventana = new MainWindow();
        Notifier.Configurar(Model.AbrirDesdeAviso);
        Ventana.Activate();
        _ = Model.IniciarAsync();
        // Arrancado con Windows (--servidor): arranca el servidor propio y deja la ventana minimizada.
        var servidor = Environment.GetCommandLineArgs().Contains("--servidor");
        if (servidor && Ventana.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presentador)
            presentador.Minimize();
        ServidorLocal.AlAbrirLaApp(servidor);
    }
}
