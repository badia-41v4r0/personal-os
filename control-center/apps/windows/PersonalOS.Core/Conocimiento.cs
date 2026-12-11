using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace PersonalOS.Core;

// Conocimiento: la vault (`/api/v1/memory/…`) y «Qué sé de ti» (`/api/v1/core/facts`).

/// <summary>Un archivo o carpeta de la vault.</summary>
public sealed record ConocimientoEntrada
{
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("path")] public string Path { get; init; } = "";
    [JsonPropertyName("dir")] public bool Dir { get; init; }
    [JsonPropertyName("size")] public double? Size { get; init; }
    [JsonPropertyName("mtime")] public double? Mtime { get; init; }

    /// <summary>El nombre sin «.md», como lo enseña el panel.</summary>
    [JsonIgnore]
    public string Titulo => Dir ? Name : (Name.EndsWith(".md", StringComparison.Ordinal) ? Name[..^3] : Name);
}

public sealed record ConocimientoArbol
{
    [JsonPropertyName("path")] public string? Path { get; init; }
    [JsonPropertyName("items")] public List<ConocimientoEntrada> Items { get; init; } = new();
}

/// <summary>Una nota abierta. <c>Sha</c> sirve para guardar sin pisar cambios de otro sitio.</summary>
public sealed record ConocimientoArchivo
{
    [JsonPropertyName("path")] public string Path { get; init; } = "";
    [JsonPropertyName("content")] public string Content { get; init; } = "";
    [JsonPropertyName("sha")] public string Sha { get; init; } = "";
    [JsonPropertyName("mtime")] public double? Mtime { get; init; }
    [JsonPropertyName("editable")] public bool Editable { get; init; }
    [JsonPropertyName("note")] public string? Note { get; init; }
}

public sealed record ConocimientoHallazgo
{
    [JsonPropertyName("path")] public string Path { get; init; } = "";
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("snippet")] public string? Snippet { get; init; }
}

/// <summary>Una nota reciente o una que enlaza a otra.</summary>
public sealed record ConocimientoRef
{
    [JsonPropertyName("path")] public string Path { get; init; } = "";
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("mtime")] public double? Mtime { get; init; }
}

public sealed record ConocimientoGuardado
{
    [JsonPropertyName("path")] public string Path { get; init; } = "";
    [JsonPropertyName("sha")] public string Sha { get; init; } = "";
    [JsonPropertyName("mtime")] public double? Mtime { get; init; }
}

/// <summary>Un hecho que el asistente da por cierto (o propone, si <c>Verification</c> es «inferred»).</summary>
public sealed record HechoSobreTi
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("subject")] public string Subject { get; init; } = "";
    [JsonPropertyName("predicate")] public string Predicate { get; init; } = "";
    [JsonPropertyName("value")] public JsonAny? Value { get; init; }
    [JsonPropertyName("verification")] public string Verification { get; init; } = "";
    [JsonPropertyName("confidence")] public double? Confidence { get; init; }

    /// <summary>El valor como texto: <c>value.v</c> si existe y, si no, el JSON entero.</summary>
    [JsonIgnore]
    public string ValorTexto
    {
        get
        {
            if (Value is null) return "";
            if (Value["v"]?.StringValue is { } s) return s;
            if (Value.Kind == JsonValueKind.Object) return Value.ToString();
            return Value.StringValue ?? "";
        }
    }

    [JsonIgnore]
    public string EtiquetaDeOrigen => Verification switch
    {
        "inferred" => "Propuesto por un agente",
        "reported" => "Reportado",
        "imported" => "Importado",
        "confirmed" => "Confirmado",
        _ => Verification,
    };
}

/// <summary>Un bloque de una nota ya leída: título, párrafo, viñeta…</summary>
public sealed record ConocimientoBloque(ConocimientoBloqueTipo Tipo, string Texto, int Nivel = 0, bool Hecha = false);

public enum ConocimientoBloqueTipo { Titulo, Parrafo, Vineta, Tarea, Cita, Codigo, Regla }

public static partial class ConocimientoTexto
{
    /// <summary>Separa el bloque <c>---</c> del principio de una nota (si lo hay) del texto.</summary>
    public static (List<(string Clave, string Valor)> Meta, string Cuerpo) SepararCabecera(string contenido)
    {
        var lineas = contenido.Split('\n');
        if (lineas[0].Trim() != "---") return (new(), contenido);
        var fin = -1;
        for (var i = 1; i < lineas.Length; i++)
        {
            if (lineas[i].Trim() == "---") { fin = i; break; }
        }
        if (fin < 0) return (new(), contenido);
        var meta = new List<(string, string)>();
        for (var i = 1; i < fin; i++)
        {
            var l = lineas[i];
            var dos = l.IndexOf(':');
            if (dos < 0) continue;
            var k = l[..dos].Trim();
            var v = l[(dos + 1)..].Trim();
            if (k.Length > 0) meta.Add((k, v));
        }
        var cuerpo = string.Join("\n", lineas.Skip(fin + 1)).Trim();
        return (meta, cuerpo);
    }

