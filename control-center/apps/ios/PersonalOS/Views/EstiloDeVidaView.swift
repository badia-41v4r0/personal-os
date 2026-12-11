import SwiftUI
import PersonalOSKit

/// Estilo de vida con pantalla propia: viajes, actividades, compras, garantías, suscripciones e intereses.
struct EstiloDeVidaView: View {
    @Environment(AppModel.self) private var app
    @State private var m = EstiloDeVidaModel()
    @State private var anadiendo = false
    @State private var aBorrar: EstiloElemento?

    private func icono(_ tipo: String) -> String {
        switch tipo {
        case "viaje": return "airplane"
        case "actividad": return "figure.walk"
        case "compra": return "bag"
        case "garantia": return "checkmark.shield"
        case "suscripcion": return "arrow.triangle.2.circlepath"
        case "interes": return "star"
        default: return "leaf"
        }
    }

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                cabecera
                if let e = m.error {
                    BannerError(mensaje: e) { Task { await m.cargar() } }
                }
                if !app.esAdmin {
                    Label("Tu cuenta solo puede ver esta lista. Para cambiarla hace falta una cuenta de administrador.",
                          systemImage: "lock")
                        .font(.footnote)
                        .foregroundStyle(Calma.t2)
                }
                if m.elementos.isEmpty && m.cargado {
                    EstadoVacio(icono: "leaf", titulo: "Aún no has añadido nada", detalle: "Viajes, actividades, compras, garantías…")
                        .tarjeta()
                }
                ForEach(m.grupos) { g in
                    grupo(g)
                }
            }
            .padding(.horizontal, 20)
            .padding(.top, 8)
            .padding(.bottom, 32)
            .frame(maxWidth: 720, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .fondoCalma()
        .navigationTitle("Estilo de vida")
        .tituloEnLinea()
        .toolbar {
            ToolbarItem(placement: .barraDerecha) {
                Button { anadiendo = true } label: { Label("Añadir", systemImage: "plus") }
                    .disabled(!app.esAdmin)
            }
        }
        .sheet(isPresented: $anadiendo) { EstiloFormulario(m: m) }
        .confirmationDialog("¿Quitar este elemento?", isPresented: Binding(get: { aBorrar != nil }, set: { if !$0 { aBorrar = nil } }),
                            titleVisibility: .visible, presenting: aBorrar) { e in
            Button("Quitar «\(e.titulo)»", role: .destructive) { Task { await m.borrar(e) } }
            Button("Cancelar", role: .cancel) {}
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

    private var cabecera: some View {
        HStack(spacing: 12) {
            Image(systemName: "leaf")
                .font(.title2)
                .foregroundStyle(Calma.accInk)
                .frame(width: 44, height: 44)
                .background(Calma.accSoft, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                .accessibilityHidden(true)
            VStack(alignment: .leading, spacing: 2) {
                Text("Estilo de vida")
                    .font(.system(.title, design: .default).weight(.semibold))
                    .foregroundStyle(Calma.ink)
                    .accessibilityAddTraits(.isHeader)
                Text(m.elementos.isEmpty ? "Viajes, actividades, compras, garantías y lo que te interesa."
                     : "\(m.elementos.count) \(m.elementos.count == 1 ? "elemento" : "elementos")")
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
            }
        }
    }

    private func grupo(_ g: EstiloGrupo) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            TituloSeccion(texto: g.titulo)
            VStack(spacing: 0) {
                ForEach(g.elementos) { e in
                    HStack(spacing: 12) {
                        Image(systemName: icono(e.tipo))
                            .foregroundStyle(Calma.accInk)
                            .frame(width: 28)
                            .accessibilityHidden(true)
                        VStack(alignment: .leading, spacing: 2) {
                            Text(e.titulo).font(.body).foregroundStyle(Calma.ink)
                            if let n = e.nota, !n.isEmpty {
                                Text(n).font(.caption).foregroundStyle(Calma.t2)
                            }
                        }
                        Spacer()
                        if let d = e.dia, !d.isEmpty {
                            Text(Formato.fechaCorta(d)).font(.caption).foregroundStyle(Calma.t2)
                        }
                        if app.esAdmin {
                            Button { aBorrar = e } label: {
                                Image(systemName: "trash")
                                    .foregroundStyle(Calma.t3)
                                    .frame(width: 44, height: 44)
                                    .contentShape(Rectangle())
                            }
                            .buttonStyle(.plain)
                            .accessibilityLabel("Quitar \(e.titulo)")
                        }
                    }
                    .frame(minHeight: 44)
                    if e.id != g.elementos.last?.id { Divider().overlay(Calma.line) }
                }
            }
            .tarjeta()
        }
    }
}

// MARK: - Añadir

private struct EstiloFormulario: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    let m: EstiloDeVidaModel
    @State private var tipo = "viaje"
    @State private var titulo = ""
    @State private var conFecha = false
    @State private var fecha = Date()
    @State private var guardando = false

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    Picker("Tipo", selection: $tipo) {
                        ForEach(EstiloTipos.todos) { t in Text(t.titulo).tag(t.clave) }
                    }
                    TextField("Título", text: $titulo)
                    Toggle("Con fecha", isOn: $conFecha)
                    if conFecha {
                        DatePicker("Fecha", selection: $fecha, displayedComponents: .date)
                            .environment(\.locale, Locale(identifier: "es_ES"))
                    }
                }
                if let e = m.error { Section { Text(e).foregroundStyle(Calma.bad) } }
            }
            .navigationTitle("Añadir")
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Guardar") { Task { await guardar() } }
                        .disabled(guardando || !app.esAdmin || titulo.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                }
            }
        }
        .hojaMediaOGrande()
        .tamanoDeHoja(ancho: 440, alto: 320)
    }

    private func guardar() async {
        guardando = true
        defer { guardando = false }
        if await m.crear(tipo: tipo, titulo: titulo, dia: conFecha ? fecha : nil) { dismiss() }
    }
}
