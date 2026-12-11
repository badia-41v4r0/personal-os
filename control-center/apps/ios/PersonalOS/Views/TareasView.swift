import SwiftUI
import PersonalOSKit

/// Tareas con pantalla propia: atrasadas, hoy, próximas y sin fecha, con filtro por área. Se abre desde Áreas.
struct TareasView: View {
    @Environment(AppModel.self) private var app
    @State private var formulario: FormularioTarea?
    @State private var aBorrar: Tarea?

    var body: some View {
        let m = app.tareas
        List {
            if !m.clavesDeArea.isEmpty {
                FiltroAreas()
                    .listRowInsets(EdgeInsets())
                    .listRowSeparator(.hidden)
                    .listRowBackground(Color.clear)
            }
            if let e = m.error {
                BannerError(mensaje: e) { Task { await m.cargar() } }
                    .listRowSeparator(.hidden)
                    .listRowBackground(Color.clear)
            }
            if !app.esAdmin {
                Label("Tu cuenta solo puede ver las tareas. Para cambiarlas hace falta una cuenta de administrador.",
                      systemImage: "lock")
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
                    .listRowBackground(Color.clear)
            }
            ForEach(m.grupos) { grupo in
                Section {
                    ForEach(grupo.tareas) { t in
                        FilaTareaNativa(tarea: t, formulario: $formulario, aBorrar: $aBorrar)
                            .listRowBackground(Color.clear)
                    }
                } header: {
                    Text("\(grupo.titulo) · \(grupo.tareas.count)")
                        .font(.footnote.weight(.bold))
                        .textCase(.uppercase)
                        .foregroundStyle(grupo.clave == .atrasadas ? Calma.bad : Calma.ink)
                        .accessibilityAddTraits(.isHeader)
                }
            }
            if m.grupos.isEmpty && m.cargado {
                EstadoVacio(icono: "checkmark.circle", titulo: "Todo hecho",
                            detalle: m.filtroArea == nil ? "No tienes tareas pendientes." : "No hay tareas pendientes en esta área.")
                    .listRowBackground(Color.clear)
            }
            if !m.hechasVisibles.isEmpty {
                Section {
                    ForEach(m.hechasVisibles) { t in
                        FilaTareaNativa(tarea: t, formulario: $formulario, aBorrar: $aBorrar)
                            .listRowBackground(Color.clear)
                    }
                } header: {
                    Text("Hechas recientemente")
                        .font(.footnote.weight(.bold))
                        .textCase(.uppercase)
                        .foregroundStyle(Calma.ink)
                        .accessibilityAddTraits(.isHeader)
                }
            }
            Section {
                NavigationLink {
                    PanelWebView(ruta: "/tareas/", titulo: "Tareas")
                } label: {
                    Label("Ver todo en el panel", systemImage: "safari")
                        .foregroundStyle(Calma.accInk)
                        .frame(minHeight: 44)
                }
                .listRowBackground(Color.clear)
            }
        }
        .listStyle(.plain)
        .scrollContentBackground(.hidden)
        .fondoCalma()
        .navigationTitle("Tareas")
        .toolbar {
            ToolbarItem(placement: .barraDerecha) {
                Button { formulario = FormularioTarea(tarea: nil) } label: { Label("Nueva tarea", systemImage: "plus") }
                    .disabled(!app.esAdmin)
            }
        }
        .sheet(item: $formulario) { f in
            TareaFormView(tarea: f.tarea, areaInicial: m.filtroArea ?? "personal")
        }
        .confirmationDialog("¿Borrar esta tarea?", isPresented: Binding(get: { aBorrar != nil }, set: { if !$0 { aBorrar = nil } }),
                            titleVisibility: .visible, presenting: aBorrar) { t in
            Button("Borrar «\(t.texto)»", role: .destructive) { Task { await m.borrar(t) } }
            Button("Cancelar", role: .cancel) {}
        }
        .refreshable { await m.cargar() }
        .overlay {
            if m.cargando && !m.cargado { ProgressView() }
        }
        .task(id: app.conectado) { await m.cargar() }
    }
}

struct FormularioTarea: Identifiable {
    let tarea: Tarea?
    var id: String { tarea?.id ?? "nueva" }
}

// MARK: - Filtro por área

private struct FiltroAreas: View {
    @Environment(AppModel.self) private var app

