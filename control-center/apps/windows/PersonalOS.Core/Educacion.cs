using System.Globalization;
using System.Text.Json.Serialization;

namespace PersonalOS.Core;

// Educación (`/api/v1/education/…`, `/api/v1/me/education`). Casi todo es opcional: la app no debe romperse porque el
// servidor añada o quite un campo.

public sealed record EduSiguiente
{
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("fecha")] public string? Fecha { get; init; }
    [JsonPropertyName("hora")] public string? Hora { get; init; }
    [JsonPropertyName("dias")] public int? Dias { get; init; }
}

public sealed record EduAsignatura
{
    [JsonPropertyName("codigo")] public string Codigo { get; init; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("creditos")] public double? Creditos { get; init; }
    [JsonPropertyName("nota_actual")] public string? NotaActual { get; init; }
    [JsonPropertyName("estado")] public string? Estado { get; init; }
    [JsonPropertyName("formula")] public string? Formula { get; init; }
    [JsonPropertyName("minimos")] public string? Minimos { get; init; }
    /// <summary>«verde», «ambar» o «rojo».</summary>
    [JsonPropertyName("semaforo")] public string? Semaforo { get; init; }
    [JsonPropertyName("siguiente")] public EduSiguiente? Siguiente { get; init; }
    [JsonPropertyName("pendientes")] public int? Pendientes { get; init; }
    [JsonPropertyName("atrasadas")] public int? Atrasadas { get; init; }
    [JsonPropertyName("bloques_hechos")] public int? BloquesHechos { get; init; }
    [JsonPropertyName("bloques_pasados")] public int? BloquesPasados { get; init; }
    [JsonPropertyName("bloques_futuros")] public int? BloquesFuturos { get; init; }
    [JsonPropertyName("tarjetas_hoy")] public int? TarjetasHoy { get; init; }
}

public sealed record EduProgreso
{
    [JsonPropertyName("avisos")] public int? Avisos { get; init; }
    [JsonPropertyName("ejemplos_avisos")] public List<string>? EjemplosAvisos { get; init; }
    [JsonPropertyName("planificados_hasta_hoy")] public int? PlanificadosHastaHoy { get; init; }
    [JsonPropertyName("hechos")] public int? Hechos { get; init; }
    [JsonPropertyName("restantes")] public int? Restantes { get; init; }
    [JsonPropertyName("capacidad")] public int? Capacidad { get; init; }
    [JsonPropertyName("margen")] public int? Margen { get; init; }
    [JsonPropertyName("fin")] public string? Fin { get; init; }
    /// <summary>«ok», «justo» o «no_cabe».</summary>
    [JsonPropertyName("estado")] public string? Estado { get; init; }
}

public sealed record EduSemana
{
    [JsonPropertyName("semana")] public string Semana { get; init; } = "";
    [JsonPropertyName("planificadas_h")] public double? PlanificadasH { get; init; }
    [JsonPropertyName("capacidad_h")] public double? CapacidadH { get; init; }
    [JsonPropertyName("reales_h")] public double? RealesH { get; init; }
    [JsonPropertyName("actual")] public bool? Actual { get; init; }
}

public sealed record EduTiempo
{
    [JsonPropertyName("sesiones")] public int? Sesiones { get; init; }
    [JsonPropertyName("horas")] public double? Horas { get; init; }
    [JsonPropertyName("media_min")] public double? MediaMin { get; init; }
    [JsonPropertyName("plan_min")] public int? PlanMin { get; init; }
}

/// <summary><c>GET /education/overview</c>.</summary>
public sealed record EduResumen
{
    [JsonPropertyName("hoy")] public string? Hoy { get; init; }
    [JsonPropertyName("asignaturas")] public List<EduAsignatura>? Asignaturas { get; init; }
    [JsonPropertyName("progreso")] public EduProgreso? Progreso { get; init; }
    [JsonPropertyName("carga")] public List<EduSemana>? Carga { get; init; }
    [JsonPropertyName("tiempo")] public EduTiempo? Tiempo { get; init; }
    [JsonPropertyName("canvas_nuevos")] public int? CanvasNuevos { get; init; }
}

// ---- Lo marcable de hoy (GET /me/education) ----

/// <summary>Un bloque de hoy o un objetivo de la semana.</summary>
public sealed record EduItem
{
    [JsonPropertyName("clave")] public string Clave { get; init; } = "";
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("hecho")] public bool? Hecho { get; init; }
}

