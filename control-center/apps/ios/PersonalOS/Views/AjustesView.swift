import SwiftUI
import PersonalOSKit

/// Ajustes de la app: a qué servidor está unida, este dispositivo y cerrar sesión.
struct AjustesView: View {
    @Environment(AppModel.self) private var app
    @State private var info: ServerInfo?
    @State private var dispositivos: [Dispositivo] = []
    @State private var confirmarSalida = false
    @State private var saliendo = false

    private var versionApp: String {
        let v = Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "?"
        let b = Bundle.main.infoDictionary?["CFBundleVersion"] as? String ?? "?"
        return "\(v) (\(b))"
    }

    var body: some View {
        List {
            Section("Servidor") {
                fila("Dirección", app.sesion.flatMap { URL(string: $0.servidor)?.host() } ?? "—")
                fila("Producto", info.map { "\($0.producto) \($0.version)" } ?? "—")
                fila("Tiempo real", app.conectado ? "Conectado" : "Sin conexión")
            }
            Section("Cuenta") {
                fila("Usuario", app.sesion?.usuario ?? "—")
                fila("Permisos", app.esAdmin ? "Administrador" : (app.sesion?.rol ?? "—"))
                if app.sesion?.debeCambiarContrasena == true {
                    Button("Cambia tu contraseña en el panel") { app.abrirRuta("/ajustes/") }
                        .foregroundStyle(Calma.warn)
                }
            }
            Section("Avisos") {
                Button(Plataforma.nombreAjustesDeAvisos) { Plataforma.abrirAjustesDeAvisos() }
                Text("Sin servidores de Apple, los avisos llegan mientras la app está abierta o acaba de pasar a segundo plano.")
                    .font(.footnote).foregroundStyle(Calma.t2)
            }
            if !dispositivos.isEmpty {
                Section("Dispositivos con sesión") {
                    ForEach(dispositivos) { d in
                        VStack(alignment: .leading, spacing: 2) {
                            Text(d.nombre ?? "Dispositivo") + Text(d.actual == true ? " (este)" : "").foregroundColor(Calma.acc)
                            if let u = PODate.parse(d.ultimoUso) {
                                Text("Último uso \(PODate.hace(u))").font(.caption).foregroundStyle(Calma.t2)
                            }
                        }
                        .accessibilityElement(children: .combine)
                    }
                }
            }
            #if os(macOS)
            SeccionServidorMac()
            #endif
            Section("Esta app") {
                fila("Versión", versionApp)
            }
            Section {
                Button(role: .destructive) { confirmarSalida = true } label: {
                    if saliendo { ProgressView() } else { Text("Cerrar sesión en \(Plataforma.equipo)") }
                }
            } footer: {
                Text("Se borra el acceso de \(Plataforma.equipo) y se revoca en el servidor. Tus datos siguen en tu servidor.")
            }
        }
        .scrollContentBackground(.hidden)
        .fondoCalma()
        .navigationTitle("Ajustes")
        .tituloEnLinea()
        .confirmationDialog("¿Cerrar sesión?", isPresented: $confirmarSalida, titleVisibility: .visible) {
            Button("Cerrar sesión", role: .destructive) {
                Task {
                    saliendo = true
                    await app.cerrarSesion()
                    saliendo = false
                }
            }
            Button("Cancelar", role: .cancel) {}
        }
        .task { await cargar() }
    }

    private func fila(_ titulo: String, _ valor: String) -> some View {
        HStack {
            Text(titulo).foregroundStyle(Calma.ink)
            Spacer()
            Text(valor).foregroundStyle(Calma.t2).multilineTextAlignment(.trailing)
        }
        .accessibilityElement(children: .combine)
    }

    private func cargar() async {
        guard let c = app.client else { return }
        info = try? await c.info()
        if let d = try? await c.dispositivos() { dispositivos = d }
    }
}
