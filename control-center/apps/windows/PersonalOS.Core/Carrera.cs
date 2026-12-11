using System.Text.Json.Serialization;

namespace PersonalOS.Core;

// Carrera (`/api/v1/me/career…`). Todo lo que no es imprescindible es opcional: la app no debe romperse porque el
// servidor añada o quite un campo.

public sealed record CarreraCandidatura
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("empresa")] public string Empresa { get; init; } = "";
    [JsonPropertyName("puesto")] public string Puesto { get; init; } = "";
    [JsonPropertyName("estado")] public string Estado { get; init; } = "";
    [JsonPropertyName("enlace")] public string? Enlace { get; init; }
    [JsonPropertyName("proximo_paso")] public string? ProximoPaso { get; init; }
    [JsonPropertyName("follow_up")] public string? FollowUp { get; init; }
}

public sealed record CarreraOferta
{
    // El id y los puntos llegan como texto o como número.
    [JsonPropertyName("id")] public JsonAny? IdBruto { get; init; }
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("empresa")] public string? Empresa { get; init; }
    [JsonPropertyName("lugar")] public string? Lugar { get; init; }
    [JsonPropertyName("enlace")] public string? Enlace { get; init; }
    [JsonPropertyName("puntos")] public JsonAny? Puntos { get; init; }
    [JsonPropertyName("visto")] public string? Visto { get; init; }
    [JsonPropertyName("modalidad")] public string? Modalidad { get; init; }
    [JsonPropertyName("externa")] public bool? Externa { get; init; }
    [JsonPropertyName("fuente")] public string? Fuente { get; init; }

    [JsonIgnore]
    public string Id => IdBruto?.StringValue is { Length: > 0 } s ? s : (Enlace is { Length: > 0 } e ? e : Titulo);

    /// <summary>«5 pts» (los puntos llegan como número o como texto).</summary>
    [JsonIgnore]
    public string? PuntosTexto
    {
        get
        {
            if (Puntos is null) return null;
            if (Puntos.IntValue is { } n) return $"{n} pts";
            if (Puntos.StringValue is { Length: > 0 } s) return $"{s} pts";
            return null;
        }
    }

    /// <summary>Cómo se solicita (igual que en el panel): tablero con formulario, solo LinkedIn o web de la empresa.</summary>
    [JsonIgnore]
    public string? ComoSolicitar
    {
        get
        {
            var f = Fuente ?? "linkedin";
            if (f != "linkedin") return $"formulario en {f}";
            if (Externa == false) return "solo en LinkedIn";
            return Externa == true ? "web de la empresa" : null;
        }
    }
}

public sealed record CarreraResumen
{
    [JsonPropertyName("candidaturas")] public List<CarreraCandidatura> Candidaturas { get; init; } = new();
    [JsonPropertyName("ofertas")] public List<CarreraOferta>? Ofertas { get; init; }
    [JsonPropertyName("estados")] public List<string>? Estados { get; init; }
}

public sealed partial class ApiClient
{
    public Task<CarreraResumen> CarreraAsync(CancellationToken ct = default) =>
        SendAsync<CarreraResumen>(HttpMethod.Get, "/api/v1/me/career", ct: ct);

    /// <summary>Sigue una candidatura nueva (solo administrador).</summary>
    public Task CarreraSeguirAsync(string empresa, string puesto, string enlace = "", string proximoPaso = "", CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, "/api/v1/me/career/applications", body: new Dictionary<string, object?>
        {
            ["empresa"] = empresa,
            ["puesto"] = puesto,
            ["enlace"] = enlace,
            ["proximo_paso"] = proximoPaso,
        }, ct: ct);

    /// <summary>Cambia el estado, el próximo paso o la fecha de seguimiento («AAAA-MM-DD»). Lo que va a null no se toca.</summary>
    public Task CarreraCambiarAsync(int id, string? estado = null, string? proximoPaso = null, string? seguimiento = null, CancellationToken ct = default)
    {
        var b = new Dictionary<string, object?>();
        if (estado is not null) b["estado"] = estado;
        if (proximoPaso is not null) b["proximo_paso"] = proximoPaso;
        if (seguimiento is not null) b["follow_up"] = seguimiento;
        return DataAsync(HttpMethod.Patch, $"/api/v1/me/career/applications/{id}", body: b, ct: ct);
    }

    /// <summary>409 si tiene una solicitud del agente en marcha.</summary>
    public Task CarreraBorrarAsync(int id, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Delete, $"/api/v1/me/career/applications/{id}", ct: ct);
}
