#if os(macOS)
import SwiftUI
import AppKit
import PersonalOSKit

/// Ajustes → «Servidor en este Mac»: resumen y acceso al gestor.
@MainActor
struct SeccionServidorMac: View {
    @State private var mostrar = false
    private let servidor = ServidorMacModel.shared

    var body: some View {
        Section("Servidor en este Mac") {
            VStack(alignment: .leading, spacing: 4) {
                Text(servidor.titulo).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                Text(servidor.subtitulo).font(.footnote).foregroundStyle(Calma.t2)
            }
            .accessibilityElement(children: .combine)
            Button(servidor.estado.preparada ? "Gestionar el servidor…" : "Instalar el servidor en este Mac…") { mostrar = true }
                .sheet(isPresented: $mostrar) { HojaServidorMac() }
        }
    }
}

/// El gestor del servidor en una hoja (desde Ajustes o desde la pantalla de conectar).
@MainActor
struct HojaServidorMac: View {
    @Environment(\.dismiss) private var cerrar

    var body: some View {
        VStack(spacing: 0) {
            HStack {
                Text("Servidor en este Mac").font(.titular(.title2)).foregroundStyle(Calma.ink)
                Spacer()
                Button("Cerrar") { cerrar() }.keyboardShortcut(.cancelAction)
            }
            .padding(.horizontal, 24)
            .padding(.vertical, 14)
            Divider()
            ServidorMacView()
        }
        .tamanoDeHoja(ancho: 640, alto: 680)
        .fondoCalma()
    }
}

