import SwiftUI
import PersonalOSKit

struct AgendaView: View {
    @Environment(AppModel.self) private var app

    private enum Vista: String, CaseIterable, Identifiable {
        case hoy = "Hoy"
        case semana = "Semana"
        case tareas = "Tareas"
        var id: String { rawValue }
    }

    @State private var vista: Vista = .hoy
    @State private var nuevaTarea = false

    private var hoy: String { PODate.claveDia(Date()) }

    var body: some View {
        let m = app.agenda
        NavigationStack {
            VStack(spacing: 0) {
                Picker("Vista", selection: $vista) {
                    ForEach(Vista.allCases) { Text($0.rawValue).tag($0) }
                }
                .pickerStyle(.segmented)
                .padding(.horizontal, 16)
                .padding(.vertical, 10)

                if let e = m.error { BannerError(mensaje: e) { Task { await m.cargar() } }.padding(.horizontal, 16) }

                List {
                    switch vista {
                    case .hoy: contenidoHoy(m)
                    case .semana: contenidoSemana(m)
                    case .tareas: contenidoTareas(m)
                    }
                }
                .listStyle(.plain)
                .scrollContentBackground(.hidden)
                .refreshable { await m.cargar(refrescar: true) }
                .overlay {
                    if m.cargando && m.eventos.isEmpty && m.pendientes.isEmpty { ProgressView() }
                }
            }
            .fondoCalma()
            .navigationTitle("Agenda")
            .toolbar {
                ToolbarItem(placement: .barraDerecha) {
                    Button { nuevaTarea = true } label: { Label("Nueva tarea", systemImage: "plus") }
                        .disabled(!app.esAdmin)
                }
            }
            .sheet(isPresented: $nuevaTarea) { NuevaTareaView() }
            .task(id: app.conectado) { await m.cargar() }
        }
    }

    // MARK: Hoy

    @ViewBuilder
    private func contenidoHoy(_ m: AgendaModel) -> some View {
        let eventos = m.eventos.filter { $0.dia <= hoy && ($0.hasta ?? $0.dia) >= hoy }
            .sorted { ($0.inicio ?? "") < ($1.inicio ?? "") }
        let tareas = m.pendientes.filter { ($0.fecha ?? "9999") <= hoy }
        if let e = m.errorCalendario {
            Label(e, systemImage: "calendar.badge.exclamationmark")
                .font(.footnote).foregroundStyle(Calma.warn)
                .listRowBackground(Color.clear)
        }
        Section("Eventos de hoy") {
            if eventos.isEmpty { Text("Nada en el calendario hoy.").foregroundStyle(Calma.t2).listRowBackground(Color.clear) }
            ForEach(eventos) { FilaEvento(evento: $0).listRowBackground(Color.clear) }
        }
        Section("Tareas de hoy") {
            if tareas.isEmpty { Text("Sin tareas para hoy.").foregroundStyle(Calma.t2).listRowBackground(Color.clear) }
            ForEach(tareas) { t in FilaTarea(tarea: t).listRowBackground(Color.clear) }
        }
    }

    // MARK: Semana

    @ViewBuilder
    private func contenidoSemana(_ m: AgendaModel) -> some View {
        if let e = m.errorCalendario {
            Label(e, systemImage: "calendar.badge.exclamationmark")
                .font(.footnote).foregroundStyle(Calma.warn)
                .listRowBackground(Color.clear)
        }
        if m.dias.isEmpty && !m.cargando {
            EstadoVacio(icono: "calendar", titulo: "Semana libre", detalle: "No hay eventos en los próximos 7 días.")
                .listRowBackground(Color.clear)
        }
        ForEach(m.dias) { d in
            Section(tituloDia(d.clave)) {
                ForEach(d.eventos) { FilaEvento(evento: $0).listRowBackground(Color.clear) }
            }
        }
    }

