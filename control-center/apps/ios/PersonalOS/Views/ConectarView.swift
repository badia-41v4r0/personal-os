import SwiftUI
import PersonalOSKit

/// Dirección del servidor y emparejamiento (código del panel o usuario y contraseña).
struct ConectarView: View {
    @Environment(AppModel.self) private var app

    private enum Paso { case servidor, emparejar }
    private enum Modo: String, CaseIterable, Identifiable {
        case codigo = "Con un código"
        case cuenta = "Con mi cuenta"
        var id: String { rawValue }
    }

    @State private var paso: Paso = .servidor
    @State private var direccion = ""
    @State private var servidor: URL?
    @State private var info: ServerInfo?
    @State private var modo: Modo = .codigo
    @State private var codigo = ""
    @State private var usuario = ""
    @State private var contrasena = ""
    @State private var trabajando = false
    @State private var error: String?
    @FocusState private var enfocado: Bool
    #if os(macOS)
    @State private var mostrarServidor = false
    #endif

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                VStack(alignment: .leading, spacing: 6) {
                    Text("Personal OS")
                        .font(.titular(.largeTitle))
                        .foregroundStyle(Calma.ink)
                        .accessibilityAddTraits(.isHeader)
                    Text(paso == .servidor ? "Conecta la app con tu servidor." : "Empareja \(Plataforma.equipo).")
                        .font(.title3.italic())
                        .foregroundStyle(Calma.t2)
                }
                .padding(.top, 40)

                if let aviso = app.avisoDeSesion {
                    BannerError(mensaje: aviso)
                }

                switch paso {
                case .servidor: pasoServidor
                case .emparejar: pasoEmparejar
                }

                if let error { BannerError(mensaje: error) }
            }
            .padding(20)
            .frame(maxWidth: 520)
            .frame(maxWidth: .infinity)
        }
        .cierraTecladoAlDeslizar()
        .fondoCalma()
        #if os(macOS)
        .sheet(isPresented: $mostrarServidor) { HojaServidorMac() }
        #endif
    }

    // MARK: Paso 1

    private var pasoServidor: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Dirección de tu servidor")
                .font(.subheadline.weight(.semibold))
                .foregroundStyle(Calma.ink)
            TextField("https://jarvis.tu-red.ts.net", text: $direccion)
                .campoDireccion()
                .submitLabel(.go)
                .focused($enfocado)
                .onSubmit { Task { await comprobar() } }
                .campo()
            Text("La misma que usas en el navegador para abrir el panel. Si no escribes https://, se usa por defecto.")
                .font(.footnote)
                .foregroundStyle(Calma.t2)
            Button {
                Task { await comprobar() }
            } label: {
                if trabajando { ProgressView().tint(.white) } else { Text("Continuar") }
            }
            .buttonStyle(EstiloBotonPrincipal())
            .disabled(trabajando || direccion.trimmingCharacters(in: .whitespaces).isEmpty)
            #if os(macOS)
            Divider().padding(.vertical, 6)
            Text("¿Aún no tienes servidor?")
                .font(.subheadline.weight(.semibold))
                .foregroundStyle(Calma.ink)
            Text("Puedes ejecutar el tuyo en este mismo Mac, dentro de una máquina virtual Linux. Se instala solo.")
                .font(.footnote)
                .foregroundStyle(Calma.t2)
            Button("Instalar mi servidor en este Mac") { mostrarServidor = true }
                .buttonStyle(EstiloBotonSuave())
            #endif
        }
    }

    // MARK: Paso 2

    private var pasoEmparejar: some View {
        VStack(alignment: .leading, spacing: 14) {
            if let info, let servidor {
                HStack(spacing: 8) {
                    Image(systemName: "checkmark.seal.fill").foregroundStyle(Calma.acc)
                    Text("\(info.producto) \(info.version) · \(servidor.host() ?? servidor.absoluteString)")
                        .font(.footnote)
                        .foregroundStyle(Calma.t2)
                }
                .accessibilityElement(children: .combine)
            }

            Picker("Cómo emparejar", selection: $modo) {
                ForEach(Modo.allCases) { Text($0.rawValue).tag($0) }
            }
            .pickerStyle(.segmented)

            if modo == .codigo {
                Text("En el panel: Ajustes → Dispositivos → Emparejar una app. Te dará un código de 8 caracteres que vale 5 minutos.")
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
                TextField("ABCD-2345", text: $codigo)
                    .campoCodigo()
                    .font(.title3.monospaced())
                    .submitLabel(.go)
                    .onSubmit { Task { await emparejar() } }
                    .campo()
            } else {
                TextField("Usuario", text: $usuario)
                    .campoUsuario()
                    .campo()
                SecureField("Contraseña", text: $contrasena)
                    .campoContrasena()
                    .submitLabel(.go)
                    .onSubmit { Task { await emparejar() } }
                    .campo()
            }

            Button {
                Task { await emparejar() }
            } label: {
                if trabajando { ProgressView().tint(.white) } else { Text("Emparejar") }
            }
            .buttonStyle(EstiloBotonPrincipal())
            .disabled(trabajando || !puedeEmparejar)

            Button("Cambiar de servidor") {
                paso = .servidor
                error = nil
            }
            .font(.subheadline)
            .frame(minHeight: 44)
        }
    }

    private var puedeEmparejar: Bool {
        switch modo {
        case .codigo: return codigo.filter { $0.isLetter || $0.isNumber }.count >= 8
        case .cuenta: return !usuario.isEmpty && !contrasena.isEmpty
        }
    }

    // MARK: Acciones

    private func comprobar() async {
        error = nil
        trabajando = true
        defer { trabajando = false }
        do {
            let url = try ServerAddress.normalize(direccion)
            info = try await APIClient(baseURL: url).info()
            servidor = url
            app.avisoDeSesion = nil
            paso = .emparejar
        } catch {
            self.error = error.localizedDescription
        }
    }

    private func emparejar() async {
        guard let servidor else { return }
        error = nil
        trabajando = true
        defer { trabajando = false }
        let cliente = APIClient(baseURL: servidor)
        let nombre = Plataforma.nombreDispositivo
        do {
            let r: PairingResult
            switch modo {
            case .codigo:
                r = try await cliente.canjear(codigo: codigo, dispositivo: nombre)
            case .cuenta:
                r = try await cliente.login(usuario: usuario, contrasena: contrasena, dispositivo: nombre)
            }
            contrasena = ""
            app.emparejado(servidor: servidor, resultado: r)
        } catch {
            self.error = error.localizedDescription
        }
    }
}

private extension View {
    func campo() -> some View {
        self
            .padding(.horizontal, 14)
            .frame(minHeight: 48)
            .background(Calma.surface, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous).stroke(Calma.line2, lineWidth: 1))
    }
}
