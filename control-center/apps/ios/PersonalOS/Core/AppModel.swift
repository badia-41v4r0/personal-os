import SwiftUI
import PersonalOSKit

enum AppTab: Hashable {
    case hoy, agenda, jarvis, bandeja, areas
    /// Solo se usa en Mac (barra lateral); en iPhone los ajustes cuelgan de Áreas.
    case ajustes
}

struct AreaDestino: Identifiable, Hashable {
    let ruta: String
    let titulo: String
    var id: String { ruta }
}

/// El estado de toda la app: sesión, pestaña, conexión en tiempo real y los modelos de cada pantalla.
@Observable
@MainActor
final class AppModel {
    var sesion: SesionGuardada?
    var tab: AppTab = .hoy
    var areaAbierta: AreaDestino?
    var avisosSinLeer = 0
    var porDecidir = 0
    var conectado = false
    var instancia: Instancia?
    /// Mensaje para la pantalla de emparejar cuando la sesión se cerró sola.
    var avisoDeSesion: String?
    /// Mac: el chat con Jarvis acoplado como columna a la derecha (como la pantalla dividida del panel).
    var chatAcoplado = true
    /// Mac: se incrementa para pedir que el campo del chat coja el foco (⌘J).
    var enfocarChat = 0

    let inicio = InicioModel()
    let chat = ChatModel()
    let bandeja = BandejaModel()
    let agenda = AgendaModel()
    let tareas = TareasModel()
    let gym = GymModel()

    @ObservationIgnored private var realtime: RealtimeClient?
    @ObservationIgnored private var escucha: Task<Void, Never>?

    init() {
        sesion = Llavero.leer()
        inicio.app = self
        chat.app = self
        bandeja.app = self
        agenda.app = self
        tareas.app = self
        gym.app = self
        if let guardado = UserDefaults.standard.object(forKey: "chatAcoplado") as? Bool { chatAcoplado = guardado }
        Notifier.shared.configurar()
        Notifier.shared.alAbrir = { [weak self] ruta, aviso in
            self?.abrir(DeepLink.target(ruta: ruta, aviso: aviso))
        }
    }

    // MARK: Sesión

    var client: APIClient? {
        guard let s = sesion, let url = URL(string: s.servidor) else { return nil }
        return APIClient(baseURL: url, token: s.token)
    }

    var nombreAsistente: String {
        let n = instancia?.asistente ?? ""
        return n.isEmpty ? "Jarvis" : n
    }

    var nombreUsuario: String {
        let n = instancia?.nombre ?? ""
        return n.isEmpty ? (sesion?.usuario ?? "") : n
    }

    var esAdmin: Bool { sesion?.rol == "admin" }

    func emparejado(servidor: URL, resultado: PairingResult) {
        let s = SesionGuardada(servidor: servidor.absoluteString, token: resultado.token, usuario: resultado.username,
                               rol: resultado.role, dispositivoId: resultado.deviceId,
                               debeCambiarContrasena: resultado.mustChangePassword)
        Llavero.guardar(s)
        avisoDeSesion = nil
        sesion = s
        tab = .hoy
        Notifier.shared.pedirPermiso()
        Task { await arrancar() }
    }

    func cerrarSesion() async {
        if let c = client, let s = sesion {
            try? await c.cerrarSesion(dispositivo: s.dispositivoId)
        }
        olvidar(mensaje: nil)
    }

    func olvidar(mensaje: String?) {
        let id = sesion?.dispositivoId
        detener()
        Llavero.borrar()
        if let id { UserDefaults.standard.removeObject(forKey: Self.claveCursor(id)) }
        Notifier.shared.poner(insignia: 0)
        sesion = nil
        instancia = nil
        avisosSinLeer = 0
        porDecidir = 0
        areaAbierta = nil
        inicio.limpiar()
        chat.limpiar()
        bandeja.limpiar()
        agenda.limpiar()
        tareas.limpiar()
        gym.limpiar()
        avisoDeSesion = mensaje
    }

    /// Convierte un error en texto para la pantalla. Si el servidor dice 401, la sesión ya no vale y se cierra.
    /// Devuelve nil si no hay nada que enseñar (petición cancelada).
    func mensaje(_ error: Error) -> String? {
        if error is CancellationError { return nil }
        if let e = error as? APIError, e.esNoAutorizado {
            olvidar(mensaje: "Tu sesión ha caducado o se ha cerrado desde el panel. Vuelve a emparejar \(Plataforma.equipo).")
            return nil
        }
        return error.localizedDescription
    }

    // MARK: Ciclo de vida

    func escena(_ fase: ScenePhase) {
        switch fase {
        case .active:
            if sesion != nil { Task { await arrancar() } }
        case .background:
            // En iPhone iOS suspende la app: se cierra la conexión. En Mac la app sigue viva con la ventana
            // cerrada, y se mantiene conectada para seguir mostrando los avisos.
            #if os(iOS)
            detener()
            #endif
        default:
            break
        }
    }

