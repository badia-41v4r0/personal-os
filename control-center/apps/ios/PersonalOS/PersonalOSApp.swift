import SwiftUI
import PersonalOSKit

@main
struct PersonalOSApp: App {
    @State private var app = AppModel()
    @Environment(\.scenePhase) private var fase
    #if os(macOS)
    @NSApplicationDelegateAdaptor(DelegadoApp.self) private var delegado
    @State private var servidor = ServidorMacModel.shared
    #endif

    private var contenido: some View {
        RootView()
            .environment(app)
            .onOpenURL { url in app.abrir(url: url) }
            .onChange(of: fase, initial: true) { _, nueva in app.escena(nueva) }
    }

    var body: some Scene {
        #if os(macOS)
        // Una sola ventana: los enlaces personalos:// y el icono del Dock reutilizan la misma.
        Window("Personal OS", id: "principal") {
            contenido
        }
        .defaultSize(width: 1200, height: 800)
        .commands { ComandosMac(app: app) }
        // Mientras el modo servidor está activado, queda en la barra de menús aunque cierres la ventana.
        MenuBarExtra("Personal OS", systemImage: "server.rack", isInserted: .constant(servidor.estado.activado)) {
            MenuServidorMac()
        }
        #else
        WindowGroup {
            contenido
        }
        #endif
    }
}

#if os(macOS)
/// Menús de la barra de Mac: ⌘N conversación nueva, ⌘J ir al chat, ⌘1…⌘6 secciones.
struct ComandosMac: Commands {
    let app: AppModel

    var body: some Commands {
        CommandGroup(replacing: .newItem) {
            Button("Nueva conversación") { app.nuevaConversacion() }
                .keyboardShortcut("n", modifiers: .command)
            Button("Ir al chat con \(app.nombreAsistente)") { app.enfocarJarvis() }
                .keyboardShortcut("j", modifiers: .command)
        }
        CommandMenu("Ir a") {
            Button("Inicio") { app.tab = .hoy }.keyboardShortcut("1", modifiers: .command)
            Button(app.nombreAsistente) { app.tab = .jarvis }.keyboardShortcut("2", modifiers: .command)
            Button("Bandeja") { app.tab = .bandeja }.keyboardShortcut("3", modifiers: .command)
            Button("Agenda") { app.tab = .agenda }.keyboardShortcut("4", modifiers: .command)
            Button("Áreas") { app.tab = .areas }.keyboardShortcut("5", modifiers: .command)
            Button("Ajustes") { app.tab = .ajustes }.keyboardShortcut("6", modifiers: .command)
        }
    }
}
#endif
