import SwiftUI
import PersonalOSKit

/// Objetivos con pantalla propia: los que persigues (con hitos y progreso) y los hábitos de hoy.
struct ObjetivosView: View {
    @Environment(AppModel.self) private var app
    @State private var m = ObjetivosModel()
    @State private var nuevoObjetivo = false
    @State private var nuevoHabito = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                cabecera
                if let e = m.error {
                    BannerError(mensaje: e) { Task { await m.cargar() } }
                }
                if !app.esAdmin {
                    Label("Tu cuenta solo puede ver los objetivos. Para cambiarlos hace falta una cuenta de administrador.",
                          systemImage: "lock")
                        .font(.footnote)
                        .foregroundStyle(Calma.t2)
                }
                habitos
                VStack(alignment: .leading, spacing: 10) {
                    TituloSeccion(texto: "En marcha")
                    if m.activos.isEmpty && m.cargado {
                        EstadoVacio(icono: "target", titulo: "Sin objetivos activos", detalle: "Crea el primero con el botón +.")
                            .tarjeta()
                    }
                    ForEach(m.activos) { o in
                        TarjetaObjetivo(m: m, objetivo: o)
                    }
                }
                if !m.cerrados.isEmpty { cerrados }
            }
            .padding(.horizontal, 20)
            .padding(.top, 8)
            .padding(.bottom, 32)
            .frame(maxWidth: 720, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .fondoCalma()
        .navigationTitle("Objetivos")
        .tituloEnLinea()
        .toolbar {
            ToolbarItem(placement: .barraDerecha) {
                Button { nuevoObjetivo = true } label: { Label("Nuevo objetivo", systemImage: "plus") }
                    .disabled(!app.esAdmin)
            }
        }
        .sheet(isPresented: $nuevoObjetivo) { ObjetivoForm(m: m) }
        .sheet(isPresented: $nuevoHabito) { HabitoForm(m: m) }
        .refreshable { await m.cargar() }
        .overlay {
            if m.cargando && !m.cargado { ProgressView() }
        }
        .task(id: app.conectado) {
            m.app = app
            await m.cargar()
        }
    }

    private var cabecera: some View {
        HStack(spacing: 12) {
            Image(systemName: "target")
                .font(.title2)
                .foregroundStyle(Calma.accInk)
                .frame(width: 44, height: 44)
                .background(Calma.accSoft, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                .accessibilityHidden(true)
            VStack(alignment: .leading, spacing: 2) {
                Text("Objetivos")
                    .font(.system(.title, design: .default).weight(.semibold))
                    .foregroundStyle(Calma.ink)
                    .accessibilityAddTraits(.isHeader)
                Text("Lo que persigues y los hábitos que te acercan. El progreso sale de hitos reales.")
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
            }
        }
    }

    // MARK: Hábitos

    private var habitos: some View {
        VStack(alignment: .leading, spacing: 10) {
            TituloSeccion(texto: "Hábitos de hoy", accion: accionNuevoHabito)
            VStack(spacing: 0) {
                if m.habitos.isEmpty {
                    Text("Sin hábitos todavía.")
                        .font(.subheadline)
                        .foregroundStyle(Calma.t2)
                        .frame(maxWidth: .infinity, minHeight: 44, alignment: .leading)
                }
                ForEach(m.habitos) { h in
                    HStack(spacing: 4) {
                        Button {
                            Task { await m.alternarHabito(h) }
                        } label: {
                            Image(systemName: h.hoy ? "checkmark.circle.fill" : "circle")
                                .font(.title2)
                                .foregroundStyle(h.hoy ? Calma.acc : Calma.t3)
                                .frame(width: 44, height: 44)
                                .contentShape(Rectangle())
                        }
                        .buttonStyle(.plain)
                        .disabled(!app.esAdmin)
                        .accessibilityLabel(h.hoy ? "Desmarcar «\(h.nombre)» de hoy" : "Marcar «\(h.nombre)» como hecho hoy")
                        Text(h.nombre).font(.body).foregroundStyle(Calma.ink)
                        Spacer()
                        semana(h.semana)
                        if h.racha > 0 {
                            Text("\(h.racha) d")
                                .font(.caption.weight(.semibold))
                                .foregroundStyle(Calma.t2)
                                .frame(minWidth: 30, alignment: .trailing)
                        }
                    }
                    .frame(minHeight: 44)
                    if h.id != m.habitos.last?.id { Divider().overlay(Calma.line) }
                }
            }
            .tarjeta()
        }
    }

    private var accionNuevoHabito: (titulo: String, ejecutar: () -> Void)? {
        if app.esAdmin { return (titulo: "Nuevo", ejecutar: { nuevoHabito = true }) }
        return nil
    }

    private func semana(_ dias: [Bool]) -> some View {
        HStack(spacing: 3) {
            ForEach(Array(dias.enumerated()), id: \.offset) { _, hecho in
                Circle()
                    .fill(hecho ? Calma.acc : Calma.fill)
                    .frame(width: 8, height: 8)
            }
        }
        .accessibilityHidden(true)
    }

    // MARK: Cerrados

    private var cerrados: some View {
        VStack(alignment: .leading, spacing: 10) {
            TituloSeccion(texto: "Cerrados")
            VStack(spacing: 0) {
                ForEach(m.cerrados) { o in
                    HStack {
                        Text(o.titulo).font(.body).foregroundStyle(Calma.t2).strikethrough(o.estado == "abandoned")
                        Spacer()
                        Pastilla(texto: ObjetivosTexto.estado(o.estado), tono: o.estado == "done" ? .acc : .neutro)
                    }
                    .frame(minHeight: 44)
                    .contextMenu {
                        if app.esAdmin {
                            Button { Task { await m.cambiarEstado(o, a: "active") } } label: {
                                Label("Reabrir", systemImage: "arrow.uturn.backward")
                            }
                        }
                    }
                    if o.id != m.cerrados.last?.id { Divider().overlay(Calma.line) }
                }
            }
            .tarjeta()
        }
    }
}

