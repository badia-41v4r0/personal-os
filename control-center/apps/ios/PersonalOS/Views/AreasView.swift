import SwiftUI
import WebKit
import PersonalOSKit

/// Los apartados de tu instancia. Tareas y Entrenamiento tienen pantalla nativa; el resto abre su pantalla del panel
/// dentro de la app, ya con la sesión puesta.
struct AreasView: View {
    @Environment(AppModel.self) private var app

    private func icono(_ ruta: String) -> String {
        switch ruta.split(separator: "/").first.map(String.init) ?? "" {
        case "educacion": return "graduationcap"
        case "entrenamiento": return "figure.strengthtraining.traditional"
        case "salud": return "heart"
        case "finanzas": return "eurosign.circle"
        case "carrera": return "briefcase"
        case "objetivos": return "target"
        case "estilo-de-vida": return "leaf"
        case "ocio": return "film"
        case "compras": return "bag"
        case "conocimiento": return "books.vertical"
        case "proyectos": return "hammer"
        case "tareas": return "checklist"
        case "ajustes": return "desktopcomputer"
        default: return "square.grid.2x2"
        }
    }

    private var modulos: [Modulo] {
        (app.instancia?.modulos ?? []).filter { $0.activo && $0.nucleo != true && $0.rutaPrincipal != nil }
    }

    var body: some View {
        @Bindable var modelo = app
        NavigationStack {
            List {
                Section("Tus áreas") {
                    fila(titulo: "Tareas", detalle: "Lo que tienes pendiente, por fecha y área", icono: icono("/tareas/"), ruta: "/tareas/")
                    if modulos.isEmpty {
                        Text(app.instancia == nil ? "Cargando…" : "No hay áreas activadas. Actívalas en el panel (Ajustes → Módulos).")
                            .foregroundStyle(Calma.t2)
                    }
                    ForEach(modulos) { m in
                        fila(titulo: m.nombre, detalle: m.descripcion, icono: icono(m.rutaPrincipal ?? "/"), ruta: m.rutaPrincipal ?? "/")
                    }
                }
                Section("Panel completo") {
                    fila(titulo: "Abrir el panel", detalle: "Todo el panel web de tu servidor", icono: "safari", ruta: "/")
                    fila(titulo: "Ajustes del panel", detalle: "Módulos, motor de IA, conexiones…", icono: "slider.horizontal.3", ruta: "/ajustes/")
                }
            }
            .scrollContentBackground(.hidden)
            .fondoCalma()
            .navigationTitle("Áreas")
            .toolbar {
                ToolbarItem(placement: .barraDerecha) {
                    NavigationLink { AjustesView() } label: { Label("Ajustes de la app", systemImage: "gearshape") }
                }
            }
            .navigationDestination(item: $modelo.areaAbierta) { destino in
                pantalla(de: destino)
            }
            .task { if app.instancia == nil { await app.cargarInstancia() } }
            .refreshable { await app.cargarInstancia() }
        }
    }

    /// Las áreas con pantalla propia se abren en nativo; el resto, con el panel web dentro de la app.
    @ViewBuilder
    private func pantalla(de destino: AreaDestino) -> some View {
        switch AreaNativa(ruta: destino.ruta) {
        case .tareas: TareasView()
        case .entrenamiento: EntrenamientoView()
        case .salud: SaludView()
        case .objetivos: ObjetivosView()
        case .estiloDeVida: EstiloDeVidaView()
        case .finanzas: FinanzasView()
        case .compras: ComprasView()
        case .ocio: OcioView()
        case .carrera: CarreraView()
        case .educacion: EducacionView()
        case .conocimiento: ConocimientoView()
        case .proyectos: ProyectosView()
        case nil: PanelWebView(ruta: destino.ruta, titulo: destino.titulo)
        }
    }

    private func fila(titulo: String, detalle: String?, icono: String, ruta: String) -> some View {
        Button {
            app.areaAbierta = AreaDestino(ruta: ruta, titulo: titulo)
        } label: {
            HStack(spacing: 14) {
                Image(systemName: icono)
                    .font(.title3)
                    .foregroundStyle(Calma.accInk)
                    .frame(width: 40, height: 40)
                    .background(Calma.accSoft, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
                VStack(alignment: .leading, spacing: 2) {
                    Text(titulo).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                    if let d = detalle, !d.isEmpty {
                        Text(d).font(.footnote).foregroundStyle(Calma.t2).lineLimit(2).multilineTextAlignment(.leading)
                    }
                }
                Spacer()
                Image(systemName: "chevron.right").font(.footnote).foregroundStyle(Calma.t3)
            }
            .frame(minHeight: 44)
        }
        .listRowBackground(Calma.surface)
    }
}

/// Las áreas que ya tienen pantalla nativa. Se reconocen por el primer tramo de la ruta (sin `?…`).
enum AreaNativa {
    case tareas, entrenamiento, salud, objetivos, estiloDeVida, finanzas, compras, ocio, carrera, educacion, conocimiento, proyectos

