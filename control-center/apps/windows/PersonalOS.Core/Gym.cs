using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;

namespace PersonalOS.Core;

// Modelos del gym (`/api/v1/gym/…`). Todo es opcional salvo lo imprescindible: la app no debe romperse porque
// el entrenador añada o quite un campo.

// ---- Sesión planificada o recomendada ----

public sealed record GymSerieObjetivo
{
    [JsonPropertyName("peso")] public double? Peso { get; init; }
    /// <summary>Un número (8) o un rango en texto («6–10»).</summary>
    [JsonPropertyName("reps")] public JsonAny? Reps { get; init; }
    [JsonPropertyName("rir")] public JsonAny? Rir { get; init; }

    [JsonIgnore] public string RepsTexto => Reps?.StringValue ?? "";
    [JsonIgnore] public int? RepsNumero => Reps?.IntValue;
}

public sealed record GymObjetivo
{
    [JsonPropertyName("accion")] public string? Accion { get; init; }
    [JsonPropertyName("motivo")] public string? Motivo { get; init; }
    [JsonPropertyName("precaucion")] public string? Precaucion { get; init; }
    [JsonPropertyName("top")] public GymSerieObjetivo? Top { get; init; }
    [JsonPropertyName("backoffs")] public List<GymSerieObjetivo>? Backoffs { get; init; }
    [JsonPropertyName("series_objetivo")] public List<GymSerieObjetivo>? SeriesObjetivo { get; init; }
}

public sealed record GymUltimo
{
    [JsonPropertyName("fecha")] public string? Fecha { get; init; }
    [JsonPropertyName("series")] public List<string>? Series { get; init; }
}

public sealed record GymEjercicioPlan
{
    [JsonPropertyName("id")] public string? EjercicioId { get; init; }
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("series")] public double? Series { get; init; }
    [JsonPropertyName("rango")] public List<double?>? Rango { get; init; }
    [JsonPropertyName("descanso_s")] public double? DescansoS { get; init; }
    [JsonPropertyName("opcional")] public bool? Opcional { get; init; }
    [JsonPropertyName("objetivo")] public GymObjetivo? Objetivo { get; init; }
    [JsonPropertyName("ultimo")] public GymUltimo? Ultimo { get; init; }
    [JsonPropertyName("instrucciones")] public string? Instrucciones { get; init; }

    [JsonIgnore] public int NumSeries => (int)(Series ?? 0);
    [JsonIgnore] public int DescansoSegundos => (int)(DescansoS ?? 0);

    /// <summary>«3 × 6–10» (series y rango de repeticiones), o solo las series si no hay rango.</summary>
    [JsonIgnore]
    public string SeriesTexto
    {
        get
        {
            if (NumSeries <= 0) return "";
            if (Rango is not { Count: 2 } r || r[0] is not double minimo || r[1] is not double maximo) return $"{NumSeries} series";
            var a = (int)minimo;
            var b = (int)maximo;
            return a == b ? $"{NumSeries} × {a}" : $"{NumSeries} × {a}–{b}";
        }
    }

    /// <summary>Las series que se intentan, una por serie: lo que dice el entrenador o, si no, el top set y los back-offs.</summary>
    [JsonIgnore]
    public List<GymSerieObjetivo> SeriesObjetivoLista
    {
        get
        {
            if (Objetivo?.SeriesObjetivo is { Count: > 0 } s) return s;
            var o = new List<GymSerieObjetivo>();
            if (Objetivo?.Top is { } t) o.Add(t);
            if (Objetivo?.Backoffs is { } b) o.AddRange(b);
            return o;
        }
    }
}

/// <summary>Una sesión que toca: la recomendada por el entrenador («siguiente») o la que aceptaste («planificada»).</summary>
public sealed record GymSesionPlan
{
    [JsonPropertyName("id")] public string? Id { get; init; }
    [JsonPropertyName("fecha")] public string? Fecha { get; init; }
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("estado")] public string? Estado { get; init; }
    [JsonPropertyName("ejercicios")] public List<GymEjercicioPlan>? Ejercicios { get; init; }
    [JsonPropertyName("justificacion")] public string? Justificacion { get; init; }
    [JsonPropertyName("objetivo")] public string? Objetivo { get; init; }
    [JsonPropertyName("duracion_estimada_min")] public double? DuracionEstimadaMin { get; init; }
    [JsonPropertyName("workout_id")] public string? WorkoutId { get; init; }

    [JsonIgnore] public List<GymEjercicioPlan> Lista => Ejercicios ?? new();
    /// <summary>Ya hay un entreno asociado a esta sesión (se hizo).</summary>
    [JsonIgnore] public bool Hecha => WorkoutId is not null || Estado == "hecha";
}

