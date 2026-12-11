using System.Globalization;
using System.Text.Json.Serialization;

namespace PersonalOS.Core;

/// <summary>Una tarea con el id de la base (el servidor nuevo lo manda; sirve para editar y borrar).</summary>
public sealed record TareaConId
{
    [JsonPropertyName("id")] public int? ServerId { get; init; }
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("fecha")] public string? Fecha { get; init; }
    [JsonPropertyName("area")] public string? Area { get; init; }
    [JsonPropertyName("hecho")] public bool? Hecho { get; init; }
    [JsonPropertyName("hecho_el")] public string? HechoEl { get; init; }
    [JsonPropertyName("atrasada")] public bool? Atrasada { get; init; }

    [JsonIgnore]
    public string Clave => ServerId is int i ? $"t{i}" : $"{Texto}|{Fecha}|{Area}";
}

public sealed record TareasListado
{
    [JsonPropertyName("pendientes")] public List<TareaConId> Pendientes { get; init; } = new();
    [JsonPropertyName("hechas")] public List<TareaConId>? Hechas { get; init; }
    [JsonPropertyName("areas")] public Dictionary<string, string>? Areas { get; init; }
}

public enum ClaveGrupoTareas { Atrasadas, Hoy, Proximas, SinFecha }

/// <summary>Un bloque de la lista de tareas: atrasadas, hoy, próximas o sin fecha.</summary>
public sealed record GrupoTareas(ClaveGrupoTareas Clave, IReadOnlyList<TareaConId> Tareas)
{
    public string Titulo => Clave switch
    {
        ClaveGrupoTareas.Atrasadas => "Atrasadas",
        ClaveGrupoTareas.Hoy => "Hoy",
        ClaveGrupoTareas.Proximas => "Próximas",
        _ => "Sin fecha",
    };
}

public static class AgrupadorTareas
{
    /// <summary>Reparte las tareas pendientes por fecha (<paramref name="hoy"/> es «AAAA-MM-DD»). Si <paramref name="area"/> no es null,
    /// solo las de esa área. Cada grupo va ordenado por fecha y después por texto; los grupos vacíos no salen.</summary>
    public static List<GrupoTareas> Agrupar(IEnumerable<TareaConId> tareas, string hoy, string? area = null)
    {
        var atrasadas = new List<TareaConId>();
        var deHoy = new List<TareaConId>();
        var proximas = new List<TareaConId>();
        var sinFecha = new List<TareaConId>();
        foreach (var t in tareas)
        {
            if (area is not null && t.Area != area) continue;
            if (string.IsNullOrEmpty(t.Fecha)) { sinFecha.Add(t); continue; }
            var c = string.CompareOrdinal(t.Fecha, hoy);
            if (c < 0) atrasadas.Add(t);
            else if (c == 0) deHoy.Add(t);
            else proximas.Add(t);
        }

        static List<TareaConId> Orden(List<TareaConId> l) => l
            .OrderBy(t => t.Fecha ?? "", StringComparer.Ordinal)
            .ThenBy(t => t.Texto, StringComparer.Create(CultureInfo.InvariantCulture, true))
            .ToList();

        var todos = new (ClaveGrupoTareas, List<TareaConId>)[]
        {
            (ClaveGrupoTareas.Atrasadas, atrasadas), (ClaveGrupoTareas.Hoy, deHoy),
            (ClaveGrupoTareas.Proximas, proximas), (ClaveGrupoTareas.SinFecha, sinFecha),
        };
        return todos.Where(g => g.Item2.Count > 0).Select(g => new GrupoTareas(g.Item1, Orden(g.Item2))).ToList();
    }
}

public sealed partial class ApiClient
{
    /// <summary>Las tareas con su id (para editar y borrar) y los nombres de las áreas.</summary>
    public Task<TareasListado> TareasConIdAsync(CancellationToken ct = default) =>
        SendAsync<TareasListado>(HttpMethod.Get, "/api/v1/tasks", ct: ct);

    /// <summary>Cambia texto, fecha y área (por id: dos tareas pueden tener el mismo texto). Sin fecha, la quita.</summary>
    public Task EditarTareaAsync(int id, string texto, string? fecha, string area, CancellationToken ct = default)
    {
        var b = new Dictionary<string, object?> { ["texto"] = texto, ["area"] = area };
        if (fecha is not null) b["fecha"] = fecha;
        return DataAsync(new HttpMethod("PATCH"), $"/api/v1/tasks/{id}", body: b, ct: ct);
    }

    public Task BorrarTareaAsync(int id, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Delete, $"/api/v1/tasks/{id}", ct: ct);
}
