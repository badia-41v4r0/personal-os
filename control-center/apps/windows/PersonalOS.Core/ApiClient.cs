using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PersonalOS.Core;

public enum ApiErrorKind { NoAutorizado, Http, Red, RespuestaInvalida, UrlInvalida }

public sealed class ApiException : Exception
{
    public ApiErrorKind Kind { get; }
    public int Status { get; }

    public ApiException(ApiErrorKind kind, string message, int status = 0, Exception? inner = null) : base(message, inner)
    {
        Kind = kind;
        Status = status;
    }

    /// <summary>401: credenciales o código incorrectos, o sesión caducada/revocada.</summary>
    public bool EsNoAutorizado => Kind == ApiErrorKind.NoAutorizado;
}

public static class JsonOpts
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}

/// <summary>Cliente de la API REST. Cada petición lleva <c>Authorization: Bearer &lt;token&gt;</c> (sin cookies ni CSRF).</summary>
public sealed partial class ApiClient
{
    public const int ApiSoportada = 1;

    public Uri BaseUrl { get; }
    public string? Token { get; }
    private readonly HttpClient _http;

    public ApiClient(Uri baseUrl, string? token = null, HttpClient? http = null)
    {
        BaseUrl = baseUrl;
        Token = token;
        _http = http ?? Compartido;
    }

    private static readonly HttpClient Compartido = new() { Timeout = TimeSpan.FromSeconds(30) };

    // ---- Construcción de peticiones ----

    public static Uri? BuildUrl(Uri baseUrl, string path, IEnumerable<KeyValuePair<string, string>>? query = null)
    {
        var s = ServerAddress.Texto(baseUrl).TrimEnd('/') + (path.StartsWith('/') ? path : "/" + path);
        var q = query?.ToList();
        if (q is { Count: > 0 })
            s += "?" + string.Join("&", q.Select(p => Uri.EscapeDataString(p.Key) + "=" + Uri.EscapeDataString(p.Value)));
        return Uri.TryCreate(s, UriKind.Absolute, out var u) ? u : null;
    }

    public HttpRequestMessage MakeRequest(HttpMethod method, string path,
        IEnumerable<KeyValuePair<string, string>>? query = null, object? body = null)
    {
        var url = BuildUrl(BaseUrl, path, query) ?? throw new ApiException(ApiErrorKind.UrlInvalida, "La dirección del servidor no es válida.");
        var r = new HttpRequestMessage(method, url);
        r.Headers.TryAddWithoutValidation("Accept", "application/json");
        if (Token is not null) r.Headers.TryAddWithoutValidation("Authorization", "Bearer " + Token);
        if (body is not null)
            r.Content = new StringContent(JsonSerializer.Serialize(body, JsonOpts.Options), Encoding.UTF8, "application/json");
        return r;
    }

    // ---- Envío ----

    public async Task<byte[]> DataAsync(HttpMethod method, string path, IEnumerable<KeyValuePair<string, string>>? query = null,
        object? body = null, CancellationToken ct = default)
    {
        using var req = MakeRequest(method, path, query, body);
        HttpResponseMessage resp;
        try
        {
            resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException)
        {
            throw new ApiException(ApiErrorKind.Red, "No se pudo conectar con el servidor: " + e.Message, 0, e);
        }
        using (resp)
        {
            var datos = await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            var status = (int)resp.StatusCode;
            if (status is < 200 or >= 300)
            {
                var msg = MensajeDeError(datos, status);
                if (resp.StatusCode == HttpStatusCode.Unauthorized) throw new ApiException(ApiErrorKind.NoAutorizado, msg, status);
                throw new ApiException(ApiErrorKind.Http, msg, status);
            }
            return datos;
        }
    }

    public async Task<T> SendAsync<T>(HttpMethod method, string path, IEnumerable<KeyValuePair<string, string>>? query = null,
        object? body = null, CancellationToken ct = default)
    {
        var datos = await DataAsync(method, path, query, body, ct).ConfigureAwait(false);
        try
        {
            return JsonSerializer.Deserialize<T>(datos, JsonOpts.Options)
                   ?? throw new JsonException("respuesta vacía");
        }
        catch (JsonException e)
        {
            throw new ApiException(ApiErrorKind.RespuestaInvalida, $"Respuesta inesperada del servidor ({path}: {e.Message}).", 0, e);
        }
    }

