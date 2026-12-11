import SwiftUI
import PersonalOSKit

struct RootView: View {
    @Environment(AppModel.self) private var app

    var body: some View {
        Group {
            if app.sesion == nil {
                ConectarView()
            } else {
                #if os(macOS)
                PrincipalMacView()
                #else
                PrincipalView()
                #endif
            }
        }
        .tint(Calma.acc)
    }
}

#if os(iOS)
struct PrincipalView: View {
    @Environment(AppModel.self) private var app

    var body: some View {
        @Bindable var modelo = app
        TabView(selection: $modelo.tab) {
            InicioView()
                .tabItem { Label("Hoy", systemImage: "house") }
                .tag(AppTab.hoy)
            AgendaView()
                .tabItem { Label("Agenda", systemImage: "calendar") }
                .tag(AppTab.agenda)
            JarvisView()
                .tabItem { Label("Jarvis", systemImage: "sparkles") }
                .tag(AppTab.jarvis)
            BandejaView()
                .tabItem { Label("Bandeja", systemImage: "tray") }
                .badge(app.pendientesBandeja)
                .tag(AppTab.bandeja)
            AreasView()
                .tabItem { Label("Áreas", systemImage: "square.grid.2x2") }
                .tag(AppTab.areas)
        }
    }
}
#endif
