import SwiftUI
import PersonalOSKit

/// Carrera con pantalla propia: tus candidaturas (con su estado y seguimiento) y las ofertas del radar.
/// Lo pesado (solicitudes que prepara el agente, CV a medida, documentos, perfil y cuentas de los portales) sigue en el panel.
struct CarreraView: View {
    @Environment(AppModel.self) private var app
    @State private var m = CarreraModel()
    @State private var nueva = false
    @State private var editando: CarreraCandidatura?
    @State private var aBorrar: CarreraCandidatura?

    var body: some View {
        List {
            if let e = m.error {
                BannerError(mensaje: e) { Task { await m.cargar() } }
                    .listRowSeparator(.hidden)
                    .listRowBackground(Color.clear)
            }
            if !app.esAdmin {
                Label("Tu cuenta solo puede ver Carrera. Para cambiar candidaturas hace falta una cuenta de administrador.",
                      systemImage: "lock")
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
                    .listRowBackground(Color.clear)
            }
            Section {
                if m.candidaturas.isEmpty && m.cargado {
                    EstadoVacio(icono: "briefcase", titulo: "Sin candidaturas",
                                detalle: "Aún no sigues ninguna. Añade una o sigue una oferta del radar.")
                        .listRowBackground(Color.clear)
                }
                ForEach(m.candidaturas) { c in
                    Button { editando = c } label: { FilaCandidatura(c: c) }
                        .buttonStyle(.plain)
                        .listRowBackground(Color.clear)
                        .swipeActions(edge: .trailing, allowsFullSwipe: false) {
                            if app.esAdmin {
                                Button(role: .destructive) { aBorrar = c } label: { Label("Borrar", systemImage: "trash") }
                            }
                        }
                        .contextMenu {
                            if app.esAdmin {
                                Button(role: .destructive) { aBorrar = c } label: { Label("Borrar", systemImage: "trash") }
                            }
                        }
                }
            } header: {
                cabecera("Candidaturas · \(m.candidaturas.count)")
            }
            Section {
                if m.ofertas.isEmpty && m.cargado {
                    Text("Sin ofertas relevantes en los últimos 14 días.")
                        .font(.subheadline).foregroundStyle(Calma.t2)
                        .listRowBackground(Color.clear)
                }
                ForEach(m.ofertas) { o in
                    FilaOferta(oferta: o, yaSeguida: yaSeguida(o)) {
                        Task { await m.seguir(empresa: o.empresa ?? "", puesto: o.titulo, enlace: o.enlace ?? "", proximoPaso: "Aplicar") }
                    }
                    .listRowBackground(Color.clear)
                }
            } header: {
                cabecera("Ofertas del radar")
            }
            Section {
                NavigationLink {
                    PanelWebView(ruta: "/carrera/", titulo: "Carrera")
                } label: {
                    Label("Solicitudes, CV y documentos en el panel", systemImage: "safari")
                        .foregroundStyle(Calma.accInk)
                        .frame(minHeight: 44)
                }
                .listRowBackground(Color.clear)
            } footer: {
                Text("Las solicitudes las prepara el agente y nunca se envían sin tu aprobación.")
                    .font(.footnote).foregroundStyle(Calma.t2)
            }
        }
        .listStyle(.plain)
        .scrollContentBackground(.hidden)
        .fondoCalma()
        .navigationTitle("Carrera")
        .toolbar {
            ToolbarItem(placement: .barraDerecha) {
                Button { nueva = true } label: { Label("Nueva candidatura", systemImage: "plus") }
                    .disabled(!app.esAdmin)
            }
        }
        .sheet(isPresented: $nueva) { CarreraNuevaView(m: m) }
        .sheet(item: $editando) { c in CarreraEditarView(m: m, candidatura: c) }
        .confirmationDialog("¿Borrar esta candidatura?", isPresented: Binding(get: { aBorrar != nil }, set: { if !$0 { aBorrar = nil } }),
                            titleVisibility: .visible, presenting: aBorrar) { c in
            Button("Borrar «\(c.empresa) · \(c.puesto)»", role: .destructive) { Task { await m.borrar(c) } }
            Button("Cancelar", role: .cancel) {}
        } message: { _ in
            Text("No se puede deshacer.")
        }
        .refreshable { await m.cargar() }
        .overlay {
            if m.cargando && !m.cargado { ProgressView() }
        }
        .task(id: app.conectado) {
            m.app = app
            await m.cargar()
        }
    }