// ---- Resumen (/gym/overview) ----

public sealed record GymUltimoEntreno
{
    [JsonPropertyName("id")] public string? Id { get; init; }
    [JsonPropertyName("fecha")] public string? Fecha { get; init; }
    [JsonPropertyName("nombre")] public string? Nombre { get; init; }
    [JsonPropertyName("series")] public int? Series { get; init; }
    [JsonPropertyName("volumen")] public double? Volumen { get; init; }
    [JsonPropertyName("duracion_min")] public double? DuracionMin { get; init; }
}

public sealed record GymPeriodo
{
    [JsonPropertyName("sesiones")] public int? Sesiones { get; init; }
    [JsonPropertyName("previstas")] public int? Previstas { get; init; }
    [JsonPropertyName("series")] public int? Series { get; init; }
    [JsonPropertyName("volumen")] public double? Volumen { get; init; }
    [JsonPropertyName("desde")] public string? Desde { get; init; }
}

public sealed record GymSemanaVolumen
{
    [JsonPropertyName("semana")] public string Semana { get; init; } = "";
    [JsonPropertyName("sesiones")] public int? Sesiones { get; init; }
    [JsonPropertyName("series")] public int? Series { get; init; }
    [JsonPropertyName("volumen")] public double? Volumen { get; init; }
}

public sealed record GymConsistencia
{
    [JsonPropertyName("porcentaje")] public double? Porcentaje { get; init; }
    [JsonPropertyName("media_semanal")] public double? MediaSemanal { get; init; }
}

public sealed record GymRutinaActiva
{
    [JsonPropertyName("id")] public string? Id { get; init; }
    [JsonPropertyName("nombre")] public string? Nombre { get; init; }
    [JsonPropertyName("version")] public int? Version { get; init; }
}

public sealed record GymResumen
{
    [JsonPropertyName("hoy")] public string? Hoy { get; init; }
    [JsonPropertyName("ultima")] public GymUltimoEntreno? Ultima { get; init; }
    [JsonPropertyName("semana")] public GymPeriodo? Semana { get; init; }
    [JsonPropertyName("mes")] public GymPeriodo? Mes { get; init; }
    [JsonPropertyName("semanas")] public List<GymSemanaVolumen>? Semanas { get; init; }
    [JsonPropertyName("consistencia")] public GymConsistencia? Consistencia { get; init; }
    [JsonPropertyName("rutina")] public GymRutinaActiva? Rutina { get; init; }
    [JsonPropertyName("siguiente")] public GymSesionPlan? Siguiente { get; init; }
    [JsonPropertyName("planificada")] public GymSesionPlan? Planificada { get; init; }
    [JsonPropertyName("decisiones_pendientes")] public int? DecisionesPendientes { get; init; }

    /// <summary>La sesión de la que hablar: la planificada si la hay y, si no, la que recomienda el entrenador.</summary>
    [JsonIgnore] public GymSesionPlan? SesionDeHoy => Planificada ?? Siguiente;
}

// ---- Historial ----

/// <summary>Una fila de `/gym/workouts` (aquí «ejercicios» es solo la cantidad).</summary>
public sealed record GymEntrenoResumen
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("fecha")] public string Fecha { get; init; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("series")] public int? Series { get; init; }
    [JsonPropertyName("volumen")] public double? Volumen { get; init; }
    [JsonPropertyName("ejercicios")] public int? Ejercicios { get; init; }
    [JsonPropertyName("duracion_min")] public double? DuracionMin { get; init; }
}

public sealed record GymSerieRegistrada
{
    [JsonPropertyName("peso")] public double? Peso { get; init; }
    [JsonPropertyName("reps")] public double? Reps { get; init; }
    [JsonPropertyName("calentamiento")] public bool? Calentamiento { get; init; }
    [JsonPropertyName("fallo")] public bool? Fallo { get; init; }
    [JsonPropertyName("drop")] public bool? Drop { get; init; }
    [JsonPropertyName("rpe")] public double? Rpe { get; init; }
    [JsonPropertyName("e1rm")] public double? E1rm { get; init; }
    [JsonPropertyName("rol")] public string? Rol { get; init; }
}

