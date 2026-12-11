namespace PersonalOS.Core;

/// <summary>A dónde lleva un enlace (<c>personalos://abrir?ruta=/bandeja/&amp;aviso=123</c>) o la ruta de un aviso.</summary>
public abstract record DeepLinkTarget
{
    public sealed record Inicio : DeepLinkTarget;
    public sealed record Bandeja(int? Aviso = null) : DeepLinkTarget;
    public sealed record Agenda : DeepLinkTarget;
    public sealed record Jarvis(string? Conversacion = null) : DeepLinkTarget;
    public sealed record Area(string Ruta) : DeepLinkTarget;
}

public static class DeepLink
{
    public const string Scheme = "personalos";

    /// <summary>Interpreta <c>personalos://abrir?ruta=…&amp;aviso=…</c>. Devuelve null si no es un enlace de la app.</summary>
    public static DeepLinkTarget? Parse(Uri url)
    {
        if (!url.IsAbsoluteUri || !string.Equals(url.Scheme, Scheme, StringComparison.OrdinalIgnoreCase)) return null;
        var destino = url.Host.ToLowerInvariant();
        if (destino != "abrir" && destino.Length != 0) return null;
        var q = Query(url.Query);
        var ruta = q.GetValueOrDefault("ruta") ?? "/";
        int? aviso = q.TryGetValue("aviso", out var a) && int.TryParse(a, out var n) ? n : null;
        return Target(ruta, aviso);
    }

    public static DeepLinkTarget? Parse(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) ? Parse(u) : null;

    /// <summary>La pantalla nativa que corresponde a una ruta del panel; lo que no tiene pantalla nativa va al panel web.</summary>
    public static DeepLinkTarget Target(string ruta, int? aviso = null)
    {
        var limpia = ruta.Trim();
        var i = limpia.IndexOfAny(new[] { '?', '#' });
        if (i >= 0) limpia = limpia[..i];
        if (!limpia.StartsWith('/') || limpia.StartsWith("//")) limpia = "/";
        var partes = limpia.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length == 0) return new DeepLinkTarget.Inicio();
        return partes[0] switch
        {
            "bandeja" => new DeepLinkTarget.Bandeja(aviso),
            "agenda" or "tareas" => new DeepLinkTarget.Agenda(),
            "conversaciones" => new DeepLinkTarget.Jarvis(partes.Length > 1 ? partes[1] : null),
            _ => new DeepLinkTarget.Area(limpia),
        };
    }

    /// <summary>El enlace que representa una ruta.</summary>
    public static Uri Url(string ruta, int? aviso = null)
    {
        var s = $"{Scheme}://abrir?ruta={Uri.EscapeDataString(ruta)}";
        if (aviso is int a) s += $"&aviso={a}";
        return new Uri(s);
    }

    private static Dictionary<string, string> Query(string q)
    {
        var d = new Dictionary<string, string>();
        foreach (var par in q.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = par.Split('=', 2);
            var k = Uri.UnescapeDataString(kv[0]);
            if (!d.ContainsKey(k)) d[k] = kv.Length > 1 ? Uri.UnescapeDataString(kv[1].Replace('+', ' ')) : "";
        }
        return d;
    }
}