public sealed record EduEntregaCheck
{
    [JsonPropertyName("clave")] public string Clave { get; init; } = "";
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("fecha")] public string? Fecha { get; init; }
    [JsonPropertyName("hora")] public string? Hora { get; init; }
    [JsonPropertyName("hecho")] public bool? Hecho { get; init; }
    [JsonPropertyName("atrasada")] public bool? Atrasada { get; init; }
}

public sealed record EduTareaUni
{
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("fecha")] public string? Fecha { get; init; }
    [JsonPropertyName("atrasada")] public bool? Atrasada { get; init; }
}

public sealed record EduHoy
{
    [JsonPropertyName("entregas")] public List<EduEntregaCheck>? Entregas { get; init; }
    [JsonPropertyName("bloques_hoy")] public List<EduItem>? BloquesHoy { get; init; }
    [JsonPropertyName("objetivos_semana")] public List<EduItem>? ObjetivosSemana { get; init; }
    [JsonPropertyName("tareas")] public List<EduTareaUni>? Tareas { get; init; }
}

// ---- Plan (GET /education/plan) ----

public sealed record EduBloque
{
    [JsonPropertyName("clave")] public string Clave { get; init; } = "";
    [JsonPropertyName("hora")] public string? Hora { get; init; }
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("asig")] public string? Asig { get; init; }
    [JsonPropertyName("hecho")] public bool? Hecho { get; init; }
}

public sealed record EduEntrega
{
    [JsonPropertyName("clave")] public string Clave { get; init; } = "";
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("hora")] public string? Hora { get; init; }
    [JsonPropertyName("asig")] public string? Asig { get; init; }
    [JsonPropertyName("hecha")] public bool? Hecha { get; init; }
    /// <summary>«sin_empezar», «en_curso», «revisando» o «entregada».</summary>
    [JsonPropertyName("estado")] public string? Estado { get; init; }
    [JsonPropertyName("dias")] public int? Dias { get; init; }

    /// <summary>La fecha («AAAA-MM-DD») va dentro de la clave: «entrega|2026-12-15|texto».</summary>
    [JsonIgnore]
    public string? Fecha
    {
        get
        {
            var partes = Clave.Split('|', 3);
            return partes.Length >= 2 ? partes[1] : null;
        }
    }
}

public sealed record EduDia
{
    [JsonPropertyName("dia")] public string Dia { get; init; } = "";
    [JsonPropertyName("bloques")] public List<EduBloque>? Bloques { get; init; }
    [JsonPropertyName("entregas")] public List<EduEntrega>? Entregas { get; init; }
}

public sealed record EduPlan
{
    [JsonPropertyName("desde")] public string? Desde { get; init; }
    [JsonPropertyName("dias")] public List<EduDia> Dias { get; init; } = new();
}

// ---- Cronómetro, Canvas y repaso ----

public sealed record EduTemporizador
{
    [JsonPropertyName("activo")] public bool Activo { get; init; }
    [JsonPropertyName("label")] public string? Label { get; init; }
    [JsonPropertyName("asignatura")] public string? Asignatura { get; init; }
    /// <summary>UTC sin zona («2026-12-11T09:30:00»).</summary>
    [JsonPropertyName("desde")] public string? Desde { get; init; }
    [JsonPropertyName("segundos")] public int? Segundos { get; init; }
}

public sealed record EduCambioCanvas
{
    [JsonPropertyName("id")] public int Id { get; init; }
    /// <summary>«nuevo», «movido» o «retirado».</summary>
    [JsonPropertyName("tipo")] public string Tipo { get; init; } = "";
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("antes")] public string? Antes { get; init; }
    [JsonPropertyName("ahora")] public string? Ahora { get; init; }
    [JsonPropertyName("visto")] public bool? Visto { get; init; }
}

public sealed record EduTarjeta
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("asignatura")] public string Asignatura { get; init; } = "";
    [JsonPropertyName("tipo")] public string? Tipo { get; init; }
    [JsonPropertyName("frente")] public string Frente { get; init; } = "";
    [JsonPropertyName("dorso")] public string Dorso { get; init; } = "";
    [JsonPropertyName("fuente")] public string? Fuente { get; init; }
}

