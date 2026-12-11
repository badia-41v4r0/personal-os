using System.Text.Json.Serialization;

namespace PersonalOS.Core;

// Modelos de la API de Personal OS. Todo lo que el servidor puede omitir es opcional: la app nunca debe romperse
// porque falte un campo.

// ---- Servidor y sesión ----

public sealed record ServerInfo
{
    [JsonPropertyName("producto")] public string Producto { get; init; } = "";
    [JsonPropertyName("version")] public string Version { get; init; } = "";
    [JsonPropertyName("api")] public int Api { get; init; }
}

public sealed record PairingResult
{
    [JsonPropertyName("token")] public string Token { get; init; } = "";
    [JsonPropertyName("username")] public string Username { get; init; } = "";
    [JsonPropertyName("role")] public string Role { get; init; } = "";
    [JsonPropertyName("device_id")] public int DeviceId { get; init; }
    [JsonPropertyName("expires_at")] public string? ExpiresAt { get; init; }
    [JsonPropertyName("must_change_password")] public bool MustChangePassword { get; init; }
    [JsonPropertyName("api")] public int? Api { get; init; }
}

public sealed record PuenteResult
{
    [JsonPropertyName("url")] public string Url { get; init; } = "";
    [JsonPropertyName("caduca_en")] public int? CaducaEn { get; init; }
}

public sealed record Dispositivo
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("tipo")] public string? Tipo { get; init; }
    [JsonPropertyName("nombre")] public string? Nombre { get; init; }
    [JsonPropertyName("plataforma")] public string? Plataforma { get; init; }
    [JsonPropertyName("creada")] public string? Creada { get; init; }
    [JsonPropertyName("ultimo_uso")] public string? UltimoUso { get; init; }
    [JsonPropertyName("caduca")] public string? Caduca { get; init; }
    [JsonPropertyName("actual")] public bool? Actual { get; init; }
}

/// <summary>Lo que la app recuerda de la sesión (el token va aparte, en el almacén seguro de Windows).</summary>
public sealed record SesionGuardada(string Servidor, string Usuario, string Rol, int DispositivoId, bool DebeCambiarContrasena);

// ---- Avisos y decisiones ----

public sealed record Notificacion
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("ts")] public string? Ts { get; init; }
    [JsonPropertyName("level")] public string? Level { get; init; }
    [JsonPropertyName("title")] public string Title { get; init; } = "";
    [JsonPropertyName("body")] public string? Body { get; init; }
    [JsonPropertyName("url")] public string? Url { get; init; }
    [JsonPropertyName("source")] public string? Source { get; init; }
    [JsonPropertyName("read")] public bool? Read { get; init; }
    [JsonPropertyName("pushed")] public int? Pushed { get; init; }

    [JsonIgnore] public bool Leida => Read ?? false;
}

public sealed record ContadorAvisos
{
    [JsonPropertyName("unread")] public int Unread { get; init; }
    [JsonPropertyName("por_decidir")] public int PorDecidir { get; init; }
    [JsonPropertyName("acciones")] public int? Acciones { get; init; }
    [JsonPropertyName("solicitudes")] public int? Solicitudes { get; init; }
}

/// <summary>Una acción de un agente que espera (o esperó) la decisión del usuario.</summary>
public sealed record Accion
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("capability")] public string Capability { get; init; } = "";
    [JsonPropertyName("level")] public int? Level { get; init; }
    [JsonPropertyName("status")] public string Status { get; init; } = "";
    [JsonPropertyName("actor")] public string? Actor { get; init; }
    [JsonPropertyName("actor_type")] public string? ActorType { get; init; }
    [JsonPropertyName("reason")] public string? Reason { get; init; }
    [JsonPropertyName("summary")] public string? Summary { get; init; }
    [JsonPropertyName("payload")] public JsonAny? Payload { get; init; }
    [JsonPropertyName("hash")] public string? Hash { get; init; }
    [JsonPropertyName("tainted")] public bool? Tainted { get; init; }
    [JsonPropertyName("result")] public JsonAny? Result { get; init; }
    [JsonPropertyName("error")] public string? Error { get; init; }
    [JsonPropertyName("created_at")] public string? CreatedAt { get; init; }
    [JsonPropertyName("expires_at")] public string? ExpiresAt { get; init; }
    [JsonPropertyName("reversible")] public bool? Reversible { get; init; }

    [JsonIgnore] public bool Pendiente => Status == "pending";
}

// ---- Conversaciones ----

public sealed record Conversacion
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("asistente")] public string? Asistente { get; init; }
    [JsonPropertyName("titulo")] public string? Titulo { get; init; }
    [JsonPropertyName("estado")] public string? Estado { get; init; }
    [JsonPropertyName("creada")] public string? Creada { get; init; }
    [JsonPropertyName("actividad")] public string? Actividad { get; init; }
    [JsonPropertyName("mensajes")] public int? Mensajes { get; init; }
}

public sealed record MensajeChat
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("rol")] public string Rol { get; init; } = "";
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("run_id")] public string? RunId { get; init; }
    [JsonPropertyName("ts")] public string? Ts { get; init; }
    [JsonPropertyName("canal")] public string? Canal { get; init; }
}