    private func tituloDia(_ clave: String) -> String {
        guard let f = PODate.dia(clave) else { return clave }
        if clave == hoy { return "Hoy" }
        let df = DateFormatter()
        df.locale = Locale(identifier: "es_ES")
        df.dateFormat = "EEEE d 'de' MMMM"
        return df.string(from: f).capitalized
    }

    // MARK: Tareas

    @ViewBuilder
    private func contenidoTareas(_ m: AgendaModel) -> some View {
        Section("Pendientes") {
            if m.pendientes.isEmpty && !m.cargando { Text("Todo hecho.").foregroundStyle(Calma.t2).listRowBackground(Color.clear) }
            ForEach(m.pendientes) { FilaTarea(tarea: $0).listRowBackground(Color.clear) }
        }
        if !m.hechas.isEmpty {
            Section("Hechas recientemente") {
                ForEach(m.hechas) { FilaTarea(tarea: $0).listRowBackground(Color.clear) }
            }
        }
    }
}

private struct FilaEvento: View {
    let evento: EventoCalendario

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 14) {
            Text(evento.inicio ?? "Todo el día")
                .font(.system(.subheadline, design: .serif).monospacedDigit())
                .foregroundStyle(Calma.ink)
                .frame(width: 64, alignment: .leading)
            VStack(alignment: .leading, spacing: 2) {
                Text(evento.titulo).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                let detalle = [evento.fin.map { "hasta \($0)" }, evento.lugar, evento.calendario]
                    .compactMap { $0 }.filter { !$0.isEmpty }.joined(separator: " · ")
                if !detalle.isEmpty { Text(detalle).font(.footnote).foregroundStyle(Calma.t2) }
            }
            Spacer(minLength: 0)
            if evento.deJarvis == true { Pastilla(texto: "Jarvis", tono: .acc) }
        }
        .padding(.vertical, 4)
        .accessibilityElement(children: .combine)
    }
}

private struct FilaTarea: View {
    @Environment(AppModel.self) private var app
    let tarea: Tarea

    var body: some View {
        let hecha = tarea.hecho ?? false
        Button {
            Task { await app.agenda.alternar(tarea) }
        } label: {
            HStack(alignment: .top, spacing: 12) {
                Image(systemName: hecha ? "checkmark.circle.fill" : "circle")
                    .font(.title3)
                    .foregroundStyle(hecha ? Calma.acc : Calma.t3)
                VStack(alignment: .leading, spacing: 2) {
                    Text(tarea.texto)
                        .font(.body)
                        .strikethrough(hecha)
                        .foregroundStyle(hecha ? Calma.t2 : Calma.ink)
                        .multilineTextAlignment(.leading)
                    if let f = tarea.fecha {
                        Text(tarea.atrasada == true ? "Atrasada · \(f)" : f)
                            .font(.caption)
                            .foregroundStyle(tarea.atrasada == true ? Calma.bad : Calma.t2)
                    }
                }
                Spacer(minLength: 0)
            }
            .frame(minHeight: 44, alignment: .leading)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .disabled(!app.esAdmin)
        .accessibilityLabel("\(tarea.texto), \(hecha ? "hecha" : "pendiente")")
        .accessibilityHint(hecha ? "Toca para marcarla como pendiente" : "Toca para marcarla como hecha")
    }
}

private struct NuevaTareaView: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    @State private var texto = ""
    @State private var conFecha = false
    @State private var fecha = Date()
    @State private var guardando = false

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
                }
                if let e = app.agenda.error { Section { Text(e).foregroundStyle(Calma.bad) } }
            }
            .navigationTitle("Nueva tarea")
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Guardar") {
                        Task {
                            guardando = true
                            let ok = await app.agenda.crear(texto: texto, fecha: conFecha ? fecha : nil)
                            guardando = false
                            if ok { dismiss() }
                        }
                    }
                    .disabled(guardando || texto.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                }
            }
        }
        .hojaMedia()
        .tamanoDeHoja(ancho: 420, alto: 300)
    }
}
