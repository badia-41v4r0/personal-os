using System.Text.Json;
using System.Text.Json.Serialization;

namespace PersonalOS.Core.Servidor;

/// <summary>Una distribución de WSL, tal como la lista <c>wsl -l -v</c>.</summary>
public sealed record DistroWsl(string Nombre, string Estado, int Version, bool Predeterminada)
{
    public bool EnMarcha => Estado.Equals("Running", StringComparison.OrdinalIgnoreCase);
}

public enum FaseServidor
{
    /// <summary>WSL no está instalado (o no se pudo comprobar).</summary>
    WslFalta,
    /// <summary>WSL está, pero aún no existe la distro PersonalOS.</summary>
    SinDistro,
    /// <summary>La distro existe pero Personal OS no terminó de instalarse en ella.</summary>
    SinInstalar,
    Parado,
    /// <summary>La distro corre, pero el servidor aún no responde.</summary>
    Arrancando,
    EnMarcha,
}

public sealed record InformeServidor(FaseServidor Fase, DistroWsl? Distro, int Puerto)
{
    public Uri Url => new($"http://127.0.0.1:{Puerto}");
}

public sealed record ImagenUbuntu(string Nombre, string Url, string? Sha256);

public sealed class ServidorException : Exception
{
    public ServidorException(string mensaje, Exception? inner = null) : base(mensaje, inner) { }
}

/// <summary>Lo que recuerda la app del servidor propio (en <c>%LOCALAPPDATA%\PersonalOS\servidor.json</c>).</summary>
public sealed class AjustesServidor
{
    [JsonPropertyName("instalado")] public bool Instalado { get; set; }
    [JsonPropertyName("puerto")] public int Puerto { get; set; } = 8770;
    /// <summary>Mantener el servidor encendido mientras la app esté en marcha (y arrancarlo con la app).</summary>
    [JsonPropertyName("mantener")] public bool Mantener { get; set; }
    [JsonPropertyName("ref")] public string? Version { get; set; }

    public static AjustesServidor Leer(string archivo)
    {
        try
        {
            if (File.Exists(archivo))
                return JsonSerializer.Deserialize<AjustesServidor>(File.ReadAllText(archivo)) ?? new();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        return new();
    }

    public void Guardar(string archivo)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archivo)!);
            File.WriteAllText(archivo, JsonSerializer.Serialize(this));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