    init?(ruta: String) {
        let limpia = ruta.split(whereSeparator: { $0 == "?" || $0 == "#" }).first.map(String.init) ?? ruta
        switch limpia.split(separator: "/").first.map(String.init) ?? "" {
        case "tareas": self = .tareas
        case "entrenamiento": self = .entrenamiento
        case "salud": self = .salud
        case "objetivos": self = .objetivos
        case "estilo-de-vida": self = .estiloDeVida
        case "finanzas": self = .finanzas
        case "compras": self = .compras
        case "ocio": self = .ocio
        case "carrera": self = .carrera
        case "educacion": self = .educacion
        case "conocimiento": self = .conocimiento
        case "proyectos": self = .proyectos
        default: return nil
        }
    }
}

// MARK: - El panel dentro de la app

/// Pide un enlace de un solo uso al servidor (`/auth/app/puente`), que abre una sesión web y redirige a la ruta.
struct PanelWebView: View {
    @Environment(AppModel.self) private var app
    let ruta: String
    let titulo: String

    @State private var inicio: URL?
    @State private var error: String?
    @State private var cargando = true
    @State private var recarga = 0

    var body: some View {
        ZStack {
            Calma.bg.ignoresSafeArea()
            if let inicio, let base = app.client?.baseURL {
                WebContenedor(inicio: inicio, host: base.host, cargando: $cargando)
                    .id(recarga)
                    .ignoresSafeArea(edges: .bottom)
            }
            if cargando && error == nil { ProgressView() }
            if let error {
                BannerError(mensaje: error) { Task { await abrir() } }.padding(20)
            }
        }
        .navigationTitle(titulo)
        .tituloEnLinea()
        .toolbar {
            ToolbarItem(placement: .barraDerecha) {
                Button { Task { await abrir() } } label: { Label("Recargar", systemImage: "arrow.clockwise") }
            }
        }
        .task { await abrir() }
    }

    private func abrir() async {
        guard let c = app.client else { return }
        error = nil
        cargando = true
        do {
            let p = try await c.puente(ruta: ruta)
            guard let url = ServerAddress.resolve(base: c.baseURL, path: p.url) else {
                error = "El servidor devolvió un enlace no válido."
                return
            }
            inicio = url
            recarga += 1
        } catch {
            if let m = app.mensaje(error) { self.error = m }
            cargando = false
        }
    }
}

/// La web del panel (WKWebView) con el mismo comportamiento en iPhone y en Mac.
private func crearWeb(inicio: URL, delegado: WKNavigationDelegate) -> WKWebView {
    let config = WKWebViewConfiguration()
    // Sin almacenamiento compartido: cada apertura usa su propia sesión web de un solo uso.
    config.websiteDataStore = .nonPersistent()
    let web = WKWebView(frame: .zero, configuration: config)
    web.navigationDelegate = delegado
    web.allowsBackForwardNavigationGestures = true
    #if os(iOS)
    web.isOpaque = false
    web.backgroundColor = UIColor(Calma.bg)
    web.scrollView.backgroundColor = UIColor(Calma.bg)
    #else
    web.setValue(false, forKey: "drawsBackground")
    #endif
    web.load(URLRequest(url: inicio))
    return web
}

#if os(iOS)
private struct WebContenedor: UIViewRepresentable {
    let inicio: URL
    let host: String?
    @Binding var cargando: Bool

    func makeCoordinator() -> WebCoordinador { WebCoordinador(host: host, cargando: $cargando) }

    func makeUIView(context: Context) -> WKWebView {
        crearWeb(inicio: inicio, delegado: context.coordinator)
    }

    func updateUIView(_ uiView: WKWebView, context: Context) {}
}
#else
private struct WebContenedor: NSViewRepresentable {
    let inicio: URL
    let host: String?
    @Binding var cargando: Bool

    func makeCoordinator() -> WebCoordinador { WebCoordinador(host: host, cargando: $cargando) }

    func makeNSView(context: Context) -> WKWebView {
        crearWeb(inicio: inicio, delegado: context.coordinator)
    }

    func updateNSView(_ nsView: WKWebView, context: Context) {}
}
#endif

private final class WebCoordinador: NSObject, WKNavigationDelegate {
    let host: String?
    var cargando: Binding<Bool>

    init(host: String?, cargando: Binding<Bool>) {
        self.host = host
        self.cargando = cargando
    }

    func webView(_ webView: WKWebView, decidePolicyFor navigationAction: WKNavigationAction,
                 decisionHandler: @escaping (WKNavigationActionPolicy) -> Void) {
        guard let url = navigationAction.request.url else { return decisionHandler(.allow) }
        let esquema = url.scheme?.lowercased() ?? ""
        if esquema == "http" || esquema == "https" {
            // Lo que no es de tu servidor se abre en el navegador, no dentro de la app.
            if url.host == host { return decisionHandler(.allow) }
            Task { @MainActor in Plataforma.abrir(url) }
            return decisionHandler(.cancel)
        }
        decisionHandler(esquema == "about" || esquema == "blob" ? .allow : .cancel)
    }

    func webView(_ webView: WKWebView, didFinish navigation: WKNavigation!) { cargando.wrappedValue = false }
    func webView(_ webView: WKWebView, didFail navigation: WKNavigation!, withError error: Error) { cargando.wrappedValue = false }
    func webView(_ webView: WKWebView, didFailProvisionalNavigation navigation: WKNavigation!, withError error: Error) {
        cargando.wrappedValue = false
    }
}
