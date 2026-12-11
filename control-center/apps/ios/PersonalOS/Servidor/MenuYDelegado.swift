#if os(macOS)
import SwiftUI
import AppKit

/// Menú de la barra de menús: se ve mientras el modo servidor está activado, aunque cierres la ventana.
@MainActor
struct MenuServidorMac: View {
    @Environment(\.openWindow) private var abrirVentana
    private let servidor = ServidorMacModel.shared

    var body: some View {
        Text("Servidor: \(servidor.titulo)")
        if let u = servidor.urlPanel, servidor.fase == .enMarcha {
            Text(u.absoluteString)
        }
        Divider()
        Button("Abrir Personal OS") {
            NSApp.activate(ignoringOtherApps: true)
            abrirVentana(id: "principal")
        }
        if servidor.vmActiva {
            Button("Parar el servidor") { Task { await servidor.parar() } }
                .disabled(servidor.fase == .parando)
        } else if servidor.estado.preparada {
            Button("Arrancar el servidor") { servidor.activar() }
        }
        Divider()
        Button("Salir (para el servidor)") { NSApp.terminate(nil) }
            .keyboardShortcut("q")
    }
}

/// Mantiene la app viva al cerrar la ventana (el servidor sigue corriendo) y apaga la máquina con orden al salir.
@MainActor
final class DelegadoApp: NSObject, NSApplicationDelegate {
    func applicationDidFinishLaunching(_ notificacion: Notification) {
        ServidorMacModel.shared.alAbrirApp()
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ app: NSApplication) -> Bool { false }

    func applicationShouldTerminate(_ app: NSApplication) -> NSApplication.TerminateReply {
        let servidor = ServidorMacModel.shared
        guard servidor.vmActiva else { return .terminateNow }
        Task {
            await servidor.parar()
            app.reply(toApplicationShouldTerminate: true)
        }
        return .terminateLater
    }
}
#endif