public sealed record GymEjercicioRegistrado
{
    [JsonPropertyName("id")] public string? Id { get; init; }
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("series")] public List<GymSerieRegistrada>? Series { get; init; }
    [JsonPropertyName("volumen")] public double? Volumen { get; init; }
    [JsonPropertyName("efectivas")] public int? Efectivas { get; init; }
}

public sealed record GymRecord
{
    [JsonPropertyName("nombre")] public string? Nombre { get; init; }
    [JsonPropertyName("tipo")] public string? Tipo { get; init; }
    [JsonPropertyName("detalle")] public string? Detalle { get; init; }
}

public sealed record GymComparacionResumen
{
    [JsonPropertyName("estado")] public string? Estado { get; init; }
    [JsonPropertyName("cumplimiento")] public double? Cumplimiento { get; init; }
}

/// <summary>`/gym/workouts/{id}`: un entreno con todas sus series.</summary>
public sealed record GymEntrenoDetalle
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("fecha")] public string Fecha { get; init; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("series")] public int? Series { get; init; }
    [JsonPropertyName("volumen")] public double? Volumen { get; init; }
    [JsonPropertyName("duracion_min")] public double? DuracionMin { get; init; }
    [JsonPropertyName("ejercicios")] public List<GymEjercicioRegistrado>? Ejercicios { get; init; }
    [JsonPropertyName("records")] public List<GymRecord>? Records { get; init; }
    [JsonPropertyName("comparacion")] public GymComparacionResumen? Comparacion { get; init; }
}

// ---- Registrar un entreno ----

public sealed record GymRegistroEjercicio
{
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("series")] public List<string> Series { get; init; } = new();
}

public sealed record GymRegistroPrevia
{
    [JsonPropertyName("sesion")] public string Sesion { get; init; } = "";
    [JsonPropertyName("ejercicios")] public List<GymRegistroEjercicio> Ejercicios { get; init; } = new();
    [JsonPropertyName("avisos")] public List<string> Avisos { get; init; } = new();
}

public sealed record GymRegistroResultado
{
    [JsonPropertyName("ok")] public bool? Ok { get; init; }
    [JsonPropertyName("sesion")] public string? Sesion { get; init; }
    [JsonPropertyName("ejercicios")] public int? Ejercicios { get; init; }
}

/// <summary>Convierte un entreno hecho en el texto que entiende `/gym/register` (el formato de compartir de Hevy).</summary>
public static class GymTextoRegistro
{
    public sealed record Ejercicio(string Nombre, IReadOnlyList<(double? Peso, int Reps)> Series);

