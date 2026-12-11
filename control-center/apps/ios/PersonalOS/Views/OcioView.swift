import SwiftUI
import PersonalOSKit

/// Ocio con pantalla propia: pelis y series con carátula, estado, nota y progreso.
struct OcioView: View {
    @Environment(AppModel.self) private var app
    @State private var m = OcioModel()
    @State private var texto = ""
    @State private var tipoBusqueda = ""
    @State private var anadirComo = "pendiente"
    @State private var filtro: OcioEstado?
    @State private var tipoFiltro = ""
    @State private var abierta: OcioItem?

    private var items: [OcioItem] { OcioFiltros.visibles(m.items, estado: filtro, tipo: tipoFiltro.isEmpty ? nil : tipoFiltro) }

    private func cuenta(_ e: OcioEstado) -> Int {
        m.items.filter { $0.estado == e.rawValue && (tipoFiltro.isEmpty || $0.tipo == tipoFiltro) }.count
    }

    var body: some View {
        let visibles = items
        ScrollView {
            VStack(alignment: .leading, spacing: 18) {
                if !app.esAdmin {
                    Label("Tu cuenta solo puede ver tu lista. Para cambiarla hace falta una cuenta de administrador.", systemImage: "lock")
                        .font(.footnote)
                        .foregroundStyle(Calma.t2)
                }
                if let e = m.error { BannerError(mensaje: e) { Task { await m.cargar() } } }
                if let e = m.errorAccion { BannerError(mensaje: e) }
                if m.cargado { buscador }
                filtros
                if m.items.isEmpty && m.cargado {
                    EstadoVacio(icono: "popcorn", titulo: "Aún no has añadido nada", detalle: "Busca arriba una peli o serie.").tarjeta()
                } else if visibles.isEmpty && m.cargado {
                    Text("Nada con este filtro.").font(.subheadline).foregroundStyle(Calma.t2)
                }
                LazyVGrid(columns: [GridItem(.adaptive(minimum: 140), spacing: 12, alignment: .top)], alignment: .leading, spacing: 18) {
                    ForEach(visibles) { i in
                        TarjetaOcio(item: i, onAbrir: { abierta = i }, onSiguiente: { Task { await m.siguienteCapitulo(i) } })
                    }
                }
            }
            .padding(.horizontal, 20)
            .padding(.top, 8)
            .padding(.bottom, 32)
            .frame(maxWidth: 820, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .fondoCalma()
        .navigationTitle("Ocio")
        .tituloEnLinea()
        .refreshable { await m.cargar() }
        .overlay {
            if m.cargando && !m.cargado { ProgressView() }
        }
        .sheet(item: $abierta) { i in
            OcioFichaHoja(m: m, item: i)
        }
        .task(id: app.conectado) {
            m.app = app
            await m.cargar()
        }
        .task(id: "\(texto)|\(tipoBusqueda)|\(m.tmdb)") {
            // Espera a que se deje de escribir antes de buscar.
            do { try await Task.sleep(nanoseconds: 350_000_000) } catch { return }
            await m.buscar(texto, tipo: tipoBusqueda.isEmpty ? nil : tipoBusqueda)
        }
    }

    // MARK: Buscador

    private var buscador: some View {
        VStack(alignment: .leading, spacing: 12) {
            if !m.tmdb {
                Text("Falta la clave de TMDB en el servidor: de momento se añaden a mano, sin carátula ni información.")
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
            }
            HStack(spacing: 8) {
                Image(systemName: "magnifyingglass").foregroundStyle(Calma.t3)
                TextField(m.tmdb ? "Busca una peli o serie…" : "Título", text: $texto)
                    .autocorrectionDisabled()
                if !texto.isEmpty {
                    Button { texto = "" } label: { Image(systemName: "xmark.circle.fill").foregroundStyle(Calma.t3) }
                        .buttonStyle(.plain)
                        .accessibilityLabel("Borrar la búsqueda")
                }
            }
            .padding(.horizontal, 12)
            .frame(minHeight: 44)
            .background(Calma.fill, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
            HStack {
                Picker("Tipo", selection: $tipoBusqueda) {
                    Text(m.tmdb ? "Pelis y series" : "Tipo…").tag("")
                    Text("Pelis").tag("pelicula")
                    Text("Series").tag("serie")
                }
                .pickerStyle(.menu)
                Spacer()
                Picker("Añadir como", selection: $anadirComo) {
                    ForEach(OcioEstado.allCases) { e in Text(e.titulo).tag(e.rawValue) }
                }
                .pickerStyle(.menu)
            }
            .tint(Calma.accInk)
            if !m.tmdb {
                Button("Añadir") {
                    Task {
                        let ok = await m.anadir(tipo: tipoBusqueda, tmdbId: nil, titulo: texto.trimmingCharacters(in: .whitespacesAndNewlines), estado: anadirComo)
                        if ok { texto = "" }
                    }
                }
                .buttonStyle(EstiloBotonPrincipal())
                .disabled(!app.esAdmin || m.ocupado || texto.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty || tipoBusqueda.isEmpty)
            }
            if let e = m.errorBusqueda { Text(e).font(.subheadline).foregroundStyle(Calma.bad) }
            if m.tmdb && texto.trimmingCharacters(in: .whitespacesAndNewlines).count >= 2 {
                if m.buscando && m.resultados.isEmpty {
                    ProgressView().frame(maxWidth: .infinity)
                } else if m.resultados.isEmpty && !m.buscando && m.errorBusqueda == nil {
                    Text("Sin resultados.").font(.subheadline).foregroundStyle(Calma.t2)
                }
                ForEach(m.resultados) { r in
                    Button {
                        Task {
                            let ok = await m.anadir(tipo: r.tipo, tmdbId: r.tmdbId, titulo: "", estado: anadirComo)
                            if ok { texto = "" }
                        }
                    } label: {
                        HStack(spacing: 12) {
                            OcioImagenRemota(clave: r.poster.isEmpty ? "" : "ocio-w92-\(r.poster)", icono: r.tipo == "serie" ? "tv" : "film") { c in
                                try await c.ocioImagen(tamano: "w92", nombre: r.poster)
                            }
                            .frame(width: 37, height: 56)
                            .clipShape(RoundedRectangle(cornerRadius: 6, style: .continuous))
                            VStack(alignment: .leading, spacing: 2) {
                                Text(r.titulo + (r.anio.map { " (\($0))" } ?? ""))
                                    .font(.subheadline.weight(.semibold))
                                    .foregroundStyle(Calma.ink)
                                    .lineLimit(1)
                                Text(r.tipo == "serie" ? "Serie" : "Peli")
                                    .font(.caption).foregroundStyle(Calma.t2)
                                if !r.sinopsis.isEmpty {
                                    Text(r.sinopsis).font(.caption).foregroundStyle(Calma.t2).lineLimit(2).multilineTextAlignment(.leading)
                                }
                            }
                            Spacer(minLength: 0)
                            Image(systemName: "plus.circle").foregroundStyle(Calma.accInk)
                        }
                        .frame(minHeight: 56)
                        .contentShape(Rectangle())
                    }
                    .buttonStyle(.plain)
                    .disabled(!app.esAdmin || m.ocupado)
                    .accessibilityLabel("Añadir \(r.titulo)")
                }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta()
    }

    // MARK: Filtros

    private var filtros: some View {
        HStack(spacing: 8) {
            ScrollView(.horizontal, showsIndicators: false) {
                HStack(spacing: 8) {
                    chip("Todo", activo: filtro == nil) { filtro = nil }
                    ForEach(OcioEstado.allCases) { e in
                        chip("\(e.titulo) \(cuenta(e))", activo: filtro == e) { filtro = e }
                    }
                }
            }
            Picker("Tipo", selection: $tipoFiltro) {
                Text("Pelis y series").tag("")
                Text("Solo pelis").tag("pelicula")
                Text("Solo series").tag("serie")
            }
            .pickerStyle(.menu)
            .tint(Calma.accInk)
            .fixedSize()
        }
    }

    private func chip(_ titulo: String, activo: Bool, accion: @escaping () -> Void) -> some View {
        Button(action: accion) {
            Text(titulo)
                .font(.subheadline.weight(.semibold))
                .foregroundStyle(activo ? Calma.accInk : Calma.t2)
                .padding(.horizontal, 14)
                .frame(minHeight: 40)
                .background(activo ? Calma.accSoft : Calma.fill, in: Capsule())
        }
        .buttonStyle(.plain)
        .accessibilityAddTraits(activo ? .isSelected : [])
    }
}

// MARK: - Tarjeta

private struct TarjetaOcio: View {
    @Environment(AppModel.self) private var app
    let item: OcioItem
    let onAbrir: () -> Void
    let onSiguiente: () -> Void

    private var subtitulo: String {
        var p: [String] = []
        if let a = item.anio { p.append(String(a)) }
        p.append(item.esSerie ? "Serie" : "Peli")
        if let pr = item.progreso { p.append(pr) }
        return p.joined(separator: " · ")
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            Button(action: onAbrir) {
                OcioImagenRemota(clave: item.poster.isEmpty ? "" : "ocio-w342-\(item.poster)", icono: item.esSerie ? "tv" : "film") { c in
                    try await c.ocioImagen(tamano: "w342", nombre: item.poster)
                }
                .aspectRatio(2.0 / 3.0, contentMode: .fit)
                .clipShape(RoundedRectangle(cornerRadius: 12, style: .continuous))
                .overlay(alignment: .topTrailing) {
                    if let v = item.valoracion {
                        Label("\(v)", systemImage: "star.fill")
                            .font(.caption.weight(.bold))
                            .padding(.horizontal, 6)
                            .padding(.vertical, 3)
                            .foregroundStyle(Color.white)
                            .background(Color.black.opacity(0.7), in: RoundedRectangle(cornerRadius: 6, style: .continuous))
                            .padding(6)
                    }
                }
                .overlay(alignment: .bottomLeading) {
                    if item.estado != "viendo" {
                        Text(OcioEstado(rawValue: item.estado)?.titulo ?? item.estado)
                            .font(.caption2)
                            .padding(.horizontal, 6)
                            .padding(.vertical, 3)
                            .foregroundStyle(Color.white)
                            .background(Color.black.opacity(0.7), in: RoundedRectangle(cornerRadius: 6, style: .continuous))
                            .padding(6)
                    }
                }
            }
            .buttonStyle(.plain)
            .accessibilityLabel("Abrir \(item.titulo)")
            Text(item.titulo).font(.subheadline.weight(.semibold)).foregroundStyle(Calma.ink).lineLimit(1)
            Text(subtitulo).font(.caption).foregroundStyle(Calma.t2).lineLimit(1)
            if item.estado == "viendo" && item.esSerie {
                Button(action: onSiguiente) {
                    Label("Capítulo", systemImage: "plus")
                }
                .buttonStyle(EstiloBotonSuave())
                .disabled(!app.esAdmin)
                .accessibilityLabel("Siguiente capítulo de \(item.titulo)")
            }
        }
    }
}

// MARK: - Ficha

private struct OcioFichaHoja: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    let m: OcioModel
    let item: OcioItem
    @State private var estado: String
    @State private var valoracion: Int
    @State private var temporada: String
    @State private var capitulo: String
    @State private var nota: String
    @State private var borrando = false

    init(m: OcioModel, item: OcioItem) {
        self.m = m
        self.item = item
        _estado = State(initialValue: item.estado)
        _valoracion = State(initialValue: item.valoracion ?? 0)
        _temporada = State(initialValue: item.temporada.map { String($0) } ?? "")
        _capitulo = State(initialValue: item.capitulo.map { String($0) } ?? "")
        _nota = State(initialValue: item.nota)
    }

    private var datos: String {
        var p: [String] = [item.esSerie ? "Serie" : "Peli"]
        if !item.tituloOriginal.isEmpty && item.tituloOriginal != item.titulo { p.append(item.tituloOriginal) }
        if let a = item.anio { p.append(String(a)) }
        if item.esSerie {
            if let t = item.temporadas { p.append("\(t) temporada\(t == 1 ? "" : "s")") }
            if let c = item.capitulos { p.append("\(c) capítulos") }
            if let d = item.duracion { p.append("~\(d) min/cap.") }
        } else if let d = item.duracion {
            p.append("\(d) min")
        }
        if !item.emision.isEmpty { p.append(item.emision) }
        return p.joined(separator: " · ")
    }

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    HStack(alignment: .top, spacing: 14) {
                        OcioImagenRemota(clave: item.poster.isEmpty ? "" : "ocio-w342-\(item.poster)", icono: item.esSerie ? "tv" : "film") { c in
                            try await c.ocioImagen(tamano: "w342", nombre: item.poster)
                        }
                        .aspectRatio(2.0 / 3.0, contentMode: .fit)
                        .frame(width: 110)
                        .clipShape(RoundedRectangle(cornerRadius: 10, style: .continuous))
                        VStack(alignment: .leading, spacing: 6) {
                            Text(item.titulo).font(.headline)
                            Text(datos).font(.caption).foregroundStyle(Calma.t2)
                            if let n = item.notaTmdb { Label("\(Formato.numero(n, decimales: 1)) en TMDB", systemImage: "star.fill").font(.caption) }
                            if !item.generos.isEmpty { Text(item.generos.joined(separator: ", ")).font(.caption).foregroundStyle(Calma.t2) }
                            if !item.plataformas.isEmpty { Text("Dónde verla: \(item.plataformas.joined(separator: ", "))").font(.caption) }
                        }
                    }
                    if !item.sinopsis.isEmpty {
                        Text(item.sinopsis).font(.subheadline).foregroundStyle(Calma.t2)
                    } else if item.tmdbId == nil {
                        Text("Añadida a mano, sin información de TMDB.").font(.subheadline).foregroundStyle(Calma.t2)
                    }
                    if item.empezada != nil || item.terminada != nil {
                        Text([item.empezada.map { "Empezada el \(Formato.fechaCorta($0))" },
                              item.terminada.map { "terminada el \(Formato.fechaCorta($0))" }].compactMap { $0 }.joined(separator: " · "))
                            .font(.caption).foregroundStyle(Calma.t2)
                    }
                }
                Section {
                    Picker("Estado", selection: $estado) {
                        ForEach(OcioEstado.allCases) { e in Text(e.titulo).tag(e.rawValue) }
                    }
                    Picker("Tu nota", selection: $valoracion) {
                        Text("—").tag(0)
                        ForEach((1...10).reversed(), id: \.self) { n in Text("\(n)").tag(n) }
                    }
                    if item.esSerie {
                        TextField("Temporada", text: $temporada).campoEntero()
                        TextField("Capítulo", text: $capitulo).campoEntero()
                    }
                }
                Section("Notas") {
                    TextField("Qué te pareció, quién te la recomendó…", text: $nota, axis: .vertical).lineLimit(1...5)
                }
                if let e = m.errorAccion { Section { Text(e).foregroundStyle(Calma.bad) } }
                Section {
                    if item.tmdbId != nil {
                        Button("Actualizar información") {
                            Task { if await m.actualizarInfo(item) { dismiss() } }
                        }
                        .disabled(!app.esAdmin || m.ocupado)
                    }
                    Button("Quitar de la lista", role: .destructive) { borrando = true }
                        .disabled(!app.esAdmin)
                }
            }
            .navigationTitle(item.titulo)
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Guardar") { Task { await guardar() } }
                        .disabled(m.ocupado || !app.esAdmin)
                }
            }
            .confirmationDialog("¿Quitar «\(item.titulo)» de la lista?", isPresented: $borrando, titleVisibility: .visible) {
                Button("Sí, quitar", role: .destructive) {
                    Task { if await m.quitar(item) { dismiss() } }
                }
                Button("Cancelar", role: .cancel) {}
            }
            .botonListoEnElTeclado()
        }
        .hojaMediaOGrande()
        .tamanoDeHoja(ancho: 480, alto: 620)
    }

    private func guardar() async {
        var c = OcioCambios(estado: estado == item.estado ? nil : estado,
                            valoracion: valoracion == 0 ? nil : valoracion,
                            nota: nota)
        if item.esSerie {
            c.temporada = Int(temporada.trimmingCharacters(in: .whitespaces))
            c.capitulo = Int(capitulo.trimmingCharacters(in: .whitespaces))
        }
        if await m.cambiar(item, c) { dismiss() }
    }
}