public sealed record EduRetencion
{
    [JsonPropertyName("asig")] public string Asig { get; init; } = "";
    [JsonPropertyName("acierto")] public int? Acierto { get; init; }
    [JsonPropertyName("revisiones")] public int? Revisiones { get; init; }
}

public sealed record EduRepasoStats
{
    [JsonPropertyName("total")] public int? Total { get; init; }
    [JsonPropertyName("hoy")] public int? Hoy { get; init; }
    [JsonPropertyName("nuevas")] public int? Nuevas { get; init; }
    [JsonPropertyName("racha_dias")] public int? RachaDias { get; init; }
    [JsonPropertyName("retencion")] public List<EduRetencion>? Retencion { get; init; }
}

public sealed record EduReprogramado
{
    [JsonPropertyName("avisos")] public List<string>? Avisos { get; init; }
}

// ---- Textos y fechas (sin depender del idioma del equipo) ----

/// <summary>Fechas y textos de las pantallas de Carrera, Educación, Conocimiento y Proyectos, siempre en español.</summary>
public static class EduFechas
{
    private static readonly string[] Meses = { "ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic" };
    private static readonly string[] MesesLargos =
        { "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre" };
    // Indexados por DayOfWeek (domingo = 0).
    private static readonly string[] Dias = { "dom", "lun", "mar", "mié", "jue", "vie", "sáb" };
    private static readonly string[] DiasLargos = { "domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado" };

    private static bool Leer(string? clave, out DateTime dia)
    {
        dia = default;
        if (clave is null) return false;
        var p = clave.Split('-');
        if (p.Length != 3 || !int.TryParse(p[0], out var y) || !int.TryParse(p[1], out var m) || !int.TryParse(p[2], out var d)) return false;
        try { dia = new DateTime(y, m, d, 0, 0, 0, DateTimeKind.Unspecified); return true; }
        catch (ArgumentOutOfRangeException) { return false; }
    }

    /// <summary>«11 dic» a partir de «2026-12-11».</summary>
    public static string Corta(string? clave) =>
        Leer(clave, out var d) ? $"{d.Day} {Meses[d.Month - 1]}" : clave ?? "";

    /// <summary>«vie 11 dic».</summary>
    public static string ConDia(string? clave) =>
        Leer(clave, out var d) ? $"{Dias[(int)d.DayOfWeek]} {d.Day} {Meses[d.Month - 1]}" : clave ?? "";

    /// <summary>«Hoy», «Mañana», «Ayer» o «Viernes 11 de diciembre».</summary>
    public static string DiaRelativo(string? clave, DateTime? ahora = null)
    {
        if (!Leer(clave, out var d)) return clave ?? "";
        var hoy = (ahora ?? DateTime.Now).Date;
        if (d.Date == hoy) return "Hoy";
        if (d.Date == hoy.AddDays(1)) return "Mañana";
        if (d.Date == hoy.AddDays(-1)) return "Ayer";
        var t = $"{DiasLargos[(int)d.DayOfWeek]} {d.Day} de {MesesLargos[d.Month - 1]}";
        return char.ToUpperInvariant(t[0]) + t[1..];
    }

    public static string Clave(DateTime d) => $"{d.Year:0000}-{d.Month:00}-{d.Day:00}";

    /// <summary>El lunes de la semana de una fecha.</summary>
    public static DateTime Lunes(DateTime fecha)
    {
        var atras = ((int)fecha.DayOfWeek + 6) % 7;
        return fecha.Date.AddDays(-atras);
    }

    /// <summary>«hace 2 d», «hoy», «mañana», «en 3 d».</summary>
    public static string CuentaAtras(int? dias)
    {
        if (dias is not { } d) return "";
        if (d < 0) return $"hace {-d} d";
        if (d == 0) return "hoy";
        if (d == 1) return "mañana";
        return $"en {d} d";
    }

    /// <summary>«Asignatura: PEC 1» → «PEC 1».</summary>
    public static string SinAsignatura(string texto)
    {
        var i = texto.IndexOf(':');
        if (i < 0) return texto;
        var resto = texto[(i + 1)..].Trim();
        return resto.Length == 0 ? texto : resto;
    }

    /// <summary>«0:05:03».</summary>
    public static string Reloj(int segundos)
    {
        var s = Math.Max(0, segundos);
        return string.Create(CultureInfo.InvariantCulture, $"{s / 3600}:{s % 3600 / 60:00}:{s % 60:00}");
    }

