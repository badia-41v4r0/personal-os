using System.Text.Json.Serialization;

namespace PersonalOS.Core;

// Ocio: los JSON son los de `/api/v1/me/ocio` (backend/app/modules/ocio.py).

public sealed record OcioItem
{
    [JsonPropertyName("id")] public int Id { get; init; }
    /// <summary>«pelicula» o «serie».</summary>
    [JsonPropertyName("tipo")] public string Tipo { get; init; } = "pelicula";
    [JsonPropertyName("tmdb_id")] public int? TmdbId { get; init; }
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("titulo_original")] public string TituloOriginal { get; init; } = "";
    [JsonPropertyName("anio")] public int? Anio { get; init; }
    [JsonPropertyName("sinopsis")] public string Sinopsis { get; init; } = "";
    [JsonPropertyName("generos")] public List<string> Generos { get; init; } = new();
    [JsonPropertyName("duracion")] public int? Duracion { get; init; }
    [JsonPropertyName("temporadas")] public int? Temporadas { get; init; }
    [JsonPropertyName("capitulos")] public int? Capitulos { get; init; }
    [JsonPropertyName("capitulos_por_temporada")] public List<int> CapitulosPorTemporada { get; init; } = new();
    [JsonPropertyName("emision")] public string Emision { get; init; } = "";
    [JsonPropertyName("poster")] public string Poster { get; init; } = "";
    [JsonPropertyName("nota_tmdb")] public double? NotaTmdb { get; init; }
    [JsonPropertyName("plataformas")] public List<string> Plataformas { get; init; } = new();
    /// <summary>«pendiente», «viendo», «vista» o «abandonada».</summary>
    [JsonPropertyName("estado")] public string Estado { get; init; } = "pendiente";
    [JsonPropertyName("valoracion")] public int? Valoracion { get; init; }
    [JsonPropertyName("temporada")] public int? Temporada { get; init; }
    [JsonPropertyName("capitulo")] public int? Capitulo { get; init; }
    [JsonPropertyName("empezada")] public string? Empezada { get; init; }
    [JsonPropertyName("terminada")] public string? Terminada { get; init; }
    [JsonPropertyName("nota")] public string Nota { get; init; } = "";

    [JsonIgnore] public bool EsSerie => Tipo == "serie";

    /// <summary>«T2 · E5» en una serie empezada.</summary>
    [JsonIgnore]
    public string? Progreso => EsSerie && Temporada is int t && t > 0 ? $"T{t} · E{Capitulo ?? 0}" : null;

    /// <summary>El siguiente capítulo: si se acaba la temporada (y se sabe cuántos tiene), pasa a la siguiente.</summary>
    [JsonIgnore]
    public (int Temporada, int Capitulo) Siguiente
    {
        get
        {
            var t = Temporada ?? 1;
            var c = (Capitulo ?? 0) + 1;
            if (t >= 1 && t - 1 < CapitulosPorTemporada.Count)
            {
                var total = CapitulosPorTemporada[t - 1];
                if (total > 0 && c > total && t < CapitulosPorTemporada.Count) return (t + 1, 1);
            }
            return (t, c);
        }
    }
}

/// <summary>`GET /me/ocio`: la lista y si hay clave de TMDB para buscar.</summary>
public sealed record OcioLista
{
    [JsonPropertyName("tmdb")] public bool Tmdb { get; init; }
    [JsonPropertyName("items")] public List<OcioItem> Items { get; init; } = new();
}

public sealed record OcioResultado
{
    [JsonPropertyName("tmdb_id")] public int TmdbId { get; init; }
    [JsonPropertyName("tipo")] public string Tipo { get; init; } = "pelicula";
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("titulo_original")] public string TituloOriginal { get; init; } = "";
    [JsonPropertyName("anio")] public int? Anio { get; init; }
    [JsonPropertyName("poster")] public string Poster { get; init; } = "";
    [JsonPropertyName("sinopsis")] public string Sinopsis { get; init; } = "";

    [JsonIgnore] public string Clave => $"{Tipo}-{TmdbId}";
}

public enum OcioEstado { Viendo, Pendiente, Vista, Abandonada }

public static class OcioEstadoTexto
{
    public static readonly OcioEstado[] Todos = { OcioEstado.Viendo, OcioEstado.Pendiente, OcioEstado.Vista, OcioEstado.Abandonada };

    public static string Titulo(this OcioEstado e) => e switch
    {
        OcioEstado.Viendo => "Viendo",
        OcioEstado.Pendiente => "Quiero verla",
        OcioEstado.Vista => "Vista",
        _ => "Abandonada",
    };

