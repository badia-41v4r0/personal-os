using System.Text.Json;
using PersonalOS.Core;

namespace PersonalOS.App.Views;

/// <summary>El entreno que estás haciendo y su descanso. Vive mientras la app está abierta y el entreno se guarda en el equipo
/// (%LOCALAPPDATA%\PersonalOS) hasta que lo terminas o lo descartas, así no se pierde si cierras la app o caduca la sesión.</summary>
internal static class EntrenamientoBorrador
{
    private static EntrenoEnCurso? _actual;
    private static bool _leido;
    private static bool? _descansoAuto;

    private static string Archivo => Path.Combine(AlmacenSesion.Carpeta, "entreno-en-curso.json");
    private static string ArchivoAjustes => Path.Combine(AlmacenSesion.Carpeta, "entreno-ajustes.json");

    /// <summary>El descanso es local: una hora de fin, así sigue bien aunque cambies de pantalla.</summary>
    public static DateTimeOffset? DescansoFin { get; private set; }
    public static int DescansoTotal { get; private set; }

    public static EntrenoEnCurso? Actual
    {
        get
        {
            if (!_leido)
            {
                _leido = true;
                try
                {
                    if (File.Exists(Archivo))
                        _actual = JsonSerializer.Deserialize<EntrenoEnCurso>(File.ReadAllText(Archivo), JsonOpts.Options);
                }
                catch { _actual = null; }
            }
            return _actual;
        }
    }

    /// <summary>Descanso automático al marcar una serie (por defecto, sí).</summary>
    public static bool DescansoAuto
    {
        get
        {
            if (_descansoAuto is null)
            {
                try
                {
                    var d = File.Exists(ArchivoAjustes)
                        ? JsonSerializer.Deserialize<Dictionary<string, bool>>(File.ReadAllText(ArchivoAjustes))
                        : null;
                    _descansoAuto = d is not null && d.TryGetValue("descansoAuto", out var v) ? v : true;
                }
                catch { _descansoAuto = true; }
            }
            return _descansoAuto.Value;
        }
        set
        {
            _descansoAuto = value;
            try { File.WriteAllText(ArchivoAjustes, JsonSerializer.Serialize(new Dictionary<string, bool> { ["descansoAuto"] = value })); }
            catch { /* sin disco el ajuste vale solo para esta sesión */ }
        }
    }

    /// <summary>Prepara el entreno con los ejercicios de la sesión (o vacío, para apuntar uno libre).</summary>
    public static void Empezar(GymSesionPlan? sesion)
    {
        _leido = true;
        _actual = GymEntrenoLogica.Empezar(sesion);
        Guardar();
    }

    public static void Descartar()
    {
        _leido = true;
        _actual = null;
        PararDescanso();
        try { if (File.Exists(Archivo)) File.Delete(Archivo); } catch { }
    }

    /// <summary>Escribe el entreno en disco (se llama tras cada cambio).</summary>
    public static void Guardar()
    {
        if (_actual is null) return;
        try { File.WriteAllText(Archivo, JsonSerializer.Serialize(_actual, JsonOpts.Options)); }
        catch { /* el entreno sigue en memoria */ }
    }

    // ---- Descanso ----

    public static void IniciarDescanso(int segundos)
    {
        var s = Math.Max(5, segundos);
        DescansoTotal = s;
        DescansoFin = DateTimeOffset.Now.AddSeconds(s);
    }

    public static void AjustarDescanso(int delta)
    {
        if (DescansoFin is not { } fin) return;
        DescansoFin = fin.AddSeconds(delta);
        DescansoTotal = Math.Max(5, DescansoTotal + delta);
    }

    public static void PararDescanso() => DescansoFin = null;
}