    /// <summary>El <c>detail</c> de FastAPI: un texto, o una lista de errores de validación.</summary>
    public static string MensajeDeError(byte[] datos, int status)
    {
        try
        {
            var v = JsonSerializer.Deserialize<JsonAny>(datos, JsonOpts.Options);
            var detalle = v?["detail"];
            if (detalle is not null)
            {
                if (detalle.Kind == JsonValueKind.String && !string.IsNullOrEmpty(detalle.StringValue)) return detalle.StringValue!;
                if (detalle.ArrayValue is { } lista)
                {
                    var msgs = lista.Select(x => x["msg"]?.StringValue).Where(m => !string.IsNullOrEmpty(m)).ToList();
                    if (msgs.Count > 0) return string.Join(" ", msgs);
                }
            }
        }
        catch (JsonException) { }
        return status switch
        {
            401 => "Sesión no válida.",
            403 => "Tu cuenta no tiene permiso para hacer esto.",
            404 => "No se ha encontrado.",
            409 => "Ahora mismo no se puede: inténtalo de nuevo en un momento.",
            422 => "Datos no válidos.",
            >= 500 and <= 599 => $"El servidor ha tenido un problema ({status}).",
            _ => $"Error {status}.",
        };
    }

    private static KeyValuePair<string, string> Q(string k, string v) => new(k, v);

    // ---- Emparejamiento (sin token) ----

    /// <summary>Comprueba que la dirección es un Personal OS y que habla una versión de API que la app entiende.</summary>
    public async Task<ServerInfo> InfoAsync(CancellationToken ct = default)
    {
        var i = await SendAsync<ServerInfo>(HttpMethod.Get, "/api/v1/info", ct: ct);
        if (i.Producto != "Personal OS")
            throw new ApiException(ApiErrorKind.RespuestaInvalida, "Respuesta inesperada del servidor (esa dirección no es un Personal OS).");
        if (i.Api != ApiSoportada)
            throw new ApiException(ApiErrorKind.RespuestaInvalida,
                $"Respuesta inesperada del servidor (el servidor usa la API {i.Api} y esta app entiende la {ApiSoportada}: actualiza la app o el servidor).");
        return i;
    }

    public Task<PairingResult> CanjearAsync(string codigo, string dispositivo, CancellationToken ct = default) =>
        SendAsync<PairingResult>(HttpMethod.Post, "/api/v1/auth/app/canjear", body: new Dictionary<string, object?>
        {
            ["codigo"] = codigo.Trim(),
            ["device_name"] = dispositivo,
            ["platform"] = "windows",
        }, ct: ct);

    public Task<PairingResult> LoginAsync(string usuario, string contrasena, string dispositivo, CancellationToken ct = default) =>
        SendAsync<PairingResult>(HttpMethod.Post, "/api/v1/auth/app/login", body: new Dictionary<string, object?>
        {
            ["username"] = usuario,
            ["password"] = contrasena,
            ["device_name"] = dispositivo,
            ["platform"] = "windows",
        }, ct: ct);

    public Task<PuenteResult> PuenteAsync(string ruta, CancellationToken ct = default) =>
        SendAsync<PuenteResult>(HttpMethod.Post, "/api/v1/auth/app/puente", body: new Dictionary<string, object?> { ["ruta"] = ruta }, ct: ct);

    public Task<List<Dispositivo>> DispositivosAsync(CancellationToken ct = default) =>
        SendAsync<List<Dispositivo>>(HttpMethod.Get, "/api/v1/auth/dispositivos", ct: ct);

    public Task CerrarSesionAsync(int dispositivo, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Delete, $"/api/v1/auth/dispositivos/{dispositivo}", ct: ct);

    /// <summary>Último id de evento: para escuchar solo lo nuevo desde ahora.</summary>
    public async Task<int> CursorEventosAsync(CancellationToken ct = default)
    {
        var v = await SendAsync<JsonAny>(HttpMethod.Get, "/api/v1/events/cursor", ct: ct);
        return v["id"]?.IntValue ?? 0;
    }

    // ---- Portada y resumen ----

    public Task<HomeResponse> HomeAsync(CancellationToken ct = default) => SendAsync<HomeResponse>(HttpMethod.Get, "/api/v1/home", ct: ct);
    public Task<ResumenResponse> ResumenAsync(CancellationToken ct = default) => SendAsync<ResumenResponse>(HttpMethod.Get, "/api/v1/resumen", ct: ct);
    public Task<Instancia> InstanciaAsync(CancellationToken ct = default) => SendAsync<Instancia>(HttpMethod.Get, "/api/v1/instancia", ct: ct);

    // ---- Jarvis ----

    public Task<List<Conversacion>> ConversacionesAsync(string asistente = "jarvis", int limit = 60, CancellationToken ct = default) =>
        SendAsync<List<Conversacion>>(HttpMethod.Get, "/api/v1/conversaciones",
            new[] { Q("asistente", asistente), Q("limit", limit.ToString()) }, ct: ct);

