using System.Text.Json.Serialization;

namespace PersonalOS.Core;

// Estilo de vida (`/api/v1/me/lifestyle`): viajes, actividades, compras, garantías, suscripciones e intereses.

public sealed record EstiloElemento
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("tipo")] public string Tipo { get; init; } = "";
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("dia")] public string? Dia { get; init; }
    [JsonPropertyName("nota")] public string? Nota { get; init; }
}

public sealed record EstiloGrupo(string Tipo, string Titulo, IReadOnlyList<EstiloElemento> Elementos);

public sealed record EstiloTipo(string Clave, string Titulo);

public static class EstiloTipos
{
    /// <summary>Clave del servidor y título del grupo, en el orden del panel.</summary>
    public static readonly IReadOnlyList<EstiloTipo> Todos = new[]
    {
        new EstiloTipo("viaje", "Viajes"), new EstiloTipo("actividad", "Actividades"),
        new EstiloTipo("compra", "Compras"), new EstiloTipo("garantia", "Garantías"),
        new EstiloTipo("suscripcion", "Suscripciones"), new EstiloTipo("interes", "Intereses"),
    };

    /// <summary>Reparte por tipo en el orden del panel; los tipos desconocidos van al final como «Otros». Sin grupos vacíos.</summary>
    public static List<EstiloGrupo> Agrupar(IReadOnlyList<EstiloElemento> lista)
    {
        var grupos = new List<EstiloGrupo>();
        foreach (var t in Todos)
        {
            var items = lista.Where(e => e.Tipo == t.Clave).ToList();
            if (items.Count > 0) grupos.Add(new EstiloGrupo(t.Clave, t.Titulo, items));
        }
        var conocidos = Todos.Select(t => t.Clave).ToHashSet();
        var otros = lista.Where(e => !conocidos.Contains(e.Tipo)).ToList();
        if (otros.Count > 0) grupos.Add(new EstiloGrupo("otros", "Otros", otros));
        return grupos;
    }
}

public sealed partial class ApiClient
{
    public Task<List<EstiloElemento>> EstiloListaAsync(CancellationToken ct = default) =>
        SendAsync<List<EstiloElemento>>(HttpMethod.Get, "/api/v1/me/lifestyle", ct: ct);

    public Task EstiloCrearAsync(string tipo, string titulo, string? dia, CancellationToken ct = default)
    {
        var b = new Dictionary<string, object?> { ["tipo"] = tipo, ["titulo"] = titulo };
        if (dia is not null) b["dia"] = dia;
        return DataAsync(HttpMethod.Post, "/api/v1/me/lifestyle", body: b, ct: ct);
    }

    public Task EstiloBorrarAsync(int id, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Delete, $"/api/v1/me/lifestyle/{id}", ct: ct);
}
