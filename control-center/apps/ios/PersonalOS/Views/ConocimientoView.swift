import SwiftUI
import PersonalOSKit

/// Conocimiento con pantalla propia: busca y recorre la vault, abre y edita notas y revisa lo que el asistente sabe de ti.
struct ConocimientoView: View {
    @Environment(AppModel.self) private var app
    @State private var m = ConocimientoModel()
    @State private var texto = ""

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                cabecera
                if let e = m.error {
                    BannerError(mensaje: e) { Task { await m.cargar(app) } }
                }
                NavigationLink {
                    ConocimientoSobreTiView()
                } label: {
                    ConocimientoFilaVista(icono: "person.text.rectangle", titulo: "Qué sé de ti",
                                          detalle: "Lo que \(app.nombreAsistente) da por cierto. Confirma o descarta lo que propone.")
                }
                .buttonStyle(.plain)

                if let hallazgos = m.hallazgos {
                    resultados(hallazgos)
                } else {
                    recientes
                    vault
                }
                NavigationLink {
                    PanelWebView(ruta: "/conocimiento/", titulo: "Conocimiento")
                } label: {
                    Label("Ver en el panel", systemImage: "safari")
                        .foregroundStyle(Calma.accInk)
                        .frame(minHeight: 44)
                }
            }
            .padding(.horizontal, 20)
            .padding(.top, 8)
            .padding(.bottom, 32)
            .frame(maxWidth: 720, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .fondoCalma()
        .navigationTitle("")
        .tituloEnLinea()
        .searchable(text: $texto, prompt: "Buscar en la vault")
        .onSubmit(of: .search) { Task { await m.buscar(app, texto) } }
        .onChange(of: texto) { _, nuevo in
            if nuevo.isEmpty { m.limpiarBusqueda() }
        }
        .refreshable { await m.cargar(app) }
        .overlay {
            if m.cargando && !m.cargado { ProgressView() }
        }
        .task(id: app.conectado) { await m.cargar(app) }
    }

    private var cabecera: some View {
        HStack(spacing: 12) {
            Image(systemName: "books.vertical")
                .font(.title2)
                .foregroundStyle(Calma.info)
                .frame(width: 44, height: 44)
                .background(Calma.infoSoft, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                .accessibilityHidden(true)
            VStack(alignment: .leading, spacing: 2) {
                Text("Conocimiento")
                    .font(.system(.title, design: .default).weight(.semibold))
                    .foregroundStyle(Calma.ink)
                    .accessibilityAddTraits(.isHeader)
                Text("Tu vault: notas, resúmenes y lo que \(app.nombreAsistente) guarda.")
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
            }
            Spacer(minLength: 0)
        }
    }

    // MARK: Búsqueda

    @ViewBuilder
    private func resultados(_ hallazgos: [ConocimientoHallazgo]) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            TituloSeccion(texto: "\(hallazgos.count) resultados", accion: (titulo: "Cerrar", ejecutar: {
                texto = ""
                m.limpiarBusqueda()
            }))
            if let e = m.errorDeBusqueda {
                BannerError(mensaje: e) { Task { await m.buscar(app, texto) } }
            } else if hallazgos.isEmpty {
                EstadoVacio(icono: "magnifyingglass", titulo: "Sin resultados", detalle: "Prueba con otras palabras (mínimo 2 letras).")
            }
            ForEach(hallazgos) { h in
                NavigationLink {
                    ConocimientoNotaView(ruta: h.path)
                } label: {
                    VStack(alignment: .leading, spacing: 3) {
                        Text(h.name).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                        Text(h.path).font(.caption).foregroundStyle(Calma.t3).lineLimit(1)
                        if let s = h.snippet, !s.isEmpty {
                            Text(s).font(.footnote).foregroundStyle(Calma.t2).lineLimit(3).multilineTextAlignment(.leading)
                        }
                    }
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .tarjeta()
                }
                .buttonStyle(.plain)
            }
        }
        .overlay { if m.buscando { ProgressView() } }
    }

    // MARK: Recientes y vault

    @ViewBuilder
    private var recientes: some View {
        if !m.recientes.isEmpty {
            VStack(alignment: .leading, spacing: 10) {
                TituloSeccion(texto: "Recientes")
                VStack(spacing: 0) {
                    ForEach(m.recientes) { r in
                        NavigationLink {
                            ConocimientoNotaView(ruta: r.path)
                        } label: {
                            HStack(spacing: 10) {
                                Text(r.name).font(.body).foregroundStyle(Calma.ink).lineLimit(1)
                                Spacer(minLength: 8)
                                if let t = r.mtime {
                                    Text(PODate.hace(Date(timeIntervalSince1970: t)))
                                        .font(.caption).foregroundStyle(Calma.t3)
                                }
                            }
                            .frame(minHeight: 44)
                            .contentShape(Rectangle())
                        }
                        .buttonStyle(.plain)
                        if r.id != m.recientes.last?.id { Divider() }
                    }
                }
                .tarjeta()
            }
        }
    }

    @ViewBuilder
    private var vault: some View {
        VStack(alignment: .leading, spacing: 10) {
            TituloSeccion(texto: "Vault")
            if m.raiz.isEmpty && m.cargado {
                EstadoVacio(icono: "folder", titulo: "La vault está vacía")
            } else {
                ConocimientoEntradasLista(entradas: m.raiz)
            }
        }
    }
}