    public Task<Conversacion> CrearConversacionAsync(string asistente = "jarvis", string texto = "", CancellationToken ct = default) =>
        SendAsync<Conversacion>(HttpMethod.Post, "/api/v1/conversaciones",
            body: new Dictionary<string, object?> { ["asistente"] = asistente, ["texto"] = texto }, ct: ct);

    public Task<ConversacionDetalle> ConversacionAsync(string id, CancellationToken ct = default) =>
        SendAsync<ConversacionDetalle>(HttpMethod.Get, $"/api/v1/conversaciones/{Uri.EscapeDataString(id)}", ct: ct);

    public Task<EnvioResult> EnviarAsync(string conversacion, string texto, CancellationToken ct = default) =>
        SendAsync<EnvioResult>(HttpMethod.Post, $"/api/v1/conversaciones/{Uri.EscapeDataString(conversacion)}/mensajes",
            body: new Dictionary<string, object?> { ["texto"] = texto }, ct: ct);

    public Task InterrumpirAsync(string conversacion, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, $"/api/v1/conversaciones/{Uri.EscapeDataString(conversacion)}/interrumpir", ct: ct);

    public Task<List<Encargo>> EncargosAsync(string conversacion, CancellationToken ct = default) =>
        SendAsync<List<Encargo>>(HttpMethod.Get, $"/api/v1/conversaciones/{Uri.EscapeDataString(conversacion)}/encargos", ct: ct);

    public Task<EncargoDetalle> EncargoAsync(string conversacion, string encargo, CancellationToken ct = default) =>
        SendAsync<EncargoDetalle>(HttpMethod.Get,
            $"/api/v1/conversaciones/{Uri.EscapeDataString(conversacion)}/encargos/{Uri.EscapeDataString(encargo)}", ct: ct);

    public Task<SubagentesResponse> SubagentesAsync(CancellationToken ct = default) =>
        SendAsync<SubagentesResponse>(HttpMethod.Get, "/api/v1/subagentes", ct: ct);

    // ---- Bandeja ----

    public Task<List<Notificacion>> NotificacionesAsync(int limit = 100, CancellationToken ct = default) =>
        SendAsync<List<Notificacion>>(HttpMethod.Get, "/api/v1/notifications", new[] { Q("limit", limit.ToString()) }, ct: ct);

    public Task<ContadorAvisos> ContarAvisosAsync(CancellationToken ct = default) =>
        SendAsync<ContadorAvisos>(HttpMethod.Get, "/api/v1/notifications/count", ct: ct);

    public Task MarcarLeidaAsync(int id, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, $"/api/v1/notifications/{id}/read", ct: ct);

    public Task MarcarTodasLeidasAsync(CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, "/api/v1/notifications/read-all", ct: ct);

    public Task<List<Accion>> AccionesAsync(string? estado = "pending", int limit = 100, CancellationToken ct = default)
    {
        var q = new List<KeyValuePair<string, string>> { Q("limit", limit.ToString()) };
        if (estado is not null) q.Add(Q("estado", estado));
        return SendAsync<List<Accion>>(HttpMethod.Get, "/api/v1/actions", q, ct: ct);
    }

    public Task DecidirAsync(Accion accion, bool aprobar, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, $"/api/v1/actions/{Uri.EscapeDataString(accion.Id)}/decide",
            body: new Dictionary<string, object?> { ["aprobar"] = aprobar, ["hash"] = accion.Hash ?? "" }, ct: ct);

    // ---- Agenda y tareas ----

    public Task<AgendaResponse> AgendaAsync(int dias = 7, bool refrescar = false, CancellationToken ct = default)
    {
        var q = new List<KeyValuePair<string, string>> { Q("dias", dias.ToString()) };
        if (refrescar) q.Add(Q("refresh", "true"));
        return SendAsync<AgendaResponse>(HttpMethod.Get, "/api/v1/agenda", q, ct: ct);
    }

    public Task<TareasResponse> TareasAsync(CancellationToken ct = default) =>
        SendAsync<TareasResponse>(HttpMethod.Get, "/api/v1/tasks", ct: ct);

    public Task NuevaTareaAsync(string texto, string? fecha, string area = "personal", CancellationToken ct = default)
    {
        var b = new Dictionary<string, object?> { ["texto"] = texto, ["area"] = area };
        if (fecha is not null) b["fecha"] = fecha;
        return DataAsync(HttpMethod.Post, "/api/v1/tasks", body: b, ct: ct);
    }

    public Task MarcarTareaAsync(string texto, bool hecho, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, "/api/v1/tasks/done", body: new Dictionary<string, object?> { ["texto"] = texto, ["hecho"] = hecho }, ct: ct);
}
