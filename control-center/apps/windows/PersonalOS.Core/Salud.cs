using System.Globalization;
using System.Text.Json.Serialization;

namespace PersonalOS.Core;

// Salud (`/api/v1/me/health`): medidas con fecha (peso, sueño…). Lo escribe el administrador.

public sealed record SaludPunto
{
    [JsonPropertyName("dia")] public string Dia { get; init; } = "";
    [JsonPropertyName("valor")] public double Valor { get; init; }
}

public sealed record SaludRegistro
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("dia")] public string Dia { get; init; } = "";
    [JsonPropertyName("metrica")] public string Metrica { get; init; } = "";
    [JsonPropertyName("valor")] public double Valor { get; init; }
    [JsonPropertyName("nota")] public string? Nota { get; init; }
}

/// <summary>Una medida con su evolución, lista para pintar. Los puntos van de la más antigua a la más reciente.</summary>
public sealed record SaludSerie(string Metrica, IReadOnlyList<SaludPunto> Puntos)
{
    public SaludPunto? Ultimo => Puntos.Count > 0 ? Puntos[^1] : null;
    public SaludPunto? Anterior => Puntos.Count >= 2 ? Puntos[^2] : null;

    /// <summary>Cambio respecto a la medida anterior (null si solo hay una).</summary>
    public double? Variacion => Ultimo is { } u && Anterior is { } a ? u.Valor - a.Valor : null;
}

public sealed record SaludResumen
{
    [JsonPropertyName("series")] public Dictionary<string, List<SaludPunto>> Series { get; init; } = new();
    [JsonPropertyName("ultimas")] public List<SaludRegistro> Ultimas { get; init; } = new();

    /// <summary>Las medidas, la más recientemente apuntada primero y después por nombre.</summary>
    [JsonIgnore]
    public List<SaludSerie> ListaSeries => Series
        .Select(p => new SaludSerie(p.Key, p.Value))
        .Where(s => s.Puntos.Count > 0)
        .OrderByDescending(s => s.Ultimo?.Dia ?? "", StringComparer.Ordinal)
        .ThenBy(s => s.Metrica, StringComparer.Create(CultureInfo.InvariantCulture, true))
        .ToList();
}

public static class SaludMetricas
{
    private const string Permitidos = "abcdefghijklmnopqrstuvwxyzáéíóúñ_ ";

    /// <summary>El servidor solo admite letras minúsculas, espacios y «_» (máx. 32). Devuelve null si no vale.</summary>
    public static string? Normalizar(string s)
    {
        var t = s.Trim().ToLowerInvariant();
        if (t.Length == 0 || t.Length > 32 || t.Any(c => !Permitidos.Contains(c))) return null;
        return t;
    }
}

public sealed partial class ApiClient
{
    public Task<SaludResumen> SaludResumenAsync(CancellationToken ct = default) =>
        SendAsync<SaludResumen>(HttpMethod.Get, "/api/v1/me/health", ct: ct);

    public Task SaludRegistrarAsync(string metrica, double valor, string? dia, string nota = "", CancellationToken ct = default)
    {
        var b = new Dictionary<string, object?> { ["metrica"] = metrica, ["valor"] = valor, ["nota"] = nota };
        if (dia is not null) b["dia"] = dia;
        return DataAsync(HttpMethod.Post, "/api/v1/me/health", body: b, ct: ct);
    }
}
