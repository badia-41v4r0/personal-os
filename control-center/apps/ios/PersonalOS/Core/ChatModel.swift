import Foundation
import Observation
import PersonalOSKit

/// Una fila del chat ya preparada para pintar.
struct ChatItem: Identifiable, Equatable {
    enum Tipo: Equatable {
        case usuario
        case asistente
        /// Los pasos que dio Jarvis antes de responder («Ha mirado 3 cosas»).
        case herramientas([String])
        /// El mensaje del canal «encargo»: lo que devolvieron los asistentes, para que Jarvis responda.
        case resultadosEncargo
    }

    let id: String
    var tipo: Tipo
    var texto: String
}

@Observable
@MainActor
final class ChatModel {
    var conversacionId: String?
    var items: [ChatItem] = []
    var encargos: [Encargo] = []
    var historial: [Conversacion] = []
    var subagentes: [Subagente] = []
    var ocupada = false
    var textoEnVivo = ""
    var herramientasEnVivo: [String] = []
    var error: String?
    var cargando = false
    @ObservationIgnored weak var app: AppModel?
    @ObservationIgnored private var sondeo: Task<Void, Never>?

    // MARK: Carga

    /// Primera vez que se abre la pestaña: asistentes mencionables y la conversación más reciente.
    func iniciar() async {
        guard let c = app?.client else { return }
        if subagentes.isEmpty, let r = try? await c.subagentes() { subagentes = r.subagentes }
        await cargarHistorial()
        if conversacionId == nil, let ultima = historial.first {
            await abrir(ultima.id)
        }
    }