    var body: some View {
        let m = app.tareas
        ScrollView(.horizontal, showsIndicators: false) {
            HStack(spacing: 8) {
                chip("Todas", activo: m.filtroArea == nil) { m.filtroArea = nil }
                ForEach(m.clavesDeArea, id: \.self) { clave in
                    chip(m.nombreArea(clave), activo: m.filtroArea == clave) { m.filtroArea = clave }
                }
            }
            .padding(.horizontal, 16)
            .padding(.vertical, 4)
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

// MARK: - Fila

private struct FilaTareaNativa: View {
    @Environment(AppModel.self) private var app
    let tarea: Tarea
    @Binding var formulario: FormularioTarea?
    @Binding var aBorrar: Tarea?

    private var hecha: Bool { tarea.hecho ?? false }
    private var puedeEditar: Bool { app.esAdmin && tarea.serverId != nil && !hecha }

    private var vencida: Bool {
        guard !hecha, let f = tarea.fecha, !f.isEmpty else { return false }
        return f < PODate.claveDia(Date())
    }

    private var textoFecha: String? {
        guard let f = tarea.fecha, !f.isEmpty else { return nil }
        let hoy = PODate.claveDia(Date())
        if hecha { return Formato.fechaCorta(f) }
        if vencida { return "Atrasada · \(Formato.fechaCorta(f))" }
        if f == hoy { return "Hoy" }
        return Formato.fechaCorta(f)
    }

    var body: some View {
        HStack(alignment: .top, spacing: 4) {
            Button {
                Task { await app.tareas.alternar(tarea) }
            } label: {
                Image(systemName: hecha ? "checkmark.circle.fill" : "circle")
                    .font(.title2)
                    .foregroundStyle(hecha ? Calma.acc : Calma.t3)
                    .frame(width: 44, height: 44)
                    .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .disabled(!app.esAdmin)
            .accessibilityLabel(hecha ? "Marcar «\(tarea.texto)» como pendiente" : "Marcar «\(tarea.texto)» como hecha")

            Button {
                formulario = FormularioTarea(tarea: tarea)
            } label: {
                VStack(alignment: .leading, spacing: 4) {
                    Text(tarea.texto)
                        .font(.body)
                        .strikethrough(hecha)
                        .foregroundStyle(hecha ? Calma.t2 : Calma.ink)
                        .multilineTextAlignment(.leading)
                    HStack(spacing: 8) {
                        if let a = tarea.area, !a.isEmpty {
                            Text(app.tareas.nombreArea(a))
                                .font(.caption2.weight(.semibold))
                                .padding(.horizontal, 8)
                                .padding(.vertical, 3)
                                .foregroundStyle(Calma.t2)
                                .background(Calma.fill, in: Capsule())
                        }
                        if let f = textoFecha {
                            Text(f)
                                .font(.caption)
                                .foregroundStyle(vencida ? Calma.bad : Calma.t2)
                        }
                    }
                }
                .frame(maxWidth: .infinity, minHeight: 44, alignment: .leading)
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .disabled(!puedeEditar)
            .accessibilityHint(puedeEditar ? "Toca para editarla" : "")
        }
        .swipeActions(edge: .trailing, allowsFullSwipe: false) {
            if puedeEditar {
                Button(role: .destructive) { aBorrar = tarea } label: { Label("Borrar", systemImage: "trash") }
            }
        }
        .contextMenu {
            if puedeEditar {
                Button { formulario = FormularioTarea(tarea: tarea) } label: { Label("Editar", systemImage: "pencil") }
                Button(role: .destructive) { aBorrar = tarea } label: { Label("Borrar", systemImage: "trash") }
            }
        }
    }
}

// MARK: - Crear y editar

struct TareaFormView: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    let tarea: Tarea?
    @State private var texto: String
    @State private var conFecha: Bool
    @State private var fecha: Date
    @State private var area: String
    @State private var guardando = false

    init(tarea: Tarea?, areaInicial: String) {
        self.tarea = tarea
        _texto = State(initialValue: tarea?.texto ?? "")
        let f = tarea?.fecha.flatMap { PODate.dia($0) }
        _conFecha = State(initialValue: f != nil)
        _fecha = State(initialValue: f ?? Date())
        _area = State(initialValue: tarea?.area ?? areaInicial)
    }

    private var opciones: [String] {
        var o = app.tareas.clavesDeArea
        if !o.contains(area) { o.append(area) }
        return o
    }

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    TextField("¿Qué tienes que hacer?", text: $texto, axis: .vertical)
                        .lineLimit(1...4)
                    Toggle("Con fecha", isOn: $conFecha)
                    if conFecha {
                        DatePicker("Fecha", selection: $fecha, displayedComponents: .date)
                            .environment(\.locale, Locale(identifier: "es_ES"))
                    }
                    Picker("Área", selection: $area) {
                        ForEach(opciones, id: \.self) { Text(app.tareas.nombreArea($0)).tag($0) }
                    }
                }
                if let e = app.tareas.error { Section { Text(e).foregroundStyle(Calma.bad) } }
            }
            .navigationTitle(tarea == nil ? "Nueva tarea" : "Editar tarea")
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Guardar") { Task { await guardar() } }
                        .disabled(guardando || texto.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty || !app.esAdmin)
                }
            }
        }
        .hojaMediaOGrande()
        .tamanoDeHoja(ancho: 440, alto: 340)
    }

    private func guardar() async {
        guardando = true
        defer { guardando = false }
        let d: Date? = conFecha ? fecha : nil
        let ok: Bool
        if let t = tarea {
            ok = await app.tareas.editar(t, texto: texto, fecha: d, area: area)
        } else {
            ok = await app.tareas.crear(texto: texto, fecha: d, area: area)
        }
        if ok { dismiss() }
    }
}