    [GeneratedRegex(@"(?<!!)\[\[([^\]\|\n]+)(?:\|[^\]\n]*)?\]\]")]
    private static partial Regex ReEnlace();

    /// <summary>Destinos de los <c>[[enlaces]]</c> de una nota (sin alias ni «#sección»; las imágenes <c>![[…]]</c> no cuentan), sin repetir.</summary>
    public static List<string> Enlaces(string texto)
    {
        var vistos = new HashSet<string>();
        var salida = new List<string>();
        foreach (Match m in ReEnlace().Matches(texto))
        {
            var t = m.Groups[1].Value;
            var h = t.IndexOf('#');
            if (h >= 0) t = t[..h];
            t = t.Trim();
            if (t.Length > 0 && vistos.Add(t)) salida.Add(t);
        }
        return salida;
    }

    /// <summary>Cambia <c>[[destino|texto]]</c> por «texto» y <c>![[imagen]]</c> por «[imagen: …]» para poder pintar Markdown sencillo.</summary>
    public static string SinWikilinks(string texto)
    {
        var t = Regex.Replace(texto, @"!\[\[([^\]\n]+)\]\]", "[imagen: $1]");
        t = Regex.Replace(t, @"\[\[[^\]\|\n]+\|([^\]\n]*)\]\]", "$1");
        t = Regex.Replace(t, @"\[\[([^\]\n]+)\]\]", "$1");
        return t;
    }

    /// <summary>Lee el Markdown sencillo de una nota: títulos, listas, tareas, citas, código y reglas.</summary>
    public static List<ConocimientoBloque> Bloques(string fuente)
    {
        var salida = new List<ConocimientoBloque>();
        var parrafo = new List<string>();
        List<string>? codigo = null;

        void CerrarParrafo()
        {
            if (parrafo.Count == 0) return;
            salida.Add(new ConocimientoBloque(ConocimientoBloqueTipo.Parrafo, string.Join("\n", parrafo)));
            parrafo = new List<string>();
        }

        foreach (var linea in SinWikilinks(fuente).Replace("\r", "").Split('\n'))
        {
            var t = linea.Trim();
            if (t.StartsWith("```", StringComparison.Ordinal))
            {
                if (codigo is not null)
                {
                    salida.Add(new ConocimientoBloque(ConocimientoBloqueTipo.Codigo, string.Join("\n", codigo)));
                    codigo = null;
                }
                else
                {
                    CerrarParrafo();
                    codigo = new List<string>();
                }
                continue;
            }
            if (codigo is not null) { codigo.Add(linea); continue; }
            if (t.Length == 0) { CerrarParrafo(); continue; }
            if (t.StartsWith('#'))
            {
                var nivel = t.TakeWhile(c => c == '#').Count();
                var resto = t[nivel..];
                if (nivel <= 6 && resto.StartsWith(' '))
                {
                    CerrarParrafo();
                    salida.Add(new ConocimientoBloque(ConocimientoBloqueTipo.Titulo, resto.Trim(), nivel));
                    continue;
                }
            }
            if (t is "---" or "***") { CerrarParrafo(); salida.Add(new ConocimientoBloque(ConocimientoBloqueTipo.Regla, "")); continue; }
            if (t.StartsWith("- [ ] ", StringComparison.Ordinal) || t.StartsWith("* [ ] ", StringComparison.Ordinal))
            {
                CerrarParrafo(); salida.Add(new ConocimientoBloque(ConocimientoBloqueTipo.Tarea, t[6..], 0, false)); continue;
            }
            if (t.StartsWith("- [x] ", StringComparison.Ordinal) || t.StartsWith("- [X] ", StringComparison.Ordinal) || t.StartsWith("* [x] ", StringComparison.Ordinal))
            {
                CerrarParrafo(); salida.Add(new ConocimientoBloque(ConocimientoBloqueTipo.Tarea, t[6..], 0, true)); continue;
            }
            if (t.StartsWith("- ", StringComparison.Ordinal) || t.StartsWith("* ", StringComparison.Ordinal) || t.StartsWith("+ ", StringComparison.Ordinal))
            {
                var sangria = linea.TakeWhile(c => c is ' ' or '\t').Count() / 2;
                CerrarParrafo(); salida.Add(new ConocimientoBloque(ConocimientoBloqueTipo.Vineta, t[2..], Math.Min(sangria, 3))); continue;
            }
            if (t.StartsWith('>'))
            {
                CerrarParrafo(); salida.Add(new ConocimientoBloque(ConocimientoBloqueTipo.Cita, t[1..].Trim())); continue;
            }
            parrafo.Add(t);
        }
        CerrarParrafo();
        if (codigo is not null) salida.Add(new ConocimientoBloque(ConocimientoBloqueTipo.Codigo, string.Join("\n", codigo)));
        return salida;
    }
}

