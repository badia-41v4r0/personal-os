using System.Text.Json.Serialization;

namespace PersonalOS.Core;

// Compras: los JSON son los de `/api/v1/me/compras` (backend/app/modules/compras.py).

public sealed record ComprasCarpeta
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("padre_id")] public int? PadreId { get; init; }
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("icono")] public string Icono { get; init; } = "";
    [JsonPropertyName("color")] public string Color { get; init; } = "";
    [JsonPropertyName("nivel")] public int Nivel { get; init; }
    [JsonPropertyName("ruta")] public List<string> Ruta { get; init; } = new();
    [JsonPropertyName("subcarpetas")] public int Subcarpetas { get; init; }
    [JsonPropertyName("cosas")] public int Cosas { get; init; }
    [JsonPropertyName("pendientes")] public int Pendientes { get; init; }
    [JsonPropertyName("sin_precio")] public int SinPrecio { get; init; }
    [JsonPropertyName("comprados")] public int Comprados { get; init; }
    /// <summary>Lo pendiente con sus subcarpetas, por moneda.</summary>
    [JsonPropertyName("total_pendiente")] public Dictionary<string, double> TotalPendiente { get; init; } = new();
}

public sealed record ComprasCosa
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("carpeta_id")] public int CarpetaId { get; init; }
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("enlace")] public string Enlace { get; init; } = "";
    [JsonPropertyName("tienda")] public string Tienda { get; init; } = "";
    [JsonPropertyName("precio")] public double? Precio { get; init; }
    [JsonPropertyName("moneda")] public string Moneda { get; init; } = "EUR";
    [JsonPropertyName("cantidad")] public int Cantidad { get; init; } = 1;
    [JsonPropertyName("total")] public double? Total { get; init; }
    [JsonPropertyName("variante")] public string Variante { get; init; } = "";
    [JsonPropertyName("imagen")] public string Imagen { get; init; } = "";
    /// <summary>«alta», «normal» o «baja».</summary>
    [JsonPropertyName("prioridad")] public string Prioridad { get; init; } = "normal";
    /// <summary>«pendiente», «comprado» o «descartado».</summary>
    [JsonPropertyName("estado")] public string Estado { get; init; } = "pendiente";
    [JsonPropertyName("comprado_el")] public string? CompradoEl { get; init; }
    [JsonPropertyName("pagado")] public double? Pagado { get; init; }
    [JsonPropertyName("nota")] public string Nota { get; init; } = "";
    [JsonPropertyName("posicion")] public int Posicion { get; init; }
}

/// <summary>`GET /me/compras`: todas las carpetas (en orden de árbol) y todas las cosas.</summary>
public sealed record ComprasDatos
{
    [JsonPropertyName("carpetas")] public List<ComprasCarpeta> Carpetas { get; init; } = new();
    [JsonPropertyName("cosas")] public List<ComprasCosa> Cosas { get; init; } = new();
}

/// <summary>Lo que publica la tienda de un enlace (`POST /me/compras/enlace`).</summary>
public sealed record ComprasEnlace
{
    [JsonPropertyName("enlace")] public string Enlace { get; init; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("precio")] public double? Precio { get; init; }
    [JsonPropertyName("moneda")] public string Moneda { get; init; } = "";
    [JsonPropertyName("tienda")] public string Tienda { get; init; } = "";
    [JsonPropertyName("imagen")] public string Imagen { get; init; } = "";
}

public enum ComprasOrden { Prioridad, Baratas, Caras, Recientes }

public static class ComprasOrdenTexto
{
    public static string Titulo(this ComprasOrden o) => o switch
    {
        ComprasOrden.Prioridad => "Prioridad",
        ComprasOrden.Baratas => "Más baratas",
        ComprasOrden.Caras => "Más caras",
        _ => "Recientes",
    };
}

public static class ComprasLista
{
    private static int PesoPrioridad(string p) => p switch { "alta" => 0, "baja" => 2, _ => 1 };