    func arrancar() async {
        guard sesion != nil else { return }
        await refrescarContadores()
        if instancia == nil { await cargarInstancia() }
        await conectarTiempoReal()
    }

    func detener() {
        realtime?.stop()
        realtime = nil
        escucha?.cancel()
        escucha = nil
        conectado = false
    }

    func cargarInstancia() async {
        guard let c = client else { return }
        do { instancia = try await c.instancia() } catch { _ = mensaje(error) }
    }

    func refrescarContadores() async {
        guard let c = client else { return }
        do {
            let n = try await c.contarAvisos()
            avisosSinLeer = n.unread
            porDecidir = n.porDecidir
            Notifier.shared.poner(insignia: n.unread + n.porDecidir)
        } catch {
            _ = mensaje(error)
        }
    }

    var pendientesBandeja: Int { avisosSinLeer + porDecidir }

    // MARK: Tiempo real

    private static func claveCursor(_ dispositivo: Int) -> String { "ultimoEvento.\(dispositivo)" }

    private func conectarTiempoReal() async {
        guard realtime == nil, let s = sesion, let url = URL(string: s.servidor) else { return }
        let clave = Self.claveCursor(s.dispositivoId)
        var desde = UserDefaults.standard.integer(forKey: clave)
        if desde == 0, let c = client, let cursor = try? await c.cursorEventos() { desde = cursor }
        guard realtime == nil, sesion?.dispositivoId == s.dispositivoId else { return }
        let rt = RealtimeClient(baseURL: url, token: s.token, ultimoId: desde)
        realtime = rt
        let flujo = rt.start()
        escucha = Task { [weak self] in
            for await mensaje in flujo {
                guard let self else { return }
                switch mensaje {
                case .conectado(let ok):
                    let estabaCaido = !self.conectado
                    self.conectado = ok
                    if ok {
                        if estabaCaido { self.chat.alReconectar() }
                    } else {
                        // Si el servidor ya no reconoce el token, esta llamada cierra la sesión.
                        await self.refrescarContadores()
                    }
                case .evento(let e):
                    UserDefaults.standard.set(rt.ultimoEvento, forKey: clave)
                    self.procesar(e)
                }
            }
        }
    }

    private func procesar(_ e: RealtimeEvent) {
        switch e.live {
        case .aviso(let a):
            avisosSinLeer += 1
            if a.level != "silent" { Notifier.shared.mostrar(a) }
            Notifier.shared.poner(insignia: pendientesBandeja)
            Task { await bandeja.cargar() }
        case .configuracion:
            Task { await cargarInstancia() }
        case .texto, .herramienta, .turno, .encargo:
            chat.manejar(e.live)
        case .otro(let tipo):
            if tipo.hasPrefix("action") || tipo.hasPrefix("approval") {
                Task {
                    await refrescarContadores()
                    await bandeja.cargar()
                }
            } else if tipo.hasPrefix("tasks.") {
                Task {
                    await agenda.cargar()
                    if tareas.cargado { await tareas.cargar() }
                }
            } else if tipo.hasPrefix("gym.") {
                if gym.cargado { Task { await gym.cargar() } }
            }
        }
    }

    // MARK: Navegación

    func abrir(_ destino: DeepLinkTarget) {
        guard sesion != nil else { return }
        switch destino {
        case .inicio:
            tab = .hoy
        case .bandeja(let aviso):
            tab = .bandeja
            if let aviso { Task { await bandeja.marcarLeida(id: aviso) } }
        case .agenda:
            tab = .agenda
        case .jarvis(let id):
            tab = .jarvis
            if let id { Task { await chat.abrir(id) } }
        case .area(let ruta):
            tab = .areas
            areaAbierta = AreaDestino(ruta: ruta, titulo: tituloDeArea(ruta))
        }
    }

    /// Mac (⌘J): lleva el foco al chat con Jarvis, abriendo la columna si estaba cerrada.
    func enfocarJarvis() {
        Task {
            if tab != .jarvis && !chatAcoplado {
                chatAcoplado = true
                UserDefaults.standard.set(true, forKey: "chatAcoplado")
                try? await Task.sleep(for: .milliseconds(300))
            }
            enfocarChat += 1
        }
    }

    /// Mac (⌘N): conversación nueva y foco en el campo de texto.
    func nuevaConversacion() {
        Task {
            if tab != .jarvis && !chatAcoplado {
                chatAcoplado = true
                UserDefaults.standard.set(true, forKey: "chatAcoplado")
                try? await Task.sleep(for: .milliseconds(500))
            }
            chat.nueva()
            enfocarChat += 1
        }
    }

    func abrir(url: URL) {
        if let d = DeepLink.parse(url) { abrir(d) }
    }

    func abrirRuta(_ ruta: String) {
        abrir(DeepLink.target(ruta: ruta))
    }

    func tituloDeArea(_ ruta: String) -> String {
        instancia?.modulos.first(where: { $0.web?.contains(ruta) == true })?.nombre ?? "Panel"
    }
}