    /// <summary>El texto del servidor: «viendo», «pendiente», «vista», «abandonada».</summary>
    public static string Clave(this OcioEstado e) => e switch
    {
        OcioEstado.Viendo => "viendo",
        OcioEstado.Pendiente => "pendiente",
        OcioEstado.Vista => "vista",
        _ => "abandonada",
    };

    public static OcioEstado? Leer(string? clave) => Todos.Cast<OcioEstado?>().FirstOrDefault(e => e!.Value.Clave() == clave);

    /// <summary>Para ordenar: lo que se está viendo primero.</summary>
    public static int Peso(this OcioEstado e) => (int)e;
}

public static class OcioFiltros
{
    /// <summary>Filtra por estado y tipo («pelicula»/«serie»; null = todos) y ordena: viendo, quiero verla, vistas, abandonadas.</summary>
    public static List<OcioItem> Visibles(IEnumerable<OcioItem> items, OcioEstado? estado, string? tipo) =>
        items.Where(i => (estado is null || i.Estado == estado.Value.Clave()) && (tipo is null || i.Tipo == tipo))
            .OrderBy(i => OcioEstadoTexto.Leer(i.Estado)?.Peso() ?? 9)
            .ThenByDescending(i => i.Id)
            .ToList();
}

/// <summary>Cambios de una ficha. Nota y valoración se mandan siempre que haya nota (valoración null = quitarla).</summary>
public sealed record OcioCambios
{
    public string? Estado { get; init; }
    public int? Valoracion { get; init; }
    public string? Nota { get; init; }
    public int? Temporada { get; init; }
    public int? Capitulo { get; init; }

    public Dictionary<string, object?> ACuerpo()
    {
        var d = new Dictionary<string, object?>();
        if (Estado is not null) d["estado"] = Estado;
        if (Nota is not null) d["nota"] = Nota;
        if (Temporada is not null) d["temporada"] = Temporada;
        if (Capitulo is not null) d["capitulo"] = Capitulo;
        if (Valoracion is not null) d["valoracion"] = Valoracion;
        else if (Nota is not null) d["valoracion"] = null;
        return d;
    }
}

/// <summary>Las llamadas de Ocio a la API.</summary>
public static class OcioApi
{
    public static Task<OcioLista> OcioListaAsync(this ApiClient c, CancellationToken ct = default) =>
        c.SendAsync<OcioLista>(HttpMethod.Get, "/api/v1/me/ocio", ct: ct);

    /// <summary>Busca en TMDB (hace falta que el servidor tenga la clave). <c>tipo</c> null = pelis y series.</summary>
    public static Task<List<OcioResultado>> OcioBuscarAsync(this ApiClient c, string texto, string? tipo, CancellationToken ct = default)
    {
        var q = new List<KeyValuePair<string, string>> { new("q", texto) };
        if (tipo is not null) q.Add(new("tipo", tipo));
        return c.SendAsync<List<OcioResultado>>(HttpMethod.Get, "/api/v1/me/ocio/buscar", q, ct: ct);
    }

    /// <summary>Añade una peli o serie: con <c>tmdbId</c> (de la búsqueda) o, sin TMDB, solo con el título (solo administrador).</summary>
    public static Task OcioAnadirAsync(this ApiClient c, string tipo, int? tmdbId, string titulo, string estado, CancellationToken ct = default)
    {
        var b = new Dictionary<string, object?> { ["tipo"] = tipo, ["titulo"] = titulo, ["estado"] = estado };
        if (tmdbId is int t) b["tmdb_id"] = t;
        return c.DataAsync(HttpMethod.Post, "/api/v1/me/ocio", body: b, ct: ct);
    }

    public static Task OcioCambiarAsync(this ApiClient c, int id, OcioCambios cambios, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Patch, $"/api/v1/me/ocio/{id}", body: cambios.ACuerpo(), ct: ct);

    /// <summary>Vuelve a pedir a TMDB la información de la ficha.</summary>
    public static Task OcioActualizarAsync(this ApiClient c, int id, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Post, $"/api/v1/me/ocio/{id}/actualizar", ct: ct);

    public static Task OcioQuitarAsync(this ApiClient c, int id, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Delete, $"/api/v1/me/ocio/{id}", ct: ct);

    /// <summary>La carátula (<c>tamano</c>: «w92» o «w342»). Hace falta el token, por eso se pide así.</summary>
    public static Task<byte[]> OcioImagenAsync(this ApiClient c, string tamano, string nombre, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Get, $"/api/v1/me/ocio/imagen/{tamano}/{Uri.EscapeDataString(nombre)}", ct: ct);
}