public sealed partial class ApiClient
{
    // ---- La vault (leer: cualquier cuenta; guardar: administrador) ----

    /// <summary>Carpeta de la vault («» = la raíz): primero las carpetas, por nombre.</summary>
    public Task<ConocimientoArbol> ConocimientoArbolAsync(string path = "", CancellationToken ct = default) =>
        SendAsync<ConocimientoArbol>(HttpMethod.Get, "/api/v1/memory/tree", new[] { new KeyValuePair<string, string>("path", path) }, ct: ct);

    public Task<ConocimientoArchivo> ConocimientoArchivoAsync(string path, CancellationToken ct = default) =>
        SendAsync<ConocimientoArchivo>(HttpMethod.Get, "/api/v1/memory/file", new[] { new KeyValuePair<string, string>("path", path) }, ct: ct);

    /// <summary>Guarda una nota. 409 si cambió desde que se abrió (el servidor explica por qué), 403 si no es editable.</summary>
    public Task<ConocimientoGuardado> ConocimientoGuardarAsync(string path, string contenido, string baseSha, CancellationToken ct = default) =>
        SendAsync<ConocimientoGuardado>(HttpMethod.Put, "/api/v1/memory/file",
            body: new Dictionary<string, object?> { ["path"] = path, ["content"] = contenido, ["base_sha"] = baseSha }, ct: ct);

    /// <summary>Busca en los nombres y el texto de las notas (mínimo 2 caracteres).</summary>
    public Task<List<ConocimientoHallazgo>> ConocimientoBuscarAsync(string texto, CancellationToken ct = default) =>
        SendAsync<List<ConocimientoHallazgo>>(HttpMethod.Get, "/api/v1/memory/search", new[] { new KeyValuePair<string, string>("q", texto) }, ct: ct);

    public Task<List<ConocimientoRef>> ConocimientoRecientesAsync(int limite = 12, CancellationToken ct = default) =>
        SendAsync<List<ConocimientoRef>>(HttpMethod.Get, "/api/v1/memory/recent",
            new[] { new KeyValuePair<string, string>("limit", limite.ToString(System.Globalization.CultureInfo.InvariantCulture)) }, ct: ct);

    /// <summary>Las notas que enlazan a esta.</summary>
    public Task<List<ConocimientoRef>> ConocimientoEnlazanAsync(string path, CancellationToken ct = default) =>
        SendAsync<List<ConocimientoRef>>(HttpMethod.Get, "/api/v1/memory/backlinks", new[] { new KeyValuePair<string, string>("path", path) }, ct: ct);

    /// <summary>La ruta de la nota a la que apunta un <c>[[enlace]]</c> (404 si no existe).</summary>
    public async Task<string> ConocimientoResolverAsync(string nombre, string desde, CancellationToken ct = default)
    {
        var r = await SendAsync<JsonAny>(HttpMethod.Get, "/api/v1/memory/resolve",
            new[] { new KeyValuePair<string, string>("name", nombre), new KeyValuePair<string, string>("from_path", desde) }, ct: ct);
        return r["path"]?.StringValue
               ?? throw new ApiException(ApiErrorKind.RespuestaInvalida, "Respuesta inesperada del servidor (/api/v1/memory/resolve).");
    }

    // ---- Qué sé de ti ----

    public Task<List<HechoSobreTi>> HechosSobreTiAsync(CancellationToken ct = default) =>
        SendAsync<List<HechoSobreTi>>(HttpMethod.Get, "/api/v1/core/facts", ct: ct);

    /// <summary>Confirma un hecho propuesto (solo administrador).</summary>
    public Task HechoConfirmarAsync(int id, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, $"/api/v1/core/facts/{id}/verify", ct: ct);

    /// <summary>Descarta un hecho (solo administrador): deja de valer, pero queda en el historial.</summary>
    public Task HechoDescartarAsync(int id, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, $"/api/v1/core/facts/{id}/reject", ct: ct);
}
