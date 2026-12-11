using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;

namespace PersonalOS.Core;

/// <summary>Un marco del WebSocket: <c>{id, ts, type, source, payload}</c>. Los efímeros (streaming) llevan id 0 y los de
/// «sigo aquí» solo <c>{type: "ping"}</c>.</summary>
public sealed record RealtimeEvent
{
    [JsonPropertyName("id")] public int? Id { get; init; }
    [JsonPropertyName("ts")] public string? Ts { get; init; }
    [JsonPropertyName("type")] public string Type { get; init; } = "";
    [JsonPropertyName("source")] public string? Source { get; init; }
    [JsonPropertyName("payload")] public JsonAny? Payload { get; init; }

    public static RealtimeEvent? Decode(ReadOnlySpan<byte> data)
    {
        try { return JsonSerializer.Deserialize<RealtimeEvent>(data, JsonOpts.Options); }
        catch (JsonException) { return null; }
    }

    public static RealtimeEvent? Decode(string json) => Decode(System.Text.Encoding.UTF8.GetBytes(json));

    /// <summary>El evento ya con forma.</summary>
    public LiveEvent Live()
    {
        var p = Payload;
        string S(string k) => p?[k]?.StringValue ?? "";
        switch (Type)
        {
            case "session.delta":
                return new LiveEvent.Texto(S("session_id"), S("run_id"), S("text"));
            case "session.tool":
                return new LiveEvent.Herramienta(S("session_id"), S("run_id"), S("tool"), S("input"));
            case "run.queued": return new LiveEvent.Turno(EstadoTurno.EnCola, S("run_id"), S("session_id"));
            case "run.started": return new LiveEvent.Turno(EstadoTurno.Empezado, S("run_id"), S("session_id"));
            case "run.finished": return new LiveEvent.Turno(EstadoTurno.Terminado, S("run_id"), S("session_id"));
            case "run.interrupted": return new LiveEvent.Turno(EstadoTurno.Interrumpido, S("run_id"), S("session_id"));
            case "delegacion.changed":
                return new LiveEvent.Encargo(S("id"), S("session_id"), S("estado"), S("asistente"));
            case "notification.created":
                return new LiveEvent.Aviso(new AvisoEnVivo(
                    p?["id"]?.IntValue ?? 0,
                    p?["level"]?.StringValue ?? "info",
                    p?["title"]?.StringValue ?? "Aviso",
                    S("body"),
                    p?["url"]?.StringValue ?? "/"));
            case "config.changed":
                return new LiveEvent.Configuracion();
            default:
                return new LiveEvent.Otro(Type);
        }
    }
}

public sealed record AvisoEnVivo(int Id, string Level, string Title, string Body, string Url);

public enum EstadoTurno { EnCola, Empezado, Terminado, Interrumpido }

/// <summary>Los eventos que le importan a la app.</summary>
public abstract record LiveEvent
{
    public sealed record Texto(string SessionId, string RunId, string Contenido) : LiveEvent;
    public sealed record Herramienta(string SessionId, string RunId, string Nombre, string Entrada) : LiveEvent;
    public sealed record Turno(EstadoTurno Estado, string RunId, string SessionId) : LiveEvent;
    public sealed record Encargo(string Id, string SessionId, string Estado, string Asistente) : LiveEvent;
    public sealed record Aviso(AvisoEnVivo Valor) : LiveEvent;
    public sealed record Configuracion : LiveEvent;
    public sealed record Otro(string Tipo) : LiveEvent;
}

public abstract record RealtimeMessage
{
    public sealed record Evento(RealtimeEvent Valor) : RealtimeMessage;
    public sealed record Conectado(bool Ok) : RealtimeMessage;
}

/// <summary>Conexión al WebSocket con reconexión (espera creciente) que reanuda desde el último evento recibido.</summary>
public sealed class RealtimeClient : IDisposable
{
    private readonly Uri _baseUrl;
    private readonly string _token;
    private int _ultimoId;
    private CancellationTokenSource? _cts;

    public RealtimeClient(Uri baseUrl, string token, int ultimoId = 0)
    {
        _baseUrl = baseUrl;
        _token = token;
        _ultimoId = ultimoId;
    }

    public int UltimoEvento => Volatile.Read(ref _ultimoId);

    private void Recordar(int id)
    {
        int actual;
        while (id > (actual = Volatile.Read(ref _ultimoId)))
            if (Interlocked.CompareExchange(ref _ultimoId, id, actual) == actual) break;
    }

    public void Stop()
    {
        var c = Interlocked.Exchange(ref _cts, null);
        c?.Cancel();
        c?.Dispose();
    }

    public void Dispose() => Stop();

    /// <summary>Empieza a escuchar. El canal se cierra al llamar a <see cref="Stop"/>.</summary>
    public ChannelReader<RealtimeMessage> Start()
    {
        Stop();
        var canal = Channel.CreateUnbounded<RealtimeMessage>();
        var cts = new CancellationTokenSource();
        _cts = cts;
        var ct = cts.Token;
        _ = Task.Run(async () =>
        {
            var espera = 1;
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var hubo = await SesionDeEscuchaAsync(canal.Writer, ct).ConfigureAwait(false);
                    if (ct.IsCancellationRequested) break;
                    await canal.Writer.WriteAsync(new RealtimeMessage.Conectado(false), ct).ConfigureAwait(false);
                    espera = hubo ? 1 : Math.Min(espera * 2, 30);
                    await Task.Delay(TimeSpan.FromSeconds(espera), ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { }
            finally { canal.Writer.TryComplete(); }
        }, ct);
        return canal.Reader;
    }

    /// <summary>Una conexión hasta que se cae. Devuelve si llegó a conectar (para reiniciar la espera).</summary>
    private async Task<bool> SesionDeEscuchaAsync(ChannelWriter<RealtimeMessage> salida, CancellationToken ct)
    {
        var url = ServerAddress.WebSocketUrl(_baseUrl, UltimoEvento);
        using var ws = new ClientWebSocket();
        ws.Options.SetRequestHeader("Authorization", "Bearer " + _token);
        ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
        try
        {
            await ws.ConnectAsync(url, ct).ConfigureAwait(false);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return false;
        }
        await salida.WriteAsync(new RealtimeMessage.Conectado(true), ct).ConfigureAwait(false);
        var buffer = new byte[16 * 1024];
        try
        {
            while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult r;
                do
                {
                    r = await ws.ReceiveAsync(buffer, ct).ConfigureAwait(false);
                    if (r.MessageType == WebSocketMessageType.Close) return true;
                    ms.Write(buffer, 0, r.Count);
                } while (!r.EndOfMessage);
                var ev = RealtimeEvent.Decode(ms.ToArray());
                if (ev is null || ev.Type == "ping") continue;
                if (ev.Id is int id && id > 0) Recordar(id);
                await salida.WriteAsync(new RealtimeMessage.Evento(ev), ct).ConfigureAwait(false);
            }
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Se cayó la conexión: el bucle de fuera reconecta.
        }
        return true;
    }
}