    /// <summary>Hace cuánto fue una marca de tiempo Unix (segundos).</summary>
    public static string HaceUnix(double segundos) => PODate.Hace(DateTimeOffset.FromUnixTimeSeconds((long)segundos));
}

public static class EduEstados
{
    public static readonly IReadOnlyList<(string Clave, string Titulo)> Todos = new[]
    {
        ("sin_empezar", "Sin empezar"),
        ("en_curso", "En curso"),
        ("revisando", "Revisando"),
        ("entregada", "Entregada"),
    };

    public static string Titulo(string? clave)
    {
        foreach (var (k, t) in Todos) if (k == clave) return t;
        return "Sin empezar";
    }
}

// ---- Peticiones ----

public sealed partial class ApiClient
{
    public Task<EduResumen> EduResumenAsync(CancellationToken ct = default) =>
        SendAsync<EduResumen>(HttpMethod.Get, "/api/v1/education/overview", ct: ct);

    public Task<EduHoy> EduHoyAsync(CancellationToken ct = default) =>
        SendAsync<EduHoy>(HttpMethod.Get, "/api/v1/me/education", ct: ct);

    public Task<EduPlan> EduPlanAsync(string? desde = null, int dias = 7, CancellationToken ct = default)
    {
        var q = new List<KeyValuePair<string, string>> { new("dias", dias.ToString(CultureInfo.InvariantCulture)) };
        if (desde is not null) q.Add(new("desde", desde));
        return SendAsync<EduPlan>(HttpMethod.Get, "/api/v1/education/plan", q, ct: ct);
    }

    public Task<EduTemporizador> EduTemporizadorAsync(CancellationToken ct = default) =>
        SendAsync<EduTemporizador>(HttpMethod.Get, "/api/v1/education/timer", ct: ct);

    public Task EduIniciarTemporizadorAsync(string etiqueta, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, "/api/v1/education/timer/start", body: new Dictionary<string, object?> { ["label"] = etiqueta }, ct: ct);

    /// <summary>409 si no hay ninguno en marcha.</summary>
    public Task EduPararTemporizadorAsync(CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, "/api/v1/education/timer/stop", ct: ct);

    public Task<List<EduCambioCanvas>> EduCambiosCanvasAsync(CancellationToken ct = default) =>
        SendAsync<List<EduCambioCanvas>>(HttpMethod.Get, "/api/v1/education/canvas", ct: ct);

    public Task EduCanvasVistosAsync(CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, "/api/v1/education/canvas/seen", ct: ct);

    /// <summary>Marca o desmarca un bloque, una entrega o un objetivo por su clave (solo administrador).</summary>
    public Task EduMarcarAsync(string clave, bool hecho, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, "/api/v1/me/education/check",
            body: new Dictionary<string, object?> { ["clave"] = clave, ["hecho"] = hecho }, ct: ct);

    public Task EduEstadoEntregaAsync(string clave, string estado, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, "/api/v1/education/entrega-estado",
            body: new Dictionary<string, object?> { ["clave"] = clave, ["estado"] = estado }, ct: ct);

    /// <summary>Recalcula el plan desde hoy (reescribe el «Plan diario» de las notas semanales).</summary>
    public Task<EduReprogramado> EduReprogramarAsync(CancellationToken ct = default) =>
        SendAsync<EduReprogramado>(HttpMethod.Post, "/api/v1/education/reschedule", ct: ct);

    public Task<EduRepasoStats> EduRepasoStatsAsync(CancellationToken ct = default) =>
        SendAsync<EduRepasoStats>(HttpMethod.Get, "/api/v1/education/cards/stats", ct: ct);

    public Task<List<EduTarjeta>> EduTarjetasPendientesAsync(int limite = 20, CancellationToken ct = default) =>
        SendAsync<List<EduTarjeta>>(HttpMethod.Get, "/api/v1/education/cards/due",
            new[] { new KeyValuePair<string, string>("limit", limite.ToString(CultureInfo.InvariantCulture)) }, ct: ct);

    /// <summary>Nota del repaso: 0 otra vez, 3 difícil, 4 bien, 5 fácil.</summary>
    public Task EduRepasarAsync(int tarjeta, int nota, CancellationToken ct = default) =>
        DataAsync(HttpMethod.Post, $"/api/v1/education/cards/{tarjeta}/review",
            body: new Dictionary<string, object?> { ["nota"] = nota }, ct: ct);
}