    /// <summary>Un nombre que el lector del servidor no confunda con una serie ni con una línea «Nombre: series».</summary>
    public static string LimpiarNombre(string s)
    {
        var sinRaros = s.Replace(':', ' ').Replace('#', ' ').Replace('\n', ' ').Replace('\r', ' ');
        return string.Join(" ", sinRaros.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>«82.5» o «80» (sin ceros de más, con punto decimal).</summary>
    public static string Numero(double d) =>
        d == Math.Round(d) ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString("0.######", CultureInfo.InvariantCulture);

    /// <summary>Un bloque por ejercicio, separados por una línea en blanco. Los ejercicios sin series se omiten.</summary>
    public static string Componer(IEnumerable<Ejercicio> ejercicios)
    {
        var bloques = new List<string>();
        foreach (var e in ejercicios)
        {
            var nombre = LimpiarNombre(e.Nombre);
            var validas = e.Series.Where(s => s.Reps > 0).ToList();
            if (nombre.Length == 0 || validas.Count == 0) continue;
            var lineas = new List<string> { nombre };
            for (var i = 0; i < validas.Count; i++)
            {
                var s = validas[i];
                lineas.Add(s.Peso is > 0 ? $"Set {i + 1}: {Numero(s.Peso.Value)} kg x {s.Reps}" : $"Set {i + 1}: {s.Reps}");
            }
            bloques.Add(string.Join("\n", lineas));
        }
        return string.Join("\n\n", bloques);
    }
}

// ---- El entreno que estás haciendo (el borrador se guarda en el equipo hasta que lo terminas) ----

public sealed class SerieEnCurso
{
    [JsonPropertyName("id")] public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>Kilos como se escriben («82,5»). Vacío = peso corporal.</summary>
    [JsonPropertyName("peso")] public string Peso { get; set; } = "";
    [JsonPropertyName("reps")] public string Reps { get; set; } = "";
    [JsonPropertyName("hecha")] public bool Hecha { get; set; }
    /// <summary>«62,5 kg × 6», lo que pide el entrenador para esta serie.</summary>
    [JsonPropertyName("objetivo")] public string? Objetivo { get; set; }
}

public sealed class EjercicioEnCurso
{
    [JsonPropertyName("id")] public Guid Id { get; set; } = Guid.NewGuid();
    [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
    [JsonPropertyName("descansoS")] public int DescansoS { get; set; } = 90;
    [JsonPropertyName("series")] public List<SerieEnCurso> Series { get; set; } = new();
    /// <summary>«3 × 6–10 · último 60×9, 55×9».</summary>
    [JsonPropertyName("resumen")] public string? Resumen { get; set; }
    [JsonPropertyName("opcional")] public bool Opcional { get; set; }
}

public sealed class EntrenoEnCurso
{
    [JsonPropertyName("fecha")] public string Fecha { get; set; } = "";
    [JsonPropertyName("sesion")] public string? Sesion { get; set; }
    [JsonPropertyName("ejercicios")] public List<EjercicioEnCurso> Ejercicios { get; set; } = new();
    [JsonPropertyName("inicio")] public DateTimeOffset Inicio { get; set; } = DateTimeOffset.Now;

    [JsonIgnore] public int SeriesHechas => Ejercicios.Sum(e => e.Series.Count(s => s.Hecha));
    [JsonIgnore] public int SeriesTotales => Ejercicios.Sum(e => e.Series.Count);
}

/// <summary>La lógica del entreno en curso (sin interfaz, para poder probarla).</summary>
public static class GymEntrenoLogica
{
    /// <summary>Prepara el entreno con los ejercicios de la sesión (o vacío, para apuntar uno libre).</summary>
    public static EntrenoEnCurso Empezar(GymSesionPlan? sesion, DateTimeOffset? ahora = null)
    {
        var t = ahora ?? DateTimeOffset.Now;
        return new EntrenoEnCurso
        {
            Fecha = PODate.ClaveDia(t),
            Sesion = sesion is null ? null : (sesion.Nombre.Length > 60 ? sesion.Nombre[..60] : sesion.Nombre),
            Ejercicios = (sesion?.Lista ?? new()).Select(EjercicioDesdePlan).ToList(),
            Inicio = t,
        };
    }

    public static EjercicioEnCurso EjercicioDesdePlan(GymEjercicioPlan e)
    {
        var objs = e.SeriesObjetivoLista;
        var n = e.NumSeries > 0 ? e.NumSeries : (objs.Count == 0 ? 3 : objs.Count);
        var series = new List<SerieEnCurso>();
        for (var i = 0; i < n; i++)
        {
            var o = i < objs.Count ? objs[i] : objs.LastOrDefault();
            var s = new SerieEnCurso();
            if (o?.Peso is > 0) s.Peso = FormatoBasico.Numero(o.Peso.Value, 2);
            var r = o?.RepsNumero ?? PrimerEntero(o?.RepsTexto ?? "");
            if (r is not null) s.Reps = r.Value.ToString(CultureInfo.InvariantCulture);
            if (o is not null) s.Objetivo = TextoObjetivo(o);
            series.Add(s);
        }
        var partes = new List<string>();
        if (e.SeriesTexto.Length > 0) partes.Add(e.SeriesTexto);
        if (e.Ultimo?.Series is { Count: > 0 } u) partes.Add("último " + string.Join(", ", u));
        return new EjercicioEnCurso
        {
            Nombre = e.Nombre,
            DescansoS = e.DescansoSegundos > 0 ? e.DescansoSegundos : 90,
            Series = series,
            Resumen = partes.Count == 0 ? null : string.Join(" · ", partes),
            Opcional = e.Opcional ?? false,
        };
    }

    public static string TextoObjetivo(GymSerieObjetivo o)
    {
        var reps = o.RepsTexto.Length == 0 ? "?" : o.RepsTexto;
        return o.Peso is > 0 ? $"{FormatoBasico.Numero(o.Peso.Value, 2)} kg × {reps}" : $"PC × {reps}";
    }

    /// <summary>El primer número de un texto como «6–10» (el 6).</summary>
    public static int? PrimerEntero(string s)
    {
        var digitos = new string(s.SkipWhile(c => !char.IsDigit(c)).TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(digitos, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
    }

    public static int RepsDe(SerieEnCurso s) =>
        int.TryParse(s.Reps.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;

    /// <summary>Avisa de por qué no se puede marcar la serie como hecha; null si se puede.</summary>
    public static string? ProblemaAlMarcar(SerieEnCurso s)
    {
        if (RepsDe(s) <= 0) return "Escribe las repeticiones antes de marcar la serie.";
        if (s.Peso.Length > 0 && FormatoBasico.LeerNumero(s.Peso) is null) return "El peso no es un número.";
        return null;
    }

    /// <summary>Añade una serie copiando la última (sin marcar).</summary>
    public static void AnadirSerie(EjercicioEnCurso e)
    {
        var u = e.Series.LastOrDefault();
        e.Series.Add(new SerieEnCurso { Peso = u?.Peso ?? "", Reps = u?.Reps ?? "", Objetivo = u?.Objetivo });
    }

    public static void AnadirEjercicio(EntrenoEnCurso e, string nombre)
    {
        var limpio = nombre.Trim();
        if (limpio.Length == 0) return;
        e.Ejercicios.Add(new EjercicioEnCurso
        {
            Nombre = limpio,
            DescansoS = 90,
            Series = new List<SerieEnCurso> { new(), new(), new() },
        });
    }

    /// <summary>Lo hecho, en el texto que entiende el servidor. Vacío si no hay ninguna serie marcada.</summary>
    public static string TextoRegistro(EntrenoEnCurso e) =>
        GymTextoRegistro.Componer(e.Ejercicios.Select(ej => new GymTextoRegistro.Ejercicio(ej.Nombre,
            ej.Series.Where(s => s.Hecha).Select(s => (FormatoBasico.LeerNumero(s.Peso), RepsDe(s))).ToList())));
}

public sealed partial class ApiClient
{
    /// <summary>La semana, la última sesión, la que toca hoy y las últimas 8 semanas de volumen.</summary>
    public Task<GymResumen> GymResumenAsync(CancellationToken ct = default) =>
        SendAsync<GymResumen>(HttpMethod.Get, "/api/v1/gym/overview", ct: ct);

    /// <summary>Todos los entrenos, del más reciente al más antiguo.</summary>
    public Task<List<GymEntrenoResumen>> GymEntrenosAsync(CancellationToken ct = default) =>
        SendAsync<List<GymEntrenoResumen>>(HttpMethod.Get, "/api/v1/gym/workouts", ct: ct);

    public Task<GymEntrenoDetalle> GymEntrenoAsync(string id, CancellationToken ct = default) =>
        SendAsync<GymEntrenoDetalle>(HttpMethod.Get, $"/api/v1/gym/workouts/{Uri.EscapeDataString(id)}", ct: ct);

    private static Dictionary<string, object?> GymRegistroCuerpo(string texto, string fecha, string? sesion)
    {
        var b = new Dictionary<string, object?> { ["texto"] = texto, ["fecha"] = fecha };
        if (sesion is not null) b["sesion"] = sesion;
        return b;
    }

    /// <summary>Sin guardar nada: lo que el servidor entiende del texto (solo administrador).</summary>
    public Task<GymRegistroPrevia> GymRevisarRegistroAsync(string texto, string fecha, string? sesion, CancellationToken ct = default) =>
        SendAsync<GymRegistroPrevia>(HttpMethod.Post, "/api/v1/gym/register/preview", body: GymRegistroCuerpo(texto, fecha, sesion), ct: ct);

    /// <summary>Apunta el entreno en el registro (solo administrador). 409 si ya hay esa sesión ese día.</summary>
    public Task<GymRegistroResultado> GymRegistrarAsync(string texto, string fecha, string? sesion, CancellationToken ct = default) =>
        SendAsync<GymRegistroResultado>(HttpMethod.Post, "/api/v1/gym/register", body: GymRegistroCuerpo(texto, fecha, sesion), ct: ct);
}
