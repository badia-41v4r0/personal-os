#if os(macOS)
import Foundation
import Observation
import ServiceManagement
import PersonalOSKit

/// El servidor de Personal OS en este Mac: una máquina virtual Ubuntu (Virtualization.framework) con Personal OS dentro.
///
/// Flujo: descargar la imagen oficial de Ubuntu 26.04 (arm64) y comprobar su SHA-256 → convertirla a disco RAW →
/// crear la clave SSH, la semilla de cloud-init y la NVRAM → arrancar la máquina → cloud-init crea el usuario `pos` y
/// lanza `pos-invitado`, que instala Personal OS contando sus pasos por la consola (`consola.log`) → cuando dice
/// `POS-LISTO`, el panel queda en `http://<IP de la máquina>:8771` (reenviado por socat desde el 8770 de la máquina).
@Observable
@MainActor
final class ServidorMacModel {
    static let shared = ServidorMacModel()

    enum Fase: Equatable {
        case sinInstalar
        case preparando(texto: String, fraccion: Double?)
        case arrancando
        case instalando
        case enMarcha
        case parando
        case parado
        case error(String)
    }

    private(set) var fase: Fase = .sinInstalar
    private(set) var estado = EstadoServidorMac()
    private(set) var progreso = ProgresoConsola.vacio
    private(set) var registro = ""
    private(set) var registroPanel = ""
    private(set) var ip: String?
    private(set) var panelResponde = false
    /// Texto de una acción larga en curso (actualizar, copia, desinstalar…).
    private(set) var trabajando: String?
    private(set) var mensaje: String?
    private(set) var ultimaCopia: URL?
    private(set) var iniciaAlAbrirSesion = false

    private let rutas = RutasServidor()
    private let maquina = MaquinaVirtual()
    @ObservationIgnored private var vigilante: Task<Void, Never>?
    @ObservationIgnored private var activacion: Task<Void, Never>?
    /// Mientras el servidor está encendido, el Mac no se duerme por inactividad (con la tapa cerrada sí, sin corriente).
    @ObservationIgnored private var sinReposo: NSObjectProtocol?
    /// Arranques automáticos recientes (la máquina se para sola al reiniciarse por dentro).
    @ObservationIgnored private var rearranques: [Date] = []

    private init() {
        estado = leerEstado()
        fase = estado.preparada ? .parado : .sinInstalar
        maquina.alTerminar = { [weak self] error in self?.vmTerminada(error) }
        actualizarInicio()
    }

    // MARK: Lo que enseña la interfaz

    var vmActiva: Bool {
        switch fase {
        case .arrancando, .instalando, .enMarcha, .parando: return true
        default: return false
        }
    }

    var urlPanel: URL? {
        guard let ip else { return nil }
        return URL(string: "http://\(ip):\(ServidorMacConst.puertoReenvio)")
    }

    var titulo: String {
        switch fase {
        case .sinInstalar: return "Sin instalar"
        case .preparando: return "Preparando el servidor"
        case .arrancando: return estado.instalada ? "Arrancando" : "Arrancando la máquina virtual"
        case .instalando: return "Instalando Personal OS"
        case .enMarcha: return "En marcha"
        case .parando: return "Parando"
        case .parado: return "Parado"
        case .error: return "Con un problema"
        }
    }

    var subtitulo: String {
        switch fase {
        case .sinInstalar:
            return "Ejecuta tu propio servidor de Personal OS en este Mac, dentro de una máquina virtual Linux. No hace falta instalar nada más."
        case .preparando: return "Esto solo se hace una vez."
        case .arrancando: return "Espera un momento."
        case .instalando: return "La primera vez tarda unos 15 o 30 minutos: descarga e instala todo dentro de la máquina."
        case .enMarcha:
            if let u = urlPanel { return "Panel en \(u.absoluteString)" }
            return "La máquina está en marcha."
        case .parando: return "Apagando la máquina virtual."
        case .parado: return "El servidor no está encendido. Tus datos están en el disco de la máquina."
        case .error(let m): return m
        }
    }

    // MARK: Ciclo de vida de la app