    private func yaSeguida(_ o: CarreraOferta) -> Bool {
        guard let e = o.enlace, !e.isEmpty else { return false }
        return m.enlacesSeguidos.contains(e)
    }

    private func cabecera(_ t: String) -> some View {
        Text(t)
            .font(.footnote.weight(.bold))
            .textCase(.uppercase)
            .foregroundStyle(Calma.ink)
            .accessibilityAddTraits(.isHeader)
    }
}

func tonoDeEstadoCarrera(_ estado: String) -> Tono {
    switch estado {
    case "aplicado": return .info
    case "entrevista": return .plum
    case "oferta": return .acc
    case "descartado": return .bad
    default: return .neutro
    }
}

// MARK: - Filas

private struct FilaCandidatura: View {
    let c: CarreraCandidatura

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack(alignment: .firstTextBaseline) {
                Text(c.empresa).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                Spacer(minLength: 8)
                Pastilla(texto: c.estado, tono: tonoDeEstadoCarrera(c.estado))
            }
            Text(c.puesto).font(.subheadline).foregroundStyle(Calma.t2)
            if let p = c.proximoPaso, !p.isEmpty {
                Text("Próximo paso: \(p)").font(.footnote).foregroundStyle(Calma.t2)
            }
            if let f = c.followUp, !f.isEmpty {
                Text("Seguimiento \(Formato.fechaCorta(f))").font(.footnote).foregroundStyle(Calma.warn)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .frame(minHeight: 44)
        .contentShape(Rectangle())
        .accessibilityElement(children: .combine)
        .accessibilityHint("Toca para editar")
    }
}

private struct FilaOferta: View {
    @Environment(AppModel.self) private var app
    let oferta: CarreraOferta
    let yaSeguida: Bool
    let seguir: () -> Void

    private var meta: String {
        var partes = [oferta.empresa, oferta.lugar, oferta.modalidad, oferta.comoSolicitar, oferta.puntosTexto]
            .compactMap { $0 }.filter { !$0.isEmpty }
        if partes.isEmpty { partes = [""] }
        return partes.joined(separator: " · ")
    }

    var body: some View {
        HStack(alignment: .center, spacing: 12) {
            VStack(alignment: .leading, spacing: 3) {
                if let url = urlOferta {
                    Button { Plataforma.abrir(url) } label: {
                        Text(oferta.titulo).font(.body.weight(.semibold)).foregroundStyle(Calma.accInk).multilineTextAlignment(.leading)
                    }
                    .buttonStyle(.plain)
                    .accessibilityHint("Abre la oferta en el navegador")
                } else {
                    Text(oferta.titulo).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                }
                Text(meta).font(.footnote).foregroundStyle(Calma.t2)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            Button(action: seguir) {
                Text(yaSeguida ? "Siguiendo" : "Seguir")
                    .font(.subheadline.weight(.semibold))
                    .foregroundStyle(yaSeguida ? Tono.neutro.texto : Tono.acc.texto)
                    .padding(.horizontal, 14)
                    .frame(minHeight: 44)
                    .background(yaSeguida ? Tono.neutro.fondo : Tono.acc.fondo, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
            }
            .buttonStyle(.plain)
            .disabled(yaSeguida || !app.esAdmin)
        }
        .frame(minHeight: 44)
    }

    private var urlOferta: URL? {
        guard let e = oferta.enlace, let url = URL(string: e), let esquema = url.scheme, esquema == "https" || esquema == "http" else { return nil }
        return url
    }
}

// MARK: - Formularios

struct CarreraNuevaView: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    let m: CarreraModel
    @State private var empresa = ""
    @State private var puesto = ""
    @State private var enlace = ""
    @State private var guardando = false

    private var valido: Bool {
        !empresa.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
            && !puesto.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
    }

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    TextField("Empresa", text: $empresa)
                    TextField("Puesto", text: $puesto)
                    TextField("Enlace (opcional)", text: $enlace).campoDireccion()
                }
                if let e = m.error { Section { Text(e).foregroundStyle(Calma.bad) } }
            }
            .navigationTitle("Nueva candidatura")
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Añadir") { Task { await guardar() } }
                        .disabled(guardando || !valido || !app.esAdmin)
                }
            }
        }
        .hojaMediaOGrande()
        .tamanoDeHoja(ancho: 440, alto: 320)
    }

    private func guardar() async {
        guardando = true
        defer { guardando = false }
        if await m.seguir(empresa: empresa, puesto: puesto, enlace: enlace.trimmingCharacters(in: .whitespacesAndNewlines)) {
            dismiss()
        }
    }
}

