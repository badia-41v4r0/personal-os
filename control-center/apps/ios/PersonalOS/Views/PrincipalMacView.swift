#if os(macOS)
import SwiftUI
import PersonalOSKit

/// Mac: barra lateral con las secciones y, a la derecha, el chat con Jarvis acoplado (como la pantalla
/// dividida del panel). Cuando estás en la sección Jarvis, el chat ocupa todo el detalle y no se duplica.
struct PrincipalMacView: View {
    @Environment(AppModel.self) private var app

    private var seleccion: Binding<AppTab?> {
        Binding(get: { app.tab }, set: { if let nueva = $0 { app.tab = nueva } })
    }

    private var chatVisible: Bool { app.chatAcoplado && app.tab != .jarvis }

    var body: some View {
        NavigationSplitView {
            List(selection: seleccion) {
                Section {
                    Label("Inicio", systemImage: "house").tag(AppTab.hoy)
                    Label(app.nombreAsistente, systemImage: "sparkles").tag(AppTab.jarvis)
                    Label("Bandeja", systemImage: "tray").tag(AppTab.bandeja)
                        .badge(app.pendientesBandeja)
                    Label("Agenda", systemImage: "calendar").tag(AppTab.agenda)
                    Label("Áreas", systemImage: "square.grid.2x2").tag(AppTab.areas)
                }
                Section {
                    Label("Ajustes", systemImage: "gearshape").tag(AppTab.ajustes)
                }
            }
            .navigationSplitViewColumnWidth(min: 170, ideal: 200, max: 260)
        } detail: {
            HSplitView {
                detalle
                    .frame(minWidth: 460, maxWidth: .infinity, maxHeight: .infinity)
                if chatVisible {
                    JarvisView()
                        .frame(minWidth: 320, idealWidth: 380, maxWidth: 560, maxHeight: .infinity)
                }
            }
        }
        .frame(minWidth: 900, minHeight: 600)
        .toolbar {
            ToolbarItem(placement: .primaryAction) {
                Button { app.chatAcoplado.toggle() } label: {
                    Label(app.chatAcoplado ? "Ocultar el chat" : "Mostrar el chat", systemImage: "sidebar.right")
                }
                .help(app.chatAcoplado ? "Ocultar el chat acoplado" : "Mostrar el chat acoplado")
                .disabled(app.tab == .jarvis)
            }
        }
        .onChange(of: app.chatAcoplado) { _, nuevo in
            UserDefaults.standard.set(nuevo, forKey: "chatAcoplado")
        }
    }

    @ViewBuilder
    private var detalle: some View {
        switch app.tab {
        case .hoy: InicioView()
        case .jarvis: JarvisView()
        case .bandeja: BandejaView()
        case .agenda: AgendaView()
        case .areas: AreasView()
        case .ajustes: NavigationStack { AjustesView() }
        }
    }
}
#endif