    /// La app acaba de abrirse (o se abrió al iniciar sesión): si el servidor está activado, se enciende.
    func alAbrirApp() {
        actualizarInicio()
        if estado.activado, estado.arrancarAlAbrir, estado.preparada, fase == .parado { activar() }
    }

    /// Instala (si falta) y arranca el servidor.
    func activar() {
        guard activacion == nil, !vmActiva else { return }
        mensaje = nil
        estado.activado = true
        guardarEstado()
        activacion = Task { [weak self] in
            guard let self else { return }
            await self.ejecutarActivacion()
            self.activacion = nil
        }
    }

    func cancelarPreparacion() {
        activacion?.cancel()
    }

    private func ejecutarActivacion() async {
        do {
            // Una instalación a medias hecha con otra versión (p. ej. una app anterior) se empieza de cero: su máquina
            // lleva dentro el instalador viejo.
            if estado.preparada, !estado.instalada, VersionesServidor.refValido(refCompilacion), estado.ref != refCompilacion {
                empezarDeCero()
            }
            if !estado.preparada { try await prepararDisco() }
            try await arrancarVM()
        } catch is CancellationError {
            fase = estado.preparada ? .parado : .sinInstalar
        } catch {
            if (error as? URLError)?.code == .cancelled {
                fase = estado.preparada ? .parado : .sinInstalar
            } else {
                fase = .error(error.localizedDescription)
            }
        }
    }

    /// Borra la máquina a medio instalar (no hay datos tuyos aún) conservando tus preferencias.
    private func empezarDeCero() {
        let activado = estado.activado, alAbrir = estado.arrancarAlAbrir
        maquina.liberar()
        try? FileManager.default.removeItem(at: rutas.raiz)
        estado = EstadoServidorMac()
        estado.activado = activado
        estado.arrancarAlAbrir = alAbrir
        guardarEstado()
        progreso = .vacio
        registro = ""
        mensaje = "Había una instalación a medias de otra versión: se empieza de nuevo."
    }

    // MARK: Preparar el disco

    private func poner(_ texto: String, _ fraccion: Double?) {
        fase = .preparando(texto: texto, fraccion: fraccion)
    }

    private func prepararDisco() async throws {
        guard MaquinaVirtual.compatible else {
            throw ErrorServidor("Este Mac no puede ejecutar máquinas virtuales con Virtualization.framework (hace falta un Mac con chip de Apple).")
        }
        let fm = FileManager.default
        try fm.createDirectory(at: rutas.descargas, withIntermediateDirectories: true)
        let libre = try rutas.raiz.resourceValues(forKeys: [.volumeAvailableCapacityForImportantUsageKey])
            .volumeAvailableCapacityForImportantUsage
        if let libre, libre < ServidorMacConst.espacioLibreMinimoBytes {
            throw ErrorServidor("Hace falta al menos 12 GB libres en el disco para preparar el servidor.")
        }

        poner("Buscando la última versión de Personal OS", nil)
        let ref = await resolverRef()
        try Task.checkCancellation()

        poner("Comprobando la imagen de Ubuntu", nil)
        let sumas = try await descargarTexto(ImagenUbuntu.urlSumas)
        guard let esperado = ImagenUbuntu.hashEsperado(sumas: sumas) else {
            throw ErrorServidor("No se encontró la huella (SHA-256) de la imagen de Ubuntu en la lista oficial.")
        }
        let imagen = rutas.imagenDescargada
        if !(await hashCoincide(imagen, esperado)) {
            try Task.checkCancellation()
            poner("Descargando Ubuntu 26.04 (unos 900 MB)", 0)
            let descargador = Descargador(destino: imagen) { f in
                Task { @MainActor in ServidorMacModel.shared.poner("Descargando Ubuntu 26.04 (unos 900 MB)", f) }
            }
            try await descargador.descargar(ImagenUbuntu.urlImagen)
            poner("Verificando la descarga", nil)
            guard await hashCoincide(imagen, esperado) else {
                try? fm.removeItem(at: imagen)
                throw ErrorServidor("La imagen descargada no coincide con la huella oficial de Ubuntu. Inténtalo de nuevo.")
            }
        }
        try Task.checkCancellation()

        poner("Preparando el disco de la máquina virtual", 0)
        let temporal = rutas.discoTemporal
        let origen = imagen
        try await Task.detached(priority: .utility) {
            try Qcow2.convertirARaw(origen: origen, destino: temporal) { f in
                Task { @MainActor in ServidorMacModel.shared.poner("Preparando el disco de la máquina virtual", f) }
            }
            // Disco de 64 GB disperso: solo ocupa lo que la máquina escriba (cloud-init amplía la partición al arrancar).
            let h = try FileHandle(forWritingTo: temporal)
            defer { try? h.close() }
            try h.truncate(atOffset: ServidorMacConst.discoBytes)
        }.value
        try? fm.removeItem(at: rutas.disco)
        try fm.moveItem(at: temporal, to: rutas.disco)

        poner("Creando la clave de acceso y la configuración inicial", nil)
        estado.ref = ref
        try await crearClaveSSH()
        try await crearSemilla(ref: ref)
        try? fm.removeItem(at: rutas.nvram)
        try? fm.removeItem(at: rutas.consola)
        try? fm.removeItem(at: imagen)

        estado.preparada = true
        guardarEstado()
    }

