import SwiftUI
import PersonalOSKit

/// Triage: lo que los agentes quieren hacer (esperan tu OK) y los avisos del sistema.
struct BandejaView: View {
    @Environment(AppModel.self) private var app

    private enum Pestana: String, CaseIterable, Identifiable {
        case decidir = "Por decidir"
        case avisos = "Avisos"
        var id: String { rawValue }
    }

    @State private var pestana: Pestana = .decidir

    var body: some View {
        let m = app.bandeja
        NavigationStack {
            VStack(spacing: 0) {
                Picker("Sección", selection: $pestana) {
                    Text("Por decidir (\(m.acciones.count))").tag(Pestana.decidir)
                    Text("Avisos (\(app.avisosSinLeer))").tag(Pestana.avisos)
                }
                .pickerStyle(.segmented)
                .padding(.horizontal, 16)
                .padding(.vertical, 10)

                if let e = m.error {
                    BannerError(mensaje: e) { Task { await m.cargar() } }.padding(.horizontal, 16)
                }

                List {
                    switch pestana {
                    case .decidir: decisiones(m)
                    case .avisos: avisos(m)
                    }
                }
                .listStyle(.plain)
                .scrollContentBackground(.hidden)
                .refreshable { await m.cargar() }
                .overlay {
                    if m.cargando && m.acciones.isEmpty && m.avisos.isEmpty { ProgressView() }
                }
            }
            .fondoCalma()
            .navigationTitle("Bandeja")
            .toolbar {
                if pestana == .avisos {
                    ToolbarItem(placement: .barraDerecha) {
                        Button { Task { await m.marcarTodas() } } label: { Label("Marcar todo como leído", systemImage: "checkmark.circle") }
                            .disabled(app.avisosSinLeer == 0)
                    }
                }
            }
            .task(id: app.conectado) { await m.cargar() }
        }
    }

    // MARK: Por decidir

    @ViewBuilder
    private func decisiones(_ m: BandejaModel) -> some View {
        if m.acciones.isEmpty && !m.cargando {
            EstadoVacio(icono: "checkmark.seal", titulo: "Nada por decidir",
                        detalle: "Cuando un agente quiera hacer algo, te lo enseñará aquí antes de hacerlo.")
                .listRowBackground(Color.clear)
                .listRowSeparator(.hidden)
        }
        ForEach(m.acciones) { a in
            AccionFila(accion: a, ocupada: m.decidiendo.contains(a.id)) { aprobar in
                Task { await m.decidir(a, aprobar: aprobar) }
            }
            .listRowBackground(Color.clear)
            .listRowSeparator(.hidden)
            .listRowInsets(EdgeInsets(top: 6, leading: 16, bottom: 6, trailing: 16))
            .swipeActions(edge: .leading, allowsFullSwipe: false) {
                Button { Task { await m.decidir(a, aprobar: true) } } label: { Label("Aprobar", systemImage: "checkmark") }
                    .tint(Calma.acc)
            }
            .swipeActions(edge: .trailing, allowsFullSwipe: false) {
                Button(role: .destructive) { Task { await m.decidir(a, aprobar: false) } } label: { Label("Rechazar", systemImage: "xmark") }
            }
        }
    }

    // MARK: Avisos

    @ViewBuilder
    private func avisos(_ m: BandejaModel) -> some View {
        if m.avisos.isEmpty && !m.cargando {
            EstadoVacio(icono: "bell", titulo: "Sin avisos", detalle: "Los avisos del sistema y de tus asistentes saldrán aquí.")
                .listRowBackground(Color.clear)
                .listRowSeparator(.hidden)
        }
        ForEach(m.avisos) { n in
            AvisoFila(aviso: n)
                .contentShape(Rectangle())
                .onTapGesture { abrir(n, m) }
                .listRowBackground(Calma.bg)
                .swipeActions(edge: .leading, allowsFullSwipe: true) {
                    if !n.leida {
                        Button { Task { await m.marcarLeida(id: n.id) } } label: { Label("Leída", systemImage: "envelope.open") }
                            .tint(Calma.info)
                    }
                }
                .accessibilityAddTraits(.isButton)
        }
    }

    private func abrir(_ n: Notificacion, _ m: BandejaModel) {
        if !n.leida { Task { await m.marcarLeida(id: n.id) } }
        guard let url = n.url, url != "/", !url.hasPrefix("/bandeja") else { return }
        app.abrirRuta(url)
    }
}

private struct AvisoFila: View {
    let aviso: Notificacion

    private var tono: Tono {
        switch aviso.level {
        case "critical": return .bad
        case "action": return .warn
        case "info": return .info
        default: return .neutro
        }
    }

    var body: some View {
        HStack(alignment: .top, spacing: 12) {
            Circle()
                .fill(aviso.leida ? Color.clear : Calma.acc)
                .frame(width: 9, height: 9)
                .padding(.top, 7)
                .accessibilityHidden(true)
            VStack(alignment: .leading, spacing: 4) {
                HStack {
                    Text(aviso.title)
                        .font(.body.weight(aviso.leida ? .regular : .semibold))
                        .foregroundStyle(Calma.ink)
                    Spacer(minLength: 4)
                    if let d = PODate.parse(aviso.ts) {
                        Text(PODate.hace(d)).font(.caption).foregroundStyle(Calma.t3)
                    }
                }
                if let b = aviso.body, !b.isEmpty {
                    Text(b).font(.subheadline).foregroundStyle(Calma.t2).lineLimit(3)
                }
                if let s = aviso.source, !s.isEmpty, s != "sistema" {
                    Pastilla(texto: s, tono: tono)
                }
            }
        }
        .padding(.vertical, 6)
        .accessibilityElement(children: .combine)
        .accessibilityLabel("\(aviso.leida ? "" : "Sin leer. ")\(aviso.title). \(aviso.body ?? "")")
    }
}

private struct AccionFila: View {
    let accion: Accion
    let ocupada: Bool
    let decidir: (Bool) -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 8) {
                Pastilla(texto: accion.capability, tono: .plum)
                if let actor = accion.actor, !actor.isEmpty { Pastilla(texto: actor, tono: .neutro) }
                Spacer()
                if let d = PODate.parse(accion.createdAt) {
                    Text(PODate.hace(d)).font(.caption).foregroundStyle(Calma.t3)
                }
            }
            Text(accion.summary ?? accion.capability)
                .font(.system(.headline, design: .serif))
                .foregroundStyle(Calma.ink)
                .fixedSize(horizontal: false, vertical: true)
            if let r = accion.reason, !r.isEmpty {
                Text(r).font(.subheadline).foregroundStyle(Calma.t2)
            }
            if let p = accion.payload?.resumen, !p.isEmpty {
                Text(p)
                    .font(.caption)
                    .foregroundStyle(Calma.t2)
                    .lineLimit(4)
                    .padding(8)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(Calma.fill, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
            }
            if accion.tainted == true {
                Label("Ha leído contenido de terceros: compruébalo bien antes de aprobar.", systemImage: "exclamationmark.shield")
                    .font(.footnote)
                    .foregroundStyle(Calma.warn)
            }
            HStack(spacing: 10) {
                Button { decidir(false) } label: { Text("Rechazar").frame(maxWidth: .infinity) }
                    .buttonStyle(EstiloBotonSuave(tono: .bad))
                Button { decidir(true) } label: { Text("Aprobar").frame(maxWidth: .infinity) }
                    .buttonStyle(EstiloBotonSuave(tono: .acc))
            }
            .disabled(ocupada)
            .opacity(ocupada ? 0.5 : 1)
        }
        .tarjeta()
    }
}