public sealed record RespuestaChat
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("estado")] public string Estado { get; init; } = "";
    [JsonPropertyName("inicio")] public string? Inicio { get; init; }
    [JsonPropertyName("fin")] public string? Fin { get; init; }
    [JsonPropertyName("creada")] public string? Creada { get; init; }
    [JsonPropertyName("error")] public string? Error { get; init; }

    [JsonIgnore] public bool EnCurso => Estado is "queued" or "running";
}

public sealed record ConversacionDetalle
{
    [JsonPropertyName("conversacion")] public Conversacion Conversacion { get; init; } = new();
    [JsonPropertyName("mensajes")] public List<MensajeChat> Mensajes { get; init; } = new();
    [JsonPropertyName("respuestas")] public List<RespuestaChat> Respuestas { get; init; } = new();

    /// <summary>Hay un turno sin terminar.</summary>
    [JsonIgnore] public bool Ocupada => Respuestas.Any(r => r.EnCurso);
}

public sealed record EnvioResult
{
    [JsonPropertyName("run_id")] public string? RunId { get; init; }
    [JsonPropertyName("status")] public string? Status { get; init; }
}

public sealed record Encargo
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("asistente")] public string Asistente { get; init; } = "";
    [JsonPropertyName("tarea")] public string? Tarea { get; init; }
    [JsonPropertyName("estado")] public string Estado { get; init; } = "";
    [JsonPropertyName("resultado")] public string? Resultado { get; init; }
    [JsonPropertyName("run_id")] public string? RunId { get; init; }
    [JsonPropertyName("sesion_id")] public string? SesionId { get; init; }
    [JsonPropertyName("creada")] public string? Creada { get; init; }
    [JsonPropertyName("terminada")] public string? Terminada { get; init; }

    /// <summary>en_cola | trabajando | hecha | fallida | interrumpida</summary>
    [JsonIgnore] public bool EnCurso => Estado is "en_cola" or "trabajando";
}

public sealed record EncargoMensaje
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("rol")] public string Rol { get; init; } = "";
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("ts")] public string? Ts { get; init; }
}

public sealed record EncargoDetalle
{
    [JsonPropertyName("encargo")] public Encargo Encargo { get; init; } = new();
    [JsonPropertyName("mensajes")] public List<EncargoMensaje> Mensajes { get; init; } = new();
}

public sealed record Subagente
{
    [JsonPropertyName("clave")] public string Clave { get; init; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("descripcion")] public string? Descripcion { get; init; }
}

public sealed record SubagentesResponse
{
    [JsonPropertyName("chat_unico")] public bool? ChatUnico { get; init; }
    [JsonPropertyName("subagentes")] public List<Subagente> Subagentes { get; init; } = new();
}

// ---- Instancia y áreas ----

public sealed record Modulo
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("nombre")] public string Nombre { get; init; } = "";
    [JsonPropertyName("descripcion")] public string? Descripcion { get; init; }
    [JsonPropertyName("nucleo")] public bool? Nucleo { get; init; }
    [JsonPropertyName("activo")] public bool Activo { get; init; }
    [JsonPropertyName("web")] public List<string>? Web { get; init; }

    /// <summary>La pantalla principal del módulo en el panel web.</summary>
    [JsonIgnore] public string? RutaPrincipal => Web?.FirstOrDefault();
}

public sealed record Instancia
{
    [JsonPropertyName("nombre")] public string? Nombre { get; init; }
    [JsonPropertyName("asistente")] public string? Asistente { get; init; }
    [JsonPropertyName("idioma")] public string? Idioma { get; init; }
    [JsonPropertyName("areas")] public Dictionary<string, string>? Areas { get; init; }
    [JsonPropertyName("modulos")] public List<Modulo> Modulos { get; init; } = new();
    [JsonPropertyName("chat_unico")] public bool? ChatUnico { get; init; }
}

// ---- Portada (/home) ----

public sealed record ItemAgenda
{
    [JsonPropertyName("hora")] public string? Hora { get; init; }
    [JsonPropertyName("fin")] public string? Fin { get; init; }
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("tipo")] public string? Tipo { get; init; }
}

public sealed record Insight
{
    [JsonPropertyName("tipo")] public string? Tipo { get; init; }
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("texto")] public string? Texto { get; init; }
    [JsonPropertyName("fuente")] public string? Fuente { get; init; }
    [JsonPropertyName("url")] public string? Url { get; init; }
}

public sealed record HomeGym
{
    [JsonPropertyName("sesiones")] public int? Sesiones { get; init; }
    [JsonPropertyName("planificadas")] public int? Planificadas { get; init; }
}

public sealed record HomeEstudios
{
    [JsonPropertyName("entregas_semana")] public int? EntregasSemana { get; init; }
    [JsonPropertyName("proxima")] public JsonAny? Proxima { get; init; }
}

public sealed record HomeCarrera
{
    [JsonPropertyName("ofertas_nuevas")] public int? OfertasNuevas { get; init; }
    [JsonPropertyName("candidaturas")] public int? Candidaturas { get; init; }
}