@MainActor
struct ServidorMacView: View {
    @Environment(AppModel.self) private var app
    private let servidor = ServidorMacModel.shared
    @State private var verRegistro = false
    @State private var verRegistroPanel = false
    @State private var conectando = false
    @State private var desinstalando = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 18) {
                cabecera
                cuerpo
                if let m = servidor.mensaje {
                    HStack(alignment: .top) {
                        Image(systemName: "info.circle").foregroundStyle(Calma.info)
                        Text(m).font(.subheadline).foregroundStyle(Calma.ink).textSelection(.enabled)
                        Spacer()
                        Button("Ocultar") { servidor.olvidarMensaje() }.font(.footnote)
                    }
                    .padding(12)
                    .background(Calma.infoSoft, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
                }
                if servidor.estado.preparada { ajustes }
                registros
            }
            .padding(24)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .sheet(isPresented: $conectando) { ConectarServidorLocalView() }
        .sheet(isPresented: $desinstalando) { DesinstalarServidorView() }
    }

    // MARK: Cabecera

    private var cabecera: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack(spacing: 10) {
                Circle().fill(colorEstado).frame(width: 12, height: 12)
                Text(servidor.titulo).font(.titular(.title2)).foregroundStyle(Calma.ink)
            }
            .accessibilityElement(children: .combine)
            Text(servidor.subtitulo).font(.subheadline).foregroundStyle(Calma.t2)
            if let t = servidor.trabajando {
                HStack(spacing: 8) { ProgressView().controlSize(.small); Text(t).font(.subheadline) }
            }
        }
    }

    private var colorEstado: Color {
        switch servidor.fase {
        case .enMarcha: return Calma.acc
        case .error: return Calma.bad
        case .sinInstalar, .parado: return Calma.t3
        default: return Calma.warn
        }
    }

    // MARK: Según la fase

    @ViewBuilder
    private var cuerpo: some View {
        switch servidor.fase {
        case .sinInstalar:
            sinInstalar
        case .preparando(let texto, let fraccion):
            VStack(alignment: .leading, spacing: 10) {
                Text(texto).font(.subheadline.weight(.semibold))
                if let fraccion { ProgressView(value: fraccion) } else { ProgressView().progressViewStyle(.linear) }
                Button("Cancelar") { servidor.cancelarPreparacion() }.buttonStyle(EstiloBotonSuave(tono: .neutro))
            }
            .modifier(TarjetaCalma())
        case .arrancando, .instalando:
            arrancandoOInstalando
        case .enMarcha:
            enMarcha
        case .parando:
            ProgressView("Esperando a que la máquina se apague…")
        case .parado:
            parado
        case .error(let m):
            VStack(alignment: .leading, spacing: 12) {
                BannerError(mensaje: m)
                HStack {
                    Button("Reintentar") { servidor.activar() }.buttonStyle(EstiloBotonSuave())
                    if servidor.estado.preparada || servidor.estado.activado {
                        Button("Desinstalar…") { desinstalando = true }.buttonStyle(EstiloBotonSuave(tono: .bad))
                    }
                }
            }
        }
    }

    private var sinInstalar: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("Qué pasa al instalarlo").font(.subheadline.weight(.semibold))
            VStack(alignment: .leading, spacing: 6) {
                Text("• Se descarga Ubuntu Server 26.04 LTS (unos 900 MB, oficial y con su huella comprobada).")
                Text("• Se crea una máquina virtual con la mitad de los núcleos de tu Mac y de 4 a 8 GB de memoria. Usa hasta 64 GB de disco, pero solo ocupa lo que escriba.")
                Text("• Dentro se instala Personal OS. Tarda entre 15 y 30 minutos y puedes seguir los pasos aquí.")
                Text("• Después se queda en la barra de menús para que el servidor siga en marcha aunque cierres la ventana.")
            }
            .font(.footnote)
            .foregroundStyle(Calma.t2)
            Button("Instalar el servidor en este Mac") { servidor.activar() }
                .buttonStyle(EstiloBotonPrincipal())
            Text("Hace falta un Mac con chip de Apple, macOS 14 o posterior, conexión a internet y unos 12 GB libres.")
                .font(.footnote)
                .foregroundStyle(Calma.t3)
        }
    }

    private var pasosVisibles: Bool {
        !servidor.progreso.pasos.isEmpty && (!servidor.estado.instalada || servidor.trabajando != nil || servidor.progreso.error != nil)
    }

    private var arrancandoOInstalando: some View {
        VStack(alignment: .leading, spacing: 12) {
            if pasosVisibles { pasos } else {
                HStack(spacing: 8) { ProgressView().controlSize(.small); Text("Arrancando la máquina virtual…").font(.subheadline) }
            }
            if let e = servidor.progreso.error {
                BannerError(mensaje: e)
                Button("Reintentar la instalación") { servidor.actualizar(reintento: true) }.buttonStyle(EstiloBotonSuave())
            }
            Button("Parar") { Task { await servidor.parar() } }.buttonStyle(EstiloBotonSuave(tono: .neutro))
        }
    }

    private var pasos: some View {
        VStack(alignment: .leading, spacing: 8) {
            ForEach(servidor.progreso.pasos) { paso in
                HStack(spacing: 10) {
                    switch paso.estado {
                    case .hecho: Image(systemName: "checkmark.circle.fill").foregroundStyle(Calma.acc)
                    case .enCurso: ProgressView().controlSize(.small)
                    case .fallido: Image(systemName: "xmark.octagon.fill").foregroundStyle(Calma.bad)
                    }
                    Text(paso.titulo).font(.subheadline).foregroundStyle(Calma.ink)
                    Spacer()
                }
                .accessibilityElement(children: .combine)
            }
        }
        .modifier(TarjetaCalma())
    }

    private var enMarcha: some View {
        VStack(alignment: .leading, spacing: 12) {
            if pasosVisibles { pasos }
            Button(app.sesion?.servidor == servidor.urlPanel?.absoluteString ? "Esta app ya usa este servidor" : "Usar este servidor en la app") {
                conectando = true
            }
            .buttonStyle(EstiloBotonPrincipal())
            .disabled(app.sesion?.servidor == servidor.urlPanel?.absoluteString || servidor.urlPanel == nil)
            HStack {
                Button("Abrir el panel en el navegador") { if let u = servidor.urlPanel { Plataforma.abrir(u) } }
                    .buttonStyle(EstiloBotonSuave(tono: .info))
                    .disabled(servidor.urlPanel == nil)
                Button("Actualizar Personal OS") { servidor.actualizar() }
                    .buttonStyle(EstiloBotonSuave())
                    .disabled(servidor.trabajando != nil)
                Button("Parar el servidor") { Task { await servidor.parar() } }
                    .buttonStyle(EstiloBotonSuave(tono: .neutro))
            }
        }
    }

    private var parado: some View {
        HStack {
            Button("Arrancar el servidor") { servidor.activar() }.buttonStyle(EstiloBotonSuave())
            Button("Copia de seguridad") { Task { await servidor.copiaDeSeguridad() } }
                .buttonStyle(EstiloBotonSuave(tono: .info))
                .disabled(servidor.trabajando != nil)
            if let c = servidor.ultimaCopia {
                Button("Ver la copia") { NSWorkspace.shared.activateFileViewerSelecting([c]) }.buttonStyle(EstiloBotonSuave(tono: .neutro))
            }
            Button("Desinstalar…") { desinstalando = true }.buttonStyle(EstiloBotonSuave(tono: .bad))
        }
    }

    // MARK: Ajustes y registros

    private var ajustes: some View {
        VStack(alignment: .leading, spacing: 8) {
            Toggle("Arrancar el servidor al abrir la app", isOn: Binding(
                get: { servidor.estado.arrancarAlAbrir },
                set: { servidor.ponerArrancarAlAbrir($0) }))
            Toggle("Abrir la app al iniciar sesión en el Mac", isOn: Binding(
                get: { servidor.iniciaAlAbrirSesion },
                set: { servidor.ponerInicioAutomatico($0) }))
            Text("Con la app abierta (aunque cierres la ventana) y el icono en la barra de menús, el servidor sigue en marcha. Si sales de la app, se apaga la máquina.")
                .font(.footnote)
                .foregroundStyle(Calma.t2)
        }
        .toggleStyle(.switch)
    }

    @ViewBuilder
    private var registros: some View {
        if servidor.fase != .sinInstalar {
            DisclosureGroup("Ver registros", isExpanded: $verRegistro) {
                VStack(alignment: .leading, spacing: 8) {
                    Text("Instalación (consola de la máquina)").font(.footnote.weight(.semibold))
                    ScrollView {
                        Text(servidor.registro.isEmpty ? "(todavía no hay nada)" : servidor.registro)
                            .font(.caption.monospaced())
                            .textSelection(.enabled)
                            .frame(maxWidth: .infinity, alignment: .leading)
                    }
                    .frame(height: 180)
                    .padding(8)
                    .background(Calma.fill, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
                    HStack {
                        Button("Copiar") {
                            NSPasteboard.general.clearContents()
                            NSPasteboard.general.setString(servidor.registro, forType: .string)
                        }
                        if servidor.fase == .enMarcha {
                            Button("Registros del panel") {
                                verRegistroPanel = true
                                Task { await servidor.cargarRegistroPanel() }
                            }
                        }
                    }
                    .font(.footnote)
                    if verRegistroPanel {
                        Text("Registros del panel").font(.footnote.weight(.semibold))
                        ScrollView {
                            Text(servidor.registroPanel)
                                .font(.caption.monospaced())
                                .textSelection(.enabled)
                                .frame(maxWidth: .infinity, alignment: .leading)
                        }
                        .frame(height: 180)
                        .padding(8)
                        .background(Calma.fill, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
                    }
                }
                .padding(.top, 6)
            }
        }
    }
}

// MARK: - Usar este servidor en la app

/// Empareja la app con el servidor de este Mac. La primera vez el panel trae admin/admin y exige elegir una contraseña.
@MainActor
struct ConectarServidorLocalView: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var cerrar
    private let servidor = ServidorMacModel.shared

    @State private var usuario = "admin"
    @State private var contrasena = ""
    @State private var nueva = ""
    @State private var repetir = ""
    @State private var trabajando = false
    @State private var error: String?

    private var primeraVez: Bool { !servidor.estado.contrasenaElegida }

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Usar el servidor de este Mac").font(.titular(.title2)).foregroundStyle(Calma.ink)
            if app.sesion != nil {
                Text("La app dejará el servidor al que está conectada ahora y pasará a este.")
                    .font(.footnote).foregroundStyle(Calma.warn)
            }
            if primeraVez {
                Text("Elige la contraseña de tu panel. El usuario inicial es «admin» y la contraseña provisional se cambia ahora.")
                    .font(.subheadline).foregroundStyle(Calma.t2)
                SecureField("Contraseña nueva", text: $nueva).textFieldStyle(.roundedBorder)
                SecureField("Repite la contraseña", text: $repetir)
                    .textFieldStyle(.roundedBorder)
                    .onSubmit { Task { await conectar() } }
            } else {
                Text("Entra con el usuario y la contraseña de tu panel.")
                    .font(.subheadline).foregroundStyle(Calma.t2)
                TextField("Usuario", text: $usuario).textFieldStyle(.roundedBorder).campoUsuario()
                SecureField("Contraseña", text: $contrasena)
                    .textFieldStyle(.roundedBorder)
                    .onSubmit { Task { await conectar() } }
            }
            if let error { BannerError(mensaje: error) }
            HStack {
                Button("Cancelar") { cerrar() }.keyboardShortcut(.cancelAction)
                Spacer()
                Button {
                    Task { await conectar() }
                } label: {
                    if trabajando { ProgressView().controlSize(.small) } else { Text("Conectar") }
                }
                .keyboardShortcut(.defaultAction)
                .disabled(trabajando || !puede)
            }
        }
        .padding(24)
        .frame(width: 440)
        .fondoCalma()
    }

    private var puede: Bool {
        primeraVez ? (!nueva.isEmpty && nueva == repetir) : (!usuario.isEmpty && !contrasena.isEmpty)
    }

    private func conectar() async {
        guard puede, let url = servidor.urlPanel else { return }
        error = nil
        trabajando = true
        defer { trabajando = false }
        let cliente = APIClient(baseURL: url)
        let nombre = Plataforma.nombreDispositivo
        do {
            _ = try await cliente.info()
            var resultado: PairingResult
            if primeraVez {
                if nueva.trimmingCharacters(in: .whitespaces).lowercased() == "admin" {
                    error = "Elige una contraseña distinta de «admin»."
                    return
                }
                do {
                    resultado = try await cliente.login(usuario: "admin", contrasena: "admin", dispositivo: nombre)
                } catch let e as APIError where e.esNoAutorizado {
                    // La contraseña provisional ya no vale: alguien la cambió desde el panel.
                    servidor.marcarContrasenaElegida()
                    error = "La contraseña inicial ya se había cambiado. Entra con tu usuario y contraseña."
                    return
                }
                if resultado.mustChangePassword {
                    try await APIClient(baseURL: url, token: resultado.token).cambiarContrasena(actual: "admin", nueva: nueva)
                    resultado = resultado.conContrasenaCambiada()
                }
                servidor.marcarContrasenaElegida()
            } else {
                resultado = try await cliente.login(usuario: usuario, contrasena: contrasena, dispositivo: nombre)
            }
            if app.sesion != nil { await app.cerrarSesion() }
            app.emparejado(servidor: url, resultado: resultado)
            nueva = ""
            repetir = ""
            contrasena = ""
            cerrar()
        } catch {
            self.error = error.localizedDescription
        }
    }
}

// MARK: - Desinstalar

@MainActor
struct DesinstalarServidorView: View {
    @Environment(\.dismiss) private var cerrar
    private let servidor = ServidorMacModel.shared
    @State private var texto = ""
    private let nombre = ServidorMacConst.nombreHost

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Desinstalar el servidor").font(.titular(.title2)).foregroundStyle(Calma.ink)
            Text("Se borra la máquina virtual y TODOS los datos de Personal OS que guarda (tareas, notas, base de datos). No se puede deshacer. Las copias de seguridad que hayas hecho se conservan.")
                .font(.subheadline)
                .foregroundStyle(Calma.t2)
            Text("Para confirmar, escribe «\(nombre)».").font(.subheadline.weight(.semibold))
            TextField(nombre, text: $texto).textFieldStyle(.roundedBorder).autocorrectionDisabled()
            HStack {
                Button("Cancelar") { cerrar() }.keyboardShortcut(.cancelAction)
                Spacer()
                Button("Desinstalar", role: .destructive) {
                    cerrar()
                    Task { await servidor.desinstalar() }
                }
                .disabled(texto.trimmingCharacters(in: .whitespaces) != nombre)
            }
        }
        .padding(24)
        .frame(width: 460)
        .fondoCalma()
    }
}
#endif
