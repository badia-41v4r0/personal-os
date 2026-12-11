namespace PersonalOS.Core;

public sealed class ServerAddressException : Exception
{
    public ServerAddressException(string message) : base(message) { }
}

public static class ServerAddress
{
    /// <summary>Deja la dirección en <c>esquema://host[:puerto]</c> (sin barra final ni ruta). Sin esquema, se usa https.</summary>
    public static Uri Normalize(string? entrada)
    {
        var s = (entrada ?? "").Trim();
        if (s.Length == 0) throw new ServerAddressException("Escribe la dirección de tu servidor.");
        if (!s.Contains("://")) s = "https://" + s;
        if (!Uri.TryCreate(s, UriKind.Absolute, out var u)
            || string.IsNullOrEmpty(u.Host)
            || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps))
            throw new ServerAddressException("Esa dirección no parece válida. Ejemplo: https://jarvis.tu-red.ts.net");
        var puerto = u.IsDefaultPort ? "" : ":" + u.Port;
        return new Uri($"{u.Scheme}://{u.Host}{puerto}");
    }

    /// <summary>La dirección como texto, sin la barra final que añade <see cref="Uri"/>.</summary>
    public static string Texto(Uri u) => u.GetLeftPart(UriPartial.Authority).TrimEnd('/');

    /// <summary>La URL del WebSocket de eventos (<c>wss://…/api/v1/ws?after=N</c>).</summary>
    public static Uri WebSocketUrl(Uri baseUrl, int after)
    {
        var esquema = baseUrl.Scheme == Uri.UriSchemeHttp ? "ws" : "wss";
        var puerto = baseUrl.IsDefaultPort ? "" : ":" + baseUrl.Port;
        return new Uri($"{esquema}://{baseUrl.Host}{puerto}/api/v1/ws?after={Math.Max(after, 0)}");
    }

    /// <summary>Une el servidor con una ruta que devuelve el servidor (p. ej. la del puente).</summary>
    public static Uri? Resolve(Uri baseUrl, string path)
    {
        var s = Texto(baseUrl) + (path.StartsWith('/') ? path : "/" + path);
        return Uri.TryCreate(s, UriKind.Absolute, out var u) ? u : null;
    }
}