public sealed record HomeTareas
{
    [JsonPropertyName("pendientes")] public int? Pendientes { get; init; }
    [JsonPropertyName("atrasadas")] public int? Atrasadas { get; init; }
}

public sealed record HomePreocupa
{
    [JsonPropertyName("alertas")] public int? Alertas { get; init; }
    [JsonPropertyName("avisos")] public int? Avisos { get; init; }
}

public sealed record HomeFinanzas
{
    [JsonPropertyName("ahorro")] public JsonAny? Ahorro { get; init; }
    [JsonPropertyName("gastos")] public JsonAny? Gastos { get; init; }
    [JsonPropertyName("ingresos")] public JsonAny? Ingresos { get; init; }
}

public sealed record HomeResponse
{
    [JsonPropertyName("saludo")] public string? Saludo { get; init; }
    [JsonPropertyName("nombre")] public string? Nombre { get; init; }
    [JsonPropertyName("fecha")] public string? Fecha { get; init; }
    [JsonPropertyName("foco")] public List<string>? Foco { get; init; }
    [JsonPropertyName("agenda")] public List<ItemAgenda>? Agenda { get; init; }
    [JsonPropertyName("agenda_error")] public string? AgendaError { get; init; }
    [JsonPropertyName("gym")] public HomeGym? Gym { get; init; }
    [JsonPropertyName("estudios")] public HomeEstudios? Estudios { get; init; }
    [JsonPropertyName("carrera")] public HomeCarrera? Carrera { get; init; }
    [JsonPropertyName("tareas")] public HomeTareas? Tareas { get; init; }
    [JsonPropertyName("preocupa")] public HomePreocupa? Preocupa { get; init; }
    [JsonPropertyName("finanzas")] public HomeFinanzas? Finanzas { get; init; }
    [JsonPropertyName("insights")] public List<Insight>? Insights { get; init; }
}

// ---- Resumen (/resumen) ----

public sealed record ResumenAgenda
{
    [JsonPropertyName("proximos")] public List<ItemAgenda>? Proximos { get; init; }
    [JsonPropertyName("quedan")] public int? Quedan { get; init; }
    [JsonPropertyName("error")] public string? Error { get; init; }
}

public sealed record ResumenTareas
{
    [JsonPropertyName("pendientes")] public int? Pendientes { get; init; }
    [JsonPropertyName("atrasadas")] public int? Atrasadas { get; init; }
    [JsonPropertyName("foco")] public List<string>? Foco { get; init; }
}

public sealed record ResumenAvisos
{
    [JsonPropertyName("sin_leer")] public int? SinLeer { get; init; }
    [JsonPropertyName("por_decidir")] public int? PorDecidir { get; init; }
}

public sealed record ResumenResponse
{
    [JsonPropertyName("generado")] public string? Generado { get; init; }
    [JsonPropertyName("saludo")] public string? Saludo { get; init; }
    [JsonPropertyName("nombre")] public string? Nombre { get; init; }
    [JsonPropertyName("fecha")] public string? Fecha { get; init; }
    [JsonPropertyName("agenda")] public ResumenAgenda? Agenda { get; init; }
    [JsonPropertyName("tareas")] public ResumenTareas? Tareas { get; init; }
    [JsonPropertyName("estudios")] public JsonAny? Estudios { get; init; }
    [JsonPropertyName("avisos")] public ResumenAvisos? Avisos { get; init; }
}

// ---- Agenda y tareas ----

public sealed record EventoCalendario
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("calendario")] public string? Calendario { get; init; }
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("lugar")] public string? Lugar { get; init; }
    [JsonPropertyName("dia")] public string Dia { get; init; } = "";
    [JsonPropertyName("hasta")] public string? Hasta { get; init; }
    [JsonPropertyName("inicio")] public string? Inicio { get; init; }
    [JsonPropertyName("fin")] public string? Fin { get; init; }
    [JsonPropertyName("de_jarvis")] public bool? DeJarvis { get; init; }

    [JsonIgnore] public bool TodoElDia => Inicio is null;
}

public sealed record AgendaCalendario
{
    [JsonPropertyName("eventos")] public List<EventoCalendario>? Eventos { get; init; }
    [JsonPropertyName("error")] public string? Error { get; init; }
}

public sealed record AgendaResponse
{
    [JsonPropertyName("hoy")] public string? Hoy { get; init; }
    [JsonPropertyName("calendario")] public AgendaCalendario? Calendario { get; init; }
}

public sealed record Tarea
{
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("fecha")] public string? Fecha { get; init; }
    [JsonPropertyName("area")] public string? Area { get; init; }
    [JsonPropertyName("hecho")] public bool? Hecho { get; init; }
    [JsonPropertyName("hecho_el")] public string? HechoEl { get; init; }
    [JsonPropertyName("atrasada")] public bool? Atrasada { get; init; }
}

public sealed record TareasResponse
{
    [JsonPropertyName("pendientes")] public List<Tarea> Pendientes { get; init; } = new();
    [JsonPropertyName("hechas")] public List<Tarea>? Hechas { get; init; }
    [JsonPropertyName("areas")] public Dictionary<string, string>? Areas { get; init; }
}