struct CarreraEditarView: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    let m: CarreraModel
    let candidatura: CarreraCandidatura
    @State private var estado: String
    @State private var proximoPaso: String
    @State private var conSeguimiento: Bool
    @State private var seguimiento: Date
    @State private var guardando = false

    init(m: CarreraModel, candidatura: CarreraCandidatura) {
        self.m = m
        self.candidatura = candidatura
        _estado = State(initialValue: candidatura.estado)
        _proximoPaso = State(initialValue: candidatura.proximoPaso ?? "")
        let f = candidatura.followUp.flatMap { PODate.dia($0) }
        _conSeguimiento = State(initialValue: f != nil)
        _seguimiento = State(initialValue: f ?? Date())
    }

    private var opciones: [String] {
        var o = m.estados
        if !o.contains(estado) { o.append(estado) }
        return o
    }

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    Text(candidatura.empresa).font(.headline)
                    Text(candidatura.puesto).foregroundStyle(Calma.t2)
                    if let e = candidatura.enlace, let url = URL(string: e), let esquema = url.scheme, esquema == "https" || esquema == "http" {
                        Link("Abrir la oferta", destination: url)
                    }
                }
                Section {
                    Picker("Estado", selection: $estado) {
                        ForEach(opciones, id: \.self) { Text(String($0.prefix(1)).uppercased() + String($0.dropFirst())).tag($0) }
                    }
                    TextField("Próximo paso", text: $proximoPaso, axis: .vertical).lineLimit(1...3)
                    Toggle("Seguimiento", isOn: $conSeguimiento)
                    if conSeguimiento {
                        DatePicker("Fecha", selection: $seguimiento, displayedComponents: .date)
                            .environment(\.locale, Locale(identifier: "es_ES"))
                    }
                }
                if let e = m.error { Section { Text(e).foregroundStyle(Calma.bad) } }
            }
            .navigationTitle("Candidatura")
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Guardar") { Task { await guardar() } }
                        .disabled(guardando || !app.esAdmin)
                }
            }
        }
        .hojaMediaOGrande()
        .tamanoDeHoja(ancho: 440, alto: 420)
    }

    private func guardar() async {
        guardando = true
        defer { guardando = false }
        // El servidor no deja quitar un seguimiento: solo se envía si hay fecha.
        let f: String? = conSeguimiento ? PODate.claveDia(seguimiento) : nil
        let cambioEstado: String? = estado != candidatura.estado ? estado : nil
        let paso: String? = proximoPaso != (candidatura.proximoPaso ?? "") ? proximoPaso : nil
        if cambioEstado == nil && paso == nil && f == candidatura.followUp { dismiss(); return }
        if await m.cambiar(candidatura, estado: cambioEstado, proximoPaso: paso, seguimiento: f) { dismiss() }
    }
}