    /// <summary>Las cosas de un estado, ordenadas como el panel.</summary>
    public static List<ComprasCosa> Ordenar(IEnumerable<ComprasCosa> cosas, string estado, ComprasOrden orden)
    {
        var l = cosas.Where(c => c.Estado == estado);
        return orden switch
        {
            ComprasOrden.Baratas => l.OrderBy(c => c.Total ?? double.PositiveInfinity).ThenBy(c => c.Id).ToList(),
            ComprasOrden.Caras => l.OrderByDescending(c => c.Total ?? double.NegativeInfinity).ThenBy(c => c.Id).ToList(),
            ComprasOrden.Recientes => l
                .OrderByDescending(c => estado == "comprado" ? c.CompradoEl ?? "" : "", StringComparer.Ordinal)
                .ThenByDescending(c => c.Id).ToList(),
            _ => l.OrderBy(c => PesoPrioridad(c.Prioridad)).ThenBy(c => c.Posicion).ThenBy(c => c.Id).ToList(),
        };
    }

    /// <summary>Las carpetas que cuelgan de <c>id</c> (él incluido).</summary>
    public static HashSet<int> IdsDentro(IReadOnlyList<ComprasCarpeta> carpetas, int id)
    {
        var ids = new HashSet<int> { id };
        var crecio = true;
        while (crecio)
        {
            crecio = false;
            foreach (var c in carpetas)
            {
                if (c.PadreId is int p && ids.Contains(p) && ids.Add(c.Id)) crecio = true;
            }
        }
        return ids;
    }

    /// <summary>Las carpetas en orden de árbol, sin <c>excluir</c> ni lo que cuelga de ella (para elegir destino).</summary>
    public static List<ComprasCarpeta> Destinos(IReadOnlyList<ComprasCarpeta> carpetas, int? excluir = null)
    {
        if (excluir is not int e) return carpetas.ToList();
        var fuera = IdsDentro(carpetas, e);
        return carpetas.Where(c => !fuera.Contains(c.Id)).ToList();
    }

    /// <summary>Total pendiente de todas las carpetas de primer nivel, por moneda.</summary>
    public static Dictionary<string, double> TotalGlobal(IEnumerable<ComprasCarpeta> carpetas)
    {
        var t = new Dictionary<string, double>();
        foreach (var c in carpetas.Where(c => c.PadreId is null))
            foreach (var (m, v) in c.TotalPendiente)
                t[m] = (t.TryGetValue(m, out var a) ? a : 0) + v;
        return t;
    }
}

public static class ComprasFormato
{
    /// <summary>«29,95 €», «1.200 €» o «50 USD» según la moneda; sin decimales si es redondo.</summary>
    public static string Dinero(double n, string moneda = "EUR")
    {
        var cifra = n % 1 == 0 ? FormatoFCO.Decimales(n, 0) : FormatoFCO.Decimales(n, 2);
        var m = moneda.ToUpperInvariant();
        return cifra + " " + (m == "EUR" || m.Length == 0 ? "€" : m);
    }

    /// <summary>«120 € + 40 USD» o vacío si no hay nada.</summary>
    public static string Totales(IReadOnlyDictionary<string, double> t) =>
        string.Join(" + ", t.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => Dinero(t[k], k)));
}

/// <summary>Los datos de una cosa al crearla o editarla. El precio, lo pagado y la fecha se mandan siempre (null = borrarlo).</summary>
public sealed record ComprasCosaForm
{
    public int CarpetaId { get; init; }
    public string Nombre { get; init; } = "";
    public string Enlace { get; init; } = "";
    public string Tienda { get; init; } = "";
    public double? Precio { get; init; }
    public string Moneda { get; init; } = "EUR";
    public int Cantidad { get; init; } = 1;
    public string Variante { get; init; } = "";
    public string Prioridad { get; init; } = "normal";
    public string Nota { get; init; } = "";
    public string Imagen { get; init; } = "";
    /// <summary>null = no cambia (al crear, siempre «pendiente»).</summary>
    public string? Estado { get; init; }
    public double? Pagado { get; init; }
    public string? CompradoEl { get; init; }

