using System.Text.Json.Serialization;

namespace PersonalOS.Core;

// Proyectos: `/api/v1/projects`. Solo lectura: los encargos se piden desde el chat.

public sealed record ProyectoCommit
{
    [JsonPropertyName("hash")] public string Hash { get; init; } = "";
    [JsonPropertyName("author")] public string? Author { get; init; }
    [JsonPropertyName("date")] public string? Date { get; init; }
    [JsonPropertyName("subject")] public string Subject { get; init; } = "";
}

/// <summary>Lo que hay de la repo en el servidor (`repos/`). Si no está clonada, solo <c>Clonada</c> es false.</summary>
public sealed record ProyectoLocal
{
    [JsonPropertyName("clonada")] public bool Clonada { get; init; }
    [JsonPropertyName("rama_actual")] public string? RamaActual { get; init; }
    [JsonPropertyName("principal")] public string? Principal { get; init; }
    [JsonPropertyName("staging")] public bool? Staging { get; init; }
    [JsonPropertyName("staging_por_delante")] public int? StagingPorDelante { get; init; }
    [JsonPropertyName("staging_por_detras")] public int? StagingPorDetras { get; init; }
    [JsonPropertyName("ultimo_commit")] public ProyectoCommit? UltimoCommit { get; init; }
}

public sealed record ProyectoEnlace
{
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("url")] public string Url { get; init; } = "";
    [JsonPropertyName("numero")] public int Numero { get; init; }
    [JsonPropertyName("etiquetas")] public List<string>? Etiquetas { get; init; }
}

public sealed record ProyectoGitHub
{
    [JsonPropertyName("prs")] public List<ProyectoEnlace> Prs { get; init; } = new();
    [JsonPropertyName("issues")] public List<ProyectoEnlace> Issues { get; init; } = new();
    [JsonPropertyName("pr_staging")] public string? PrStaging { get; init; }
    [JsonPropertyName("error")] public string? Error { get; init; }
}

public sealed record ProyectoResumen
{
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("area")] public string? Area { get; init; }
    [JsonPropertyName("modelo")] public string? Modelo { get; init; }
    [JsonPropertyName("minutos")] public double? Minutos { get; init; }
    [JsonPropertyName("subagentes")] public bool? Subagentes { get; init; }
    [JsonPropertyName("local")] public ProyectoLocal Local { get; init; } = new();
    [JsonPropertyName("github")] public ProyectoGitHub Github { get; init; } = new();
    [JsonPropertyName("encargos")] public int Encargos { get; init; }
    [JsonPropertyName("encargos_pendientes")] public int EncargosPendientes { get; init; }
}

/// <summary>Un encargo al programador (nota de `Jarvis/Encargos/…` en la vault).</summary>
public sealed record ProyectoEncargo
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("estado")] public string Estado { get; init; } = "";
    [JsonPropertyName("path")] public string Path { get; init; } = "";
    [JsonPropertyName("meta")] public Dictionary<string, JsonAny>? Meta { get; init; }
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("resultado")] public string? Resultado { get; init; }
    [JsonPropertyName("mtime")] public double? Mtime { get; init; }

    [JsonIgnore]
    public string? Tipo => Meta is not null && Meta.TryGetValue("tipo", out var t) ? t.StringValue : null;

    [JsonIgnore]
    public string EtiquetaDeEstado => Estado switch
    {
        "cola" => "en cola",
        "en-curso" => "en curso",
        "hechos" => "hecho",
        _ => Estado,
    };
}

public sealed record ProyectoDetalle
{
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("owner")] public string? Owner { get; init; }
    [JsonPropertyName("config")] public Dictionary<string, JsonAny>? Config { get; init; }
    [JsonPropertyName("local")] public ProyectoLocal Local { get; init; } = new();
    [JsonPropertyName("commits")] public Dictionary<string, List<ProyectoCommit>> Commits { get; init; } = new();
    [JsonPropertyName("github")] public ProyectoGitHub Github { get; init; } = new();
    [JsonPropertyName("encargos")] public List<ProyectoEncargo> Encargos { get; init; } = new();

    private string? Cfg(string clave) => Config is not null && Config.TryGetValue(clave, out var v) ? v.StringValue : null;

    [JsonIgnore] public string? Area => Cfg("area");
    [JsonIgnore] public string? Modelo => Cfg("modelo");
    [JsonIgnore] public string? Minutos => Cfg("minutos");
    [JsonIgnore] public bool ConSubagentes => Config is not null && Config.TryGetValue("subagentes", out var v) && v.BoolValue == true;

    /// <summary>Las ramas con commits: la principal primero, después staging y el resto.</summary>
    [JsonIgnore]
    public List<string> Ramas => Commits.Keys
        .OrderBy(k => k == Local.Principal ? 0 : 1)
        .ThenBy(k => k, StringComparer.Ordinal)
        .ToList();
}

public sealed partial class ApiClient
{
    /// <summary>Las repos del programador. <paramref name="refrescar"/> salta la caché de 10 minutos de GitHub.</summary>
    public Task<List<ProyectoResumen>> ProyectosListaAsync(bool refrescar = false, CancellationToken ct = default) =>
        SendAsync<List<ProyectoResumen>>(HttpMethod.Get, "/api/v1/projects",
            refrescar ? new[] { new KeyValuePair<string, string>("refresh", "true") } : null, ct: ct);

    public Task<ProyectoDetalle> ProyectoDetalleAsync(string nombre, CancellationToken ct = default) =>
        SendAsync<ProyectoDetalle>(HttpMethod.Get, $"/api/v1/projects/{Uri.EscapeDataString(nombre)}", ct: ct);
}