/// Una fila con icono, título y detalle, dentro de una tarjeta.
struct ConocimientoFilaVista: View {
    let icono: String
    let titulo: String
    var detalle: String?

    var body: some View {
        HStack(spacing: 12) {
            Image(systemName: icono)
                .font(.title3)
                .foregroundStyle(Calma.accInk)
                .frame(width: 40, height: 40)
                .background(Calma.accSoft, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
                .accessibilityHidden(true)
            VStack(alignment: .leading, spacing: 2) {
                Text(titulo).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                if let d = detalle, !d.isEmpty {
                    Text(d).font(.footnote).foregroundStyle(Calma.t2).multilineTextAlignment(.leading)
                }
            }
            Spacer(minLength: 0)
            Image(systemName: "chevron.right").font(.footnote).foregroundStyle(Calma.t3)
        }
        .frame(minHeight: 44)
        .tarjeta()
    }
}

/// Carpetas y archivos de una carpeta de la vault: las carpetas se abren, las notas se leen.
struct ConocimientoEntradasLista: View {
    let entradas: [ConocimientoEntrada]

    var body: some View {
        VStack(spacing: 0) {
            ForEach(entradas) { e in
                Group {
                    if e.dir {
                        NavigationLink {
                            ConocimientoCarpetaView(ruta: e.path, nombre: e.name)
                        } label: { fila(e) }
                    } else {
                        NavigationLink {
                            ConocimientoNotaView(ruta: e.path)
                        } label: { fila(e) }
                    }
                }
                .buttonStyle(.plain)
                if e.id != entradas.last?.id { Divider() }
            }
        }
        .tarjeta()
    }

    private func fila(_ e: ConocimientoEntrada) -> some View {
        HStack(spacing: 10) {
            Image(systemName: e.dir ? "folder" : "doc.text")
                .foregroundStyle(e.dir ? Calma.warn : Calma.t2)
                .frame(width: 24)
                .accessibilityHidden(true)
            Text(e.titulo).font(.body).foregroundStyle(Calma.ink).lineLimit(1)
            Spacer(minLength: 8)
            if e.dir { Image(systemName: "chevron.right").font(.footnote).foregroundStyle(Calma.t3) }
        }
        .frame(minHeight: 44)
        .contentShape(Rectangle())
        .accessibilityElement(children: .combine)
        .accessibilityLabel(e.dir ? "Carpeta \(e.name)" : "Nota \(e.titulo)")
    }
}

/// El contenido de una carpeta de la vault.
struct ConocimientoCarpetaView: View {
    @Environment(AppModel.self) private var app
    let ruta: String
    let nombre: String
    @State private var entradas: [ConocimientoEntrada] = []
    @State private var error: String?
    @State private var cargado = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                if let e = error {
                    BannerError(mensaje: e) { Task { await cargar() } }
                }
                if entradas.isEmpty && cargado && error == nil {
                    EstadoVacio(icono: "folder", titulo: "Carpeta vacía")
                } else if !entradas.isEmpty {
                    ConocimientoEntradasLista(entradas: entradas)
                }
            }
            .padding(.horizontal, 20)
            .padding(.top, 8)
            .padding(.bottom, 32)
            .frame(maxWidth: 720, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .fondoCalma()
        .navigationTitle(nombre)
        .tituloEnLinea()
        .refreshable { await cargar() }
        .overlay {
            if !cargado && error == nil { ProgressView() }
        }
        .task(id: ruta) { await cargar() }
    }

    private func cargar() async {
        guard let c = app.client else { return }
        do {
            entradas = try await c.conocimientoArbol(ruta).items
            error = nil
            cargado = true
        } catch {
            if let m = app.mensaje(error) { self.error = m }
            cargado = true
        }
    }
}