    private func resolverRef() async -> String {
        if VersionesServidor.refValido(refCompilacion) { return refCompilacion }
        var peticion = URLRequest(url: VersionesServidor.urlUltimaRelease)
        peticion.timeoutInterval = 10
        peticion.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")
        peticion.setValue("PersonalOS-Mac", forHTTPHeaderField: "User-Agent")
        let datos = try? await URLSession.shared.data(for: peticion).0
        return VersionesServidor.resolver(respuestaGitHub: datos)
    }

    private func descargarTexto(_ url: URL) async throws -> String {
        let (datos, respuesta) = try await URLSession.shared.data(from: url)
        if let r = respuesta as? HTTPURLResponse, !(200..<300).contains(r.statusCode) {
            throw ErrorServidor("No se pudo leer la lista de huellas de Ubuntu (HTTP \(r.statusCode)).")
        }
        return String(decoding: datos, as: UTF8.self)
    }

    private func hashCoincide(_ archivo: URL, _ esperado: String) async -> Bool {
        guard FileManager.default.fileExists(atPath: archivo.path) else { return false }
        let h = try? await Task.detached(priority: .utility) { try Sha256Archivo.hash(de: archivo) }.value
        return h == esperado
    }

    private func crearClaveSSH() async throws {
        let fm = FileManager.default
        let carpeta = rutas.claveSSH.deletingLastPathComponent()
        try fm.createDirectory(at: carpeta, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
        try? fm.removeItem(at: rutas.claveSSH)
        try? fm.removeItem(at: rutas.clavePublica)
        let r = await Proceso.ejecutar("/usr/bin/ssh-keygen",
                                       ["-t", "ed25519", "-N", "", "-C", "personal-os-mac", "-q", "-f", rutas.claveSSH.path])
        guard r.codigo == 0, fm.fileExists(atPath: rutas.clavePublica.path) else {
            throw ErrorServidor("No se pudo crear la clave SSH: \(r.salida)")
        }
    }

    /// La semilla de cloud-init (NoCloud): un ISO con la etiqueta `cidata` que lleva `user-data` y `meta-data`.
    private func crearSemilla(ref: String) async throws {
        let fm = FileManager.default
        let clave = try String(contentsOf: rutas.clavePublica, encoding: .utf8)
        guard let userData = CloudInit.userData(clavePublica: clave, ref: ref, zonaHoraria: TimeZone.current.identifier) else {
            throw ErrorServidor("La clave SSH generada no es válida.")
        }
        let carpeta = rutas.raiz.appendingPathComponent("semilla-origen", isDirectory: true)
        try? fm.removeItem(at: carpeta)
        try fm.createDirectory(at: carpeta, withIntermediateDirectories: true)
        defer { try? fm.removeItem(at: carpeta) }
        try userData.write(to: carpeta.appendingPathComponent("user-data"), atomically: true, encoding: .utf8)
        try CloudInit.metaData(idInstancia: estado.idInstancia)
            .write(to: carpeta.appendingPathComponent("meta-data"), atomically: true, encoding: .utf8)
        try? fm.removeItem(at: rutas.semilla)
        // hdiutil viene con todos los Mac: crea el ISO 9660 + Joliet con la etiqueta «cidata».
        let r = await Proceso.ejecutar("/usr/bin/hdiutil",
                                       ["makehybrid", "-iso", "-joliet", "-default-volume-name", "cidata",
                                        "-o", rutas.semilla.path, carpeta.path])
        guard r.codigo == 0, fm.fileExists(atPath: rutas.semilla.path) else {
            throw ErrorServidor("No se pudo crear el disco de configuración inicial: \(r.salida)")
        }
    }

    // MARK: Arrancar y parar

    private func arrancarVM() async throws {
        fase = .arrancando
        ip = nil
        panelResponde = false
        let fm = FileManager.default
        // Mientras no esté instalado se conserva el registro (para ver todos los pasos); después se empieza de cero.
        if estado.instalada || !fm.fileExists(atPath: rutas.consola.path) {
            fm.createFile(atPath: rutas.consola.path, contents: nil)
        }
        let consola = try FileHandle(forWritingTo: rutas.consola)
        _ = try consola.seekToEnd()
        let recursos = RecursosVM.calcular(nucleos: ProcessInfo.processInfo.activeProcessorCount,
                                           memoriaFisicaBytes: ProcessInfo.processInfo.physicalMemory)
        try await maquina.arrancar(rutas: rutas, recursos: recursos, consola: consola)
        if sinReposo == nil {
            sinReposo = ProcessInfo.processInfo.beginActivity(options: [.idleSystemSleepDisabled, .userInitiated],
                                                              reason: "Servidor de Personal OS en marcha")
        }
        fase = estado.instalada ? .arrancando : .instalando
        iniciarVigilante()
    }

    private func vmTerminada(_ error: Error?) {
        guard fase != .parado else { return }
        let pedida = fase == .parando
        vigilante?.cancel()
        vigilante = nil
        maquina.liberar()
        panelResponde = false
        if let a = sinReposo { ProcessInfo.processInfo.endActivity(a); sinReposo = nil }
        // Si no la paraste tú, se vuelve a encender sola: en Virtualization.framework un reinicio del Linux de dentro
        // para la máquina, y la instalación sigue donde iba al arrancar. Como mucho 5 veces cada 10 minutos.
        if !pedida, estado.activado {
            let ahora = Date()
            rearranques = rearranques.filter { ahora.timeIntervalSince($0) < 600 } + [ahora]
            if rearranques.count <= 5 {
                anotarEnConsola("POS-AVISO La máquina virtual se ha parado\(error.map { " (\($0.localizedDescription))" } ?? ""); se vuelve a arrancar.")
                fase = .parado
                Task { [weak self] in
                    try? await Task.sleep(for: .seconds(3))
                    self?.activar()
                }
                return
            }
        }
        if let error, !pedida {
            fase = .error("La máquina virtual se ha detenido: \(error.localizedDescription)")
        } else {
            fase = .parado
        }
    }

    /// Para el servidor: primero se pide al sistema invitado que se apague; si no lo hace, se le ordena por SSH y, como
    /// último recurso, se corta la máquina.
    func parar() async {
        guard vmActiva, fase != .parando else { return }
        fase = .parando
        do { try maquina.pedirApagado() } catch {}
        if await esperarParada(12) { vmTerminada(nil); return }
        if ip != nil { _ = await ssh("sudo systemctl poweroff") }
        if await esperarParada(60) { vmTerminada(nil); return }
        await maquina.forzarParada()
        vmTerminada(nil)
    }

    private func esperarParada(_ segundos: Double) async -> Bool {
        let limite = Date().addingTimeInterval(segundos)
        while Date() < limite {
            if maquina.detenida { return true }
            try? await Task.sleep(for: .milliseconds(500))
        }
        return maquina.detenida
    }

    // MARK: Vigilante (consola, dirección, panel)

    private func iniciarVigilante() {
        vigilante?.cancel()
        vigilante = Task { [weak self] in
            while !Task.isCancelled {
                guard let self else { return }
                await self.refrescar()
                try? await Task.sleep(for: .seconds(2))
            }
        }
    }

    private func refrescar() async {
        leerConsola()
        descubrirIP()
        if let url = urlPanel {
            panelResponde = await sondear(url)
        } else {
            panelResponde = false
        }
        if progreso.listo, !estado.instalada {
            estado.instalada = true
            guardarEstado()
        }
        if let ip, estado.instalada, estado.ultimaIP != ip {
            estado.ultimaIP = ip
            guardarEstado()
        }
        actualizarFase()
    }

    private func actualizarFase() {
        guard maquina.corriendo else { return }
        switch fase {
        case .parando, .preparando, .error, .parado, .sinInstalar: return
        default: break
        }
        if estado.instalada {
            fase = (panelResponde || trabajando != nil) ? .enMarcha : .arrancando
        } else {
            fase = .instalando
        }
    }

    /// Deja una línea en el registro de la consola (lo que se ve en la pantalla del servidor).
    private func anotarEnConsola(_ linea: String) {
        guard let h = try? FileHandle(forWritingTo: rutas.consola) else { return }
        defer { try? h.close() }
        _ = try? h.seekToEnd()
        try? h.write(contentsOf: Data((linea + "\n").utf8))
    }

    private func leerConsola() {
        guard let h = try? FileHandle(forReadingFrom: rutas.consola) else { return }
        defer { try? h.close() }
        let tamano = (try? h.seekToEnd()) ?? 0
        let maximo: UInt64 = 2_000_000
        try? h.seek(toOffset: tamano > maximo ? tamano - maximo : 0)
        let datos = (try? h.readToEnd()) ?? Data()
        let texto = String(decoding: datos, as: UTF8.self)
        let nuevo = Consola.analizar(texto)
        if nuevo != progreso { progreso = nuevo }
        let ultimas = Consola.ultimasLineas(texto, 300)
        if ultimas != registro { registro = ultimas }
    }

    /// La dirección de la máquina: la concesión DHCP de macOS para su MAC fija o, si no se puede leer, la que cuenta la consola.
    private func descubrirIP() {
        var nueva = progreso.ip
        if let t = try? String(contentsOfFile: "/var/db/dhcpd_leases", encoding: .utf8),
           let i = Concesiones.ip(deMac: ServidorMacConst.macInvitado, en: t) {
            nueva = i
        }
        if nueva != ip { ip = nueva }
    }

    private func sondear(_ base: URL) async -> Bool {
        var peticion = URLRequest(url: base.appendingPathComponent("api/v1/health"))
        peticion.timeoutInterval = 3
        guard let (_, respuesta) = try? await URLSession.shared.data(for: peticion),
              let http = respuesta as? HTTPURLResponse else { return false }
        return (200..<300).contains(http.statusCode)
    }

    // MARK: SSH (con la clave que generó la app; solo la red NAT del Mac llega a la máquina)

    private func ssh(_ comando: String) async -> Proceso.Resultado {
        guard let ip else { return Proceso.Resultado(codigo: -1, salida: "La máquina aún no tiene dirección.") }
        return await Proceso.ejecutar("/usr/bin/ssh", [
            "-i", rutas.claveSSH.path,
            "-o", "IdentitiesOnly=yes", "-o", "BatchMode=yes",
            "-o", "StrictHostKeyChecking=no", "-o", "UserKnownHostsFile=/dev/null",
            "-o", "ConnectTimeout=8", "-o", "ServerAliveInterval=15", "-o", "LogLevel=ERROR",
            "\(ServidorMacConst.usuarioInvitado)@\(ip)", comando,
        ])
    }

    // MARK: Acciones del usuario

    /// Actualizar a la última versión (o reintentar una instalación que falló): el mismo guion que la instalación.
    func actualizar(reintento: Bool = false) {
        guard trabajando == nil, vmActiva else { return }
        Task {
            guard ip != nil else { mensaje = "La máquina aún no tiene dirección: espera un momento."; return }
            trabajando = reintento ? "Reintentando la instalación…" : "Actualizando Personal OS…"
            mensaje = nil
            defer { trabajando = nil }
            let ref = await resolverRef()
            let r = await ssh("sudo /usr/local/bin/pos-aprovisionar \(ref)")
            if r.codigo == 0 {
                estado.ref = ref
                guardarEstado()
                mensaje = "Personal OS está al día (\(ref))."
            } else {
                let fin = r.salida.split(whereSeparator: \.isNewline).suffix(3).joined(separator: " ")
                mensaje = "No se pudo completar: \(fin)"
            }
        }
    }

    func cargarRegistroPanel() async {
        guard ip != nil else { registroPanel = "La máquina aún no tiene dirección."; return }
        let r = await ssh("journalctl --user -u pos-cc-backend.service -n 150 --no-pager 2>&1 | tail -n 150")
        registroPanel = r.salida.isEmpty ? "(sin registros)" : r.salida
    }

    /// Copia del disco con la máquina parada (en APFS el sistema la clona y casi no ocupa hasta que cambien).
    func copiaDeSeguridad() async {
        guard !vmActiva else { mensaje = "Para hacer la copia, para primero el servidor."; return }
        guard trabajando == nil else { return }
        trabajando = "Haciendo la copia de seguridad…"
        mensaje = nil
        defer { trabajando = nil }
        let formato = DateFormatter()
        formato.locale = Locale(identifier: "en_US_POSIX")
        formato.dateFormat = "yyyyMMdd-HHmmss"
        let destino = rutas.copias.appendingPathComponent("servidor-\(formato.string(from: Date()))", isDirectory: true)
        let r = rutas
        do {
            try await Task.detached(priority: .utility) {
                let fm = FileManager.default
                try fm.createDirectory(at: destino, withIntermediateDirectories: true)
                for origen in [r.disco, r.nvram, r.identificador, r.estado] where fm.fileExists(atPath: origen.path) {
                    try fm.copyItem(at: origen, to: destino.appendingPathComponent(origen.lastPathComponent))
                }
            }.value
            ultimaCopia = destino
            mensaje = "Copia hecha en \(destino.path)"
        } catch {
            try? FileManager.default.removeItem(at: destino)
            mensaje = "No se pudo hacer la copia: \(error.localizedDescription)"
        }
    }

    /// Borra la máquina virtual y todo lo del servidor (no toca las copias de seguridad).
    func desinstalar() async {
        trabajando = "Desinstalando el servidor…"
        defer { trabajando = nil }
        activacion?.cancel()
        activacion = nil
        if vmActiva || !maquina.detenida {
            await maquina.forzarParada()
            vmTerminada(nil)
        }
        vigilante?.cancel()
        vigilante = nil
        maquina.liberar()
        try? FileManager.default.removeItem(at: rutas.raiz)
        estado = EstadoServidorMac()
        progreso = .vacio
        registro = ""
        registroPanel = ""
        ip = nil
        panelResponde = false
        fase = .sinInstalar
        if SMAppService.mainApp.status == .enabled { try? await SMAppService.mainApp.unregister() }
        actualizarInicio()
        mensaje = "El servidor se ha desinstalado."
    }

    func ponerArrancarAlAbrir(_ valor: Bool) {
        estado.arrancarAlAbrir = valor
        guardarEstado()
    }

    func marcarContrasenaElegida() {
        estado.contrasenaElegida = true
        guardarEstado()
    }

    func olvidarMensaje() { mensaje = nil }

    // MARK: Abrir al iniciar sesión

    func ponerInicioAutomatico(_ activar: Bool) {
        do {
            if activar { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
        } catch {
            mensaje = "No se pudo cambiar el inicio automático: \(error.localizedDescription)"
        }
        actualizarInicio()
        if activar, SMAppService.mainApp.status == .requiresApproval {
            mensaje = "Falta aprobarlo en Ajustes del Sistema → General → Ítems de inicio."
        }
    }

    private func actualizarInicio() {
        iniciaAlAbrirSesion = SMAppService.mainApp.status == .enabled
    }

    // MARK: Estado en disco

    private func leerEstado() -> EstadoServidorMac {
        guard let d = try? Data(contentsOf: rutas.estado),
              let e = try? JSONDecoder().decode(EstadoServidorMac.self, from: d) else { return EstadoServidorMac() }
        return e
    }

    private func guardarEstado() {
        try? FileManager.default.createDirectory(at: rutas.raiz, withIntermediateDirectories: true)
        if let d = try? JSONEncoder().encode(estado) { try? d.write(to: rutas.estado, options: .atomic) }
    }
}
#endif
