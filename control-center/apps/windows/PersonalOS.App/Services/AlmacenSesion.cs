using System.Text.Json;
using PersonalOS.Core;
using Windows.Security.Credentials;

namespace PersonalOS.App;

/// <summary>Dónde se guarda la sesión: el token en el Almacén de credenciales de Windows (PasswordVault, cifrado con la
/// cuenta de Windows) y lo demás (dirección, usuario, ajustes) en %LOCALAPPDATA%\PersonalOS. El token nunca va en texto plano.</summary>
internal static class AlmacenSesion
{
    private const string Recurso = "PersonalOS";

    public static string Carpeta
    {
        get
        {
            var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PersonalOS");
            Directory.CreateDirectory(d);
            return d;
        }
    }

    public static string CarpetaWebView => Path.Combine(Carpeta, "webview");

    private static string ArchivoSesion => Path.Combine(Carpeta, "sesion.json");
    private static string ArchivoAjustes => Path.Combine(Carpeta, "ajustes.json");

    public static (SesionGuardada Sesion, string Token)? Leer()
    {
        try
        {
            if (!File.Exists(ArchivoSesion)) return null;
            var s = JsonSerializer.Deserialize<SesionGuardada>(File.ReadAllText(ArchivoSesion));
            if (s is null) return null;
            var cred = new PasswordVault().Retrieve(Recurso, UsuarioVault(s.DispositivoId));
            cred.RetrievePassword();
            return string.IsNullOrEmpty(cred.Password) ? null : (s, cred.Password);
        }
        catch
        {
            return null;
        }
    }

    public static void Guardar(SesionGuardada s, string token)
    {
        Borrar();
        var vault = new PasswordVault();
        vault.Add(new PasswordCredential(Recurso, UsuarioVault(s.DispositivoId), token));
        File.WriteAllText(ArchivoSesion, JsonSerializer.Serialize(s));
    }

    public static void Borrar()
    {
        try
        {
            var vault = new PasswordVault();
            foreach (var c in vault.FindAllByResource(Recurso)) vault.Remove(c);
        }
        catch { /* no había nada guardado */ }
        try { if (File.Exists(ArchivoSesion)) File.Delete(ArchivoSesion); } catch { }
    }

    private static string UsuarioVault(int dispositivo) => $"dispositivo-{dispositivo}";

    // ---- Último evento recibido (para reanudar el WebSocket con ?after=) ----

    private static string ArchivoCursor(int dispositivo) => Path.Combine(Carpeta, $"cursor-{dispositivo}.txt");

    public static int LeerCursor(int dispositivo)
    {
        try { return int.TryParse(File.ReadAllText(ArchivoCursor(dispositivo)), out var n) ? n : 0; }
        catch { return 0; }
    }

    public static void GuardarCursor(int dispositivo, int valor)
    {
        try { File.WriteAllText(ArchivoCursor(dispositivo), valor.ToString()); } catch { }
    }

    public static void BorrarCursor(int dispositivo)
    {
        try { File.Delete(ArchivoCursor(dispositivo)); } catch { }
    }

    // ---- Ajustes de la app ----

    private sealed record AjustesApp(bool Avisos = true);

    public static bool AvisosActivados
    {
        get
        {
            try { return JsonSerializer.Deserialize<AjustesApp>(File.ReadAllText(ArchivoAjustes))?.Avisos ?? true; }
            catch { return true; }
        }
        set
        {
            try { File.WriteAllText(ArchivoAjustes, JsonSerializer.Serialize(new AjustesApp(value))); } catch { }
        }
    }
}