    /// <summary>El cuerpo de la petición: «precio» va siempre (null = borrarlo); «pagado» y «comprado_el» solo al marcar «comprado».</summary>
    public Dictionary<string, object?> ACuerpo()
    {
        var d = new Dictionary<string, object?>
        {
            ["carpeta_id"] = CarpetaId,
            ["nombre"] = Nombre,
            ["enlace"] = Enlace,
            ["tienda"] = Tienda,
            ["precio"] = Precio,
            ["moneda"] = Moneda,
            ["cantidad"] = Cantidad,
            ["variante"] = Variante,
            ["prioridad"] = Prioridad,
            ["nota"] = Nota,
            ["imagen"] = Imagen,
        };
        if (Estado is not null) d["estado"] = Estado;
        if (Estado == "comprado")
        {
            d["pagado"] = Pagado;
            if (CompradoEl is not null) d["comprado_el"] = CompradoEl;
        }
        return d;
    }
}

/// <summary>Las llamadas de Compras a la API.</summary>
public static class ComprasApi
{
    public static Task<ComprasDatos> ComprasDatosAsync(this ApiClient c, CancellationToken ct = default) =>
        c.SendAsync<ComprasDatos>(HttpMethod.Get, "/api/v1/me/compras", ct: ct);

    /// <summary>Lee del enlace el nombre, precio e imagen que publica la tienda (solo administrador).</summary>
    public static Task<ComprasEnlace> ComprasLeerEnlaceAsync(this ApiClient c, string url, CancellationToken ct = default) =>
        c.SendAsync<ComprasEnlace>(HttpMethod.Post, "/api/v1/me/compras/enlace",
            body: new Dictionary<string, object?> { ["enlace"] = url }, ct: ct);

    private static Dictionary<string, object?> CuerpoCarpeta(string nombre, int? padreId, string icono, string color) =>
        new() { ["nombre"] = nombre, ["padre_id"] = padreId, ["icono"] = icono, ["color"] = color };

    public static Task ComprasNuevaCarpetaAsync(this ApiClient c, string nombre, int? padreId, string icono, string color, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Post, "/api/v1/me/compras/carpetas", body: CuerpoCarpeta(nombre, padreId, icono, color), ct: ct);

    public static Task ComprasEditarCarpetaAsync(this ApiClient c, int id, string nombre, int? padreId, string icono, string color, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Patch, $"/api/v1/me/compras/carpetas/{id}", body: CuerpoCarpeta(nombre, padreId, icono, color), ct: ct);

    /// <summary>Si tiene algo dentro hay que decir <c>moverA</c> (otra carpeta) o <c>borrarTodo</c>.</summary>
    public static Task ComprasBorrarCarpetaAsync(this ApiClient c, int id, int? moverA = null, bool borrarTodo = false, CancellationToken ct = default)
    {
        var q = new List<KeyValuePair<string, string>>();
        if (moverA is int m) q.Add(new("mover_a", m.ToString()));
        if (borrarTodo) q.Add(new("borrar_todo", "true"));
        return c.DataAsync(HttpMethod.Delete, $"/api/v1/me/compras/carpetas/{id}", q, ct: ct);
    }

    public static Task ComprasNuevaCosaAsync(this ApiClient c, ComprasCosaForm f, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Post, "/api/v1/me/compras/cosas", body: f.ACuerpo(), ct: ct);

    public static Task ComprasEditarCosaAsync(this ApiClient c, int id, ComprasCosaForm f, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Patch, $"/api/v1/me/compras/cosas/{id}", body: f.ACuerpo(), ct: ct);

    public static Task ComprasCambiarEstadoAsync(this ApiClient c, int id, string estado, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Patch, $"/api/v1/me/compras/cosas/{id}", body: new Dictionary<string, object?> { ["estado"] = estado }, ct: ct);

    public static Task ComprasBorrarCosaAsync(this ApiClient c, int id, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Delete, $"/api/v1/me/compras/cosas/{id}", ct: ct);

    /// <summary>Los bytes de la foto de una cosa (hace falta el token, por eso no sirve una dirección sin más).</summary>
    public static Task<byte[]> ComprasImagenAsync(this ApiClient c, string nombre, CancellationToken ct = default) =>
        c.DataAsync(HttpMethod.Get, "/api/v1/me/compras/imagen/" + Uri.EscapeDataString(nombre), ct: ct);
}
