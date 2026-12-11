import Foundation
#if canImport(FoundationNetworking)
import FoundationNetworking
#endif

/// Un marco del WebSocket: `{id, ts, type, source, payload}`. Los efímeros (streaming) llevan id 0 y los de
/// «sigo aquí» solo `{type: "ping"}`.
public struct RealtimeEvent: Codable, Equatable, Sendable {
    public let id: Int?
    public let ts: String?
    public let type: String
    public let source: String?
    public let payload: JSONValue?

    public init(id: Int?, ts: String? = nil, type: String, source: String? = nil, payload: JSONValue? = nil) {
        self.id = id
        self.ts = ts
        self.type = type
        self.source = source
        self.payload = payload
    }

    public static func decode(_ data: Data) -> RealtimeEvent? {
        try? JSONDecoder().decode(RealtimeEvent.self, from: data)
    }
}

public struct AvisoEnVivo: Equatable, Sendable {
    public let id: Int
    public let level: String
    public let title: String
    public let body: String
    public let url: String
}

public enum EstadoTurno: String, Sendable {
    case enCola = "run.queued"
    case empezado = "run.started"
    case terminado = "run.finished"
    case interrumpido = "run.interrupted"
}

/// Los eventos que le importan a la app, ya con forma.
public enum LiveEvent: Equatable, Sendable {
    case texto(sessionId: String, runId: String, texto: String)
    case herramienta(sessionId: String, runId: String, herramienta: String, entrada: String)
    case turno(EstadoTurno, runId: String, sessionId: String)
    case encargo(id: String, sessionId: String, estado: String, asistente: String)
    case aviso(AvisoEnVivo)
    case configuracion
    case otro(String)
}

public extension RealtimeEvent {
    var live: LiveEvent {
        let p = payload
        switch type {
        case "session.delta":
            return .texto(sessionId: p?["session_id"]?.stringValue ?? "", runId: p?["run_id"]?.stringValue ?? "",
                          texto: p?["text"]?.stringValue ?? "")
        case "session.tool":
            return .herramienta(sessionId: p?["session_id"]?.stringValue ?? "", runId: p?["run_id"]?.stringValue ?? "",
                                herramienta: p?["tool"]?.stringValue ?? "", entrada: p?["input"]?.stringValue ?? "")
        case "run.queued", "run.started", "run.finished", "run.interrupted":
            guard let e = EstadoTurno(rawValue: type) else { return .otro(type) }
            return .turno(e, runId: p?["run_id"]?.stringValue ?? "", sessionId: p?["session_id"]?.stringValue ?? "")
        case "delegacion.changed":
            return .encargo(id: p?["id"]?.stringValue ?? "", sessionId: p?["session_id"]?.stringValue ?? "",
                            estado: p?["estado"]?.stringValue ?? "", asistente: p?["asistente"]?.stringValue ?? "")
        case "notification.created":
            return .aviso(AvisoEnVivo(id: p?["id"]?.intValue ?? 0, level: p?["level"]?.stringValue ?? "info",
                                      title: p?["title"]?.stringValue ?? "Aviso", body: p?["body"]?.stringValue ?? "",
                                      url: p?["url"]?.stringValue ?? "/"))
        case "config.changed":
            return .configuracion
        default:
            return .otro(type)
        }
    }
}

public enum RealtimeMessage: Sendable {
    case evento(RealtimeEvent)
    case conectado(Bool)
}

/// Conexión al WebSocket con reconexión (espera creciente) que reanuda desde el último evento recibido.
public final class RealtimeClient: @unchecked Sendable {
    private let baseURL: URL
    private let token: String
    private let session: URLSession
    private let lock = NSLock()
    private var ultimoId: Int
    private var tarea: Task<Void, Never>?
    private var socket: URLSessionWebSocketTask?

    public init(baseURL: URL, token: String, ultimoId: Int = 0, session: URLSession = .shared) {
        self.baseURL = baseURL
        self.token = token
        self.ultimoId = ultimoId
        self.session = session
    }

    public var ultimoEvento: Int {
        lock.lock(); defer { lock.unlock() }
        return ultimoId
    }

    private func fijar(_ ws: URLSessionWebSocketTask) {
        lock.lock(); defer { lock.unlock() }
        socket = ws
    }

    private func recordar(_ id: Int) {
        lock.lock(); defer { lock.unlock() }
        if id > ultimoId { ultimoId = id }
    }

    public func stop() {
        lock.lock()
        let t = tarea
        let s = socket
        tarea = nil
        socket = nil
        lock.unlock()
        t?.cancel()
        s?.cancel(with: .goingAway, reason: nil)
    }

    /// Empieza a escuchar. Termina el flujo al llamar a `stop()` o al cancelar a quien lo consume.
    public func start() -> AsyncStream<RealtimeMessage> {
        stop()
        return AsyncStream { continuation in
            let t = Task { [weak self] in
                var espera: UInt64 = 1
                while !Task.isCancelled {
                    guard let self else { break }
                    let hubo = await self.sesionDeEscucha(continuation)
                    if Task.isCancelled { break }
                    continuation.yield(.conectado(false))
                    espera = hubo ? 1 : min(espera * 2, 30)
                    try? await Task.sleep(nanoseconds: espera * 1_000_000_000)
                }
                continuation.finish()
            }
            lock.lock()
            tarea = t
            lock.unlock()
            continuation.onTermination = { _ in t.cancel() }
        }
    }

    /// Una conexión hasta que se cae. Devuelve si llegó a conectar (para reiniciar la espera).
    private func sesionDeEscucha(_ continuation: AsyncStream<RealtimeMessage>.Continuation) async -> Bool {
        guard let url = ServerAddress.webSocketURL(base: baseURL, after: ultimoEvento) else { return false }
        var req = URLRequest(url: url)
        req.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")
        let ws = session.webSocketTask(with: req)
        fijar(ws)
        ws.resume()
        defer { ws.cancel(with: .goingAway, reason: nil) }
        // El ping confirma que la conexión está abierta sin esperar al primer evento.
        ws.sendPing { error in
            if error == nil { continuation.yield(.conectado(true)) }
        }
        var conectado = false
        while !Task.isCancelled {
            do {
                let m = try await ws.receive()
                if !conectado {
                    conectado = true
                    continuation.yield(.conectado(true))
                }
                let data: Data
                switch m {
                case .string(let s): data = Data(s.utf8)
                case .data(let d): data = d
                @unknown default: continue
                }
                guard let ev = RealtimeEvent.decode(data), ev.type != "ping" else { continue }
                if let id = ev.id, id > 0 { recordar(id) }
                continuation.yield(.evento(ev))
            } catch {
                return conectado
            }
        }
        return conectado
    }
}