    func cargarHistorial() async {
        guard let app, let c = app.client else { return }
        do {
            historial = try await c.conversaciones(asistente: "jarvis")
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    func abrir(_ id: String) async {
        conversacionId = id
        items = []
        encargos = []
        textoEnVivo = ""
        herramientasEnVivo = []
        ocupada = false
        cargando = true
        await recargar()
        cargando = false
    }

    func nueva() {
        conversacionId = nil
        items = []
        encargos = []
        textoEnVivo = ""
        herramientasEnVivo = []
        ocupada = false
        error = nil
        sondeo?.cancel()
    }

    /// Vuelve a pedir la conversación al servidor (mensajes, pasos y estado del turno) y sus encargos.
    func recargar() async {
        guard let app, let c = app.client, let id = conversacionId else { return }
        do {
            let d = try await c.conversacion(id)
            guard conversacionId == id else { return }
            items = Self.construir(d.mensajes)
            ocupada = d.ocupada
            if !d.ocupada {
                textoEnVivo = ""
                herramientasEnVivo = []
            }
            error = nil
        } catch {
            if let m = app.mensaje(error) { self.error = m }
            return
        }
        if let e = try? await c.encargos(conversacion: id), conversacionId == id { encargos = e }
        gestionarSondeo()
    }

    func alReconectar() {
        guard conversacionId != nil else { return }
        Task { await recargar() }
    }

    // MARK: Enviar

    func enviar(_ texto: String) async {
        let t = texto.trimmingCharacters(in: .whitespacesAndNewlines)
        guard let app, let c = app.client, !t.isEmpty, !ocupada else { return }
        error = nil
        do {
            let id: String
            if let actual = conversacionId {
                id = actual
            } else {
                let nueva = try await c.crearConversacion(asistente: "jarvis", texto: t)
                id = nueva.id
                conversacionId = id
            }
            items.append(ChatItem(id: "tmp-\(UUID().uuidString)", tipo: .usuario, texto: t))
            ocupada = true
            textoEnVivo = ""
            herramientasEnVivo = []
            _ = try await c.enviar(conversacion: id, texto: t)
            gestionarSondeo()
            Task { await cargarHistorial() }
        } catch {
            ocupada = false
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    func interrumpir() async {
        guard let app, let c = app.client, let id = conversacionId else { return }
        do {
            try await c.interrumpir(conversacion: id)
            await recargar()
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    // MARK: Eventos en directo

    func manejar(_ e: LiveEvent) {
        switch e {
        case .texto(let s, _, let texto):
            guard s == conversacionId else { return }
            ocupada = true
            textoEnVivo += texto
        case .herramienta(let s, _, let herramienta, let entrada):
            guard s == conversacionId else { return }
            ocupada = true
            herramientasEnVivo.append(entrada.isEmpty ? herramienta : "\(herramienta) \(entrada)")
        case .turno(let estado, _, let s):
            guard s == conversacionId else { return }
            switch estado {
            case .enCola, .empezado:
                ocupada = true
                gestionarSondeo()
            case .terminado, .interrumpido:
                Task { await recargar() }
            }
        case .encargo(_, let s, _, _):
            guard s == conversacionId else { return }
            Task { await recargarEncargos() }
        default:
            break
        }
    }

    private func recargarEncargos() async {
        guard let c = app?.client, let id = conversacionId else { return }
        if let e = try? await c.encargos(conversacion: id), conversacionId == id { encargos = e }
        gestionarSondeo()
    }

    /// Mientras haya un turno o un encargo en marcha se vuelve a mirar cada pocos segundos, por si el WebSocket
    /// se ha perdido algún evento.
    private func gestionarSondeo() {
        let activo = ocupada || encargos.contains { $0.enCurso }
        if activo, sondeo == nil || sondeo?.isCancelled == true {
            sondeo = Task { [weak self] in
                while !Task.isCancelled {
                    try? await Task.sleep(nanoseconds: 4_000_000_000)
                    guard let self, !Task.isCancelled else { return }
                    let sigue = self.ocupada || self.encargos.contains { $0.enCurso }
                    if !sigue { break }
                    await self.recargar()
                }
                self?.sondeo = nil
            }
        }
    }

    // MARK: Menciones con @

    /// La mención a medio escribir al final del texto («@ag»), si la hay.
    static func mencionEnCurso(_ texto: String) -> String? {
        guard let ultimo = texto.split(separator: " ", omittingEmptySubsequences: false).last,
              ultimo.hasPrefix("@"), !texto.hasSuffix(" ") else { return nil }
        return String(ultimo.dropFirst()).lowercased()
    }

    func sugerencias(para texto: String) -> [Subagente] {
        guard let prefijo = Self.mencionEnCurso(texto) else { return [] }
        return subagentes.filter { prefijo.isEmpty || $0.clave.lowercased().hasPrefix(prefijo) || $0.nombre.lowercased().hasPrefix(prefijo) }
    }

    static func insertarMencion(_ clave: String, en texto: String) -> String {
        if mencionEnCurso(texto) != nil, let r = texto.range(of: "@", options: .backwards) {
            return String(texto[..<r.lowerBound]) + "@\(clave) "
        }
        let separador = texto.isEmpty || texto.hasSuffix(" ") || texto.hasSuffix("\n") ? "" : " "
        return texto + separador + "@\(clave) "
    }

    // MARK: Construcción de filas

    /// Agrupa los pasos seguidos en una sola fila y aparta el mensaje de resultados de los encargos.
    static func construir(_ mensajes: [MensajeChat]) -> [ChatItem] {
        var out: [ChatItem] = []
        var pasos: [String] = []
        var primerPaso = 0
        func volcarPasos() {
            if !pasos.isEmpty { out.append(ChatItem(id: "pasos-\(primerPaso)", tipo: .herramientas(pasos), texto: "")) }
            pasos = []
        }
        for m in mensajes {
            if m.rol == "tool" {
                if pasos.isEmpty { primerPaso = m.id }
                pasos.append(m.texto)
                continue
            }
            volcarPasos()
            if m.rol == "user" && m.canal == "encargo" {
                out.append(ChatItem(id: "m-\(m.id)", tipo: .resultadosEncargo, texto: m.texto))
            } else if m.rol == "user" {
                out.append(ChatItem(id: "m-\(m.id)", tipo: .usuario, texto: m.texto))
            } else if m.rol == "assistant" {
                out.append(ChatItem(id: "m-\(m.id)", tipo: .asistente, texto: m.texto))
            }
        }
        volcarPasos()
        return out
    }

    func limpiar() {
        sondeo?.cancel()
        sondeo = nil
        conversacionId = nil
        items = []
        encargos = []
        historial = []
        subagentes = []
        ocupada = false
        textoEnVivo = ""
        herramientasEnVivo = []
        error = nil
    }
}