// MARK: - Un objetivo

private struct TarjetaObjetivo: View {
    @Environment(AppModel.self) private var app
    let m: ObjetivosModel
    let objetivo: ObjetivosMeta
    @State private var hito = ""

    private var detalle: String {
        var partes = [objetivo.area, ObjetivosTexto.horizonte(objetivo.horizonte)]
        if let f = objetivo.fecha, !f.isEmpty { partes.append(Formato.fechaCorta(f)) }
        return partes.joined(separator: " · ")
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .top) {
                VStack(alignment: .leading, spacing: 3) {
                    Text(objetivo.titulo).font(.headline).foregroundStyle(Calma.ink)
                    Text(detalle).font(.caption).foregroundStyle(Calma.t2)
                }
                Spacer()
                Text(objetivo.progreso.map { "\($0) %" } ?? "Sin hitos")
                    .font(.subheadline.weight(.semibold))
                    .foregroundStyle(Calma.t2)
            }
            if let p = objetivo.progreso {
                ProgressView(value: Double(min(max(p, 0), 100)), total: 100)
                    .tint(Calma.acc)
                    .accessibilityHidden(true)
            }
            ForEach(objetivo.hitos) { h in
                Button {
                    Task { await m.alternarHito(h) }
                } label: {
                    HStack(spacing: 8) {
                        Image(systemName: h.hecho ? "checkmark.square.fill" : "square")
                            .font(.title3)
                            .foregroundStyle(h.hecho ? Calma.acc : Calma.t3)
                        Text(h.titulo)
                            .font(.body)
                            .strikethrough(h.hecho)
                            .foregroundStyle(h.hecho ? Calma.t2 : Calma.ink)
                            .multilineTextAlignment(.leading)
                        Spacer(minLength: 0)
                    }
                    .frame(minHeight: 44)
                    .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .disabled(!app.esAdmin)
            }
            if app.esAdmin {
                HStack(spacing: 8) {
                    TextField("Nuevo hito", text: $hito)
                        .textFieldStyle(.roundedBorder)
                        .onSubmit { anadir() }
                    Button("Añadir") { anadir() }
                        .buttonStyle(EstiloBotonSuave(tono: .neutro))
                        .disabled(hito.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                }
                HStack(spacing: 8) {
                    Button("Conseguido") { Task { await m.cambiarEstado(objetivo, a: "done") } }
                        .buttonStyle(EstiloBotonSuave(tono: .acc))
                    Button("Abandonar") { Task { await m.cambiarEstado(objetivo, a: "abandoned") } }
                        .buttonStyle(EstiloBotonSuave(tono: .neutro))
                }
            }
        }
        .tarjeta()
    }

    private func anadir() {
        let t = hito
        Task {
            if await m.nuevoHito(objetivo, titulo: t) { hito = "" }
        }
    }
}

private func objetivosMayuscula(_ s: String) -> String {
    guard let primera = s.first else { return s }
    return String(primera).uppercased() + String(s.dropFirst())
}

// MARK: - Formularios

private struct ObjetivoForm: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    let m: ObjetivosModel
    @State private var titulo = ""
    @State private var area = "personal"
    @State private var horizonte = "medio"
    @State private var conFecha = false
    @State private var fecha = Date()
    @State private var guardando = false

    private let areas = ["personal", "carrera", "fitness", "educacion", "finanzas"]
    private let plazos = ["corto", "medio", "largo"]

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    TextField("¿Qué quieres conseguir?", text: $titulo, axis: .vertical)
                        .lineLimit(1...3)
                    Picker("Área", selection: $area) {
                        ForEach(areas, id: \.self) { Text(objetivosMayuscula($0)).tag($0) }
                    }
                    Picker("Plazo", selection: $horizonte) {
                        ForEach(plazos, id: \.self) { p in Text(ObjetivosTexto.horizonte(p)).tag(p) }
                    }
                    Toggle("Con fecha", isOn: $conFecha)
                    if conFecha {
                        DatePicker("Fecha", selection: $fecha, displayedComponents: .date)
                            .environment(\.locale, Locale(identifier: "es_ES"))
                    }
                }
                if let e = m.error { Section { Text(e).foregroundStyle(Calma.bad) } }
            }
            .navigationTitle("Nuevo objetivo")
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Crear") { Task { await guardar() } }
                        .disabled(guardando || !app.esAdmin || titulo.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                }
            }
        }
        .hojaMediaOGrande()
        .tamanoDeHoja(ancho: 440, alto: 380)
    }

    private func guardar() async {
        guardando = true
        defer { guardando = false }
        if await m.crear(titulo: titulo, area: area, horizonte: horizonte, fecha: conFecha ? fecha : nil) { dismiss() }
    }
}

private struct HabitoForm: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    let m: ObjetivosModel
    @State private var nombre = ""
    @State private var guardando = false

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    TextField("Nombre del hábito", text: $nombre)
                }
                if let e = m.error { Section { Text(e).foregroundStyle(Calma.bad) } }
            }
            .navigationTitle("Nuevo hábito")
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Añadir") { Task { await guardar() } }
                        .disabled(guardando || !app.esAdmin || nombre.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                }
            }
        }
        .hojaMedia()
        .tamanoDeHoja(ancho: 400, alto: 240)
    }

    private func guardar() async {
        guardando = true
        defer { guardando = false }
        if await m.crearHabito(nombre) { dismiss() }
    }
}
