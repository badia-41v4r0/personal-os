using System.Text.Json.Serialization;

namespace PersonalOS.Core;

// Objetivos y hábitos (`/api/v1/me/goals`, `/me/milestones`, `/me/habits`). Escribir pide cuenta de administrador.

public sealed record ObjetivosHito
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("hecho")] public bool Hecho { get; init; }
}

public sealed record ObjetivosMeta
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("area")] public string Area { get; init; } = "";
    [JsonPropertyName("horizonte")] public string Horizonte { get; init; } = "";
    /// <summary>«active», «done» o «abandoned».</summary>
    [JsonPropertyName("estado")] public string Estado { get; init; } = "";
    [JsonPropertyName("fecha")] public string? Fecha { get; init; }
    [JsonPropertyName("porque")] public string? Porque { get; init; }
    /// <summary>0–100; null si aún no tiene hitos.</summary>
    [JsonPropertyName("progreso")] public int? Progreso { get; init; }
    [JsonPropertyName("hitos")] public List<ObjetivosHito> Hitos { get; init; } = new();

    [JsonIgnore] public bool Activo => Estado == "active";
}

public sealed record ObjetivosHabito
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("hoy")] public bool Hoy { get; init; }
    [JsonPropertyName("racha")] public int Racha { get; init; }
    /// <summary>Los últimos 7 días, el último es hoy.</summary>
    [JsonPropertyName("semana")] public List<bool> Semana { get; init; } = new();
}

public static class ObjetivosTexto
{
    public static string Estado(string e) => e switch
    {
        "done" => "Conseguido",
        "abandoned" => "Abandonado",
        _ => "En marcha",
    };

    public static string Horizonte(string h) => h switch
    {
        "corto" => "corto plazo",
        "largo" => "largo plazo",
        _ => "medio plazo",
    };
}

public sealed partial class ApiClient
{
    public Task<List<ObjetivosMeta>> ObjetivosListaAsync(CancellationToken ct = default) =>
        SendAsync<List<ObjetivosMeta>>(HttpMethod.Get, "/api/v1/me/goals", ct: ct);

    public Task<List<ObjetivosHabito>> ObjetivosHabitosAsync(CancellationToken ct = default) =>
        SendAsync<List<ObjetivosHabito>>(HttpMethod.Get, "/api/v1/me/habits", ct: ct);

    public Task ObjetivosCrearAsync(string titulo, string area, string horizonte, string? fecha, CancellationToken ct = default)
    {
        var b = new Dictionary<string, object?> { ["titulo"] = titulo, ["area"] = area, ["horizonte"] = horizonte };
        if (fecha is not null) b["fecha"] = fecha;
        return DataAsync(HttpMethod.Post, "/api/v1/me/goals", body: b, ct: ct);
    }

    public Task ObjetivosNuevoHitoAsync(int objetivo, string titulo, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, $"/api/v1/me/goals/{objetivo}/milestones", body: new Dictionary<string, object?> { ["titulo"] = titulo }, ct: ct);

    public Task ObjetivosAlternarHitoAsync(int id, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, $"/api/v1/me/milestones/{id}/toggle", ct: ct);

    /// <summary>«estado»: «active», «done» o «abandoned».</summary>
    public Task ObjetivosCambiarEstadoAsync(int id, string estado, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, $"/api/v1/me/goals/{id}/status", body: new Dictionary<string, object?> { ["estado"] = estado }, ct: ct);

    public Task ObjetivosCrearHabitoAsync(string nombre, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, "/api/v1/me/habits", body: new Dictionary<string, object?> { ["nombre"] = nombre }, ct: ct);

    public Task ObjetivosAlternarHabitoAsync(int id, string? dia = null, CancellationToken ct = default)
    {
        var b = new Dictionary<string, object?>();
        if (dia is not null) b["dia"] = dia;
        return DataAsync(HttpMethod.Post, $"/api/v1/me/habits/{id}/toggle", body: b, ct: ct);
    }
}
