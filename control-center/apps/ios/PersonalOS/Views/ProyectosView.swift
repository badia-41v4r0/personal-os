import SwiftUI
import PersonalOSKit

/// Proyectos con pantalla propia: las repos del programador, su estado y sus encargos. Solo lectura
/// (los encargos se piden desde el chat).
struct ProyectosView: View {
    @Environment(AppModel.self) private var app
    @State private var m = ProyectosModel()

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                cabecera
                if let e = m.error {
                    BannerError(mensaje: e) { Task { await m.cargar(app) } }
                }
                if m.repos.isEmpty && m.cargado && m.error == nil {
                    EstadoVacio(icono: "hammer", titulo: "No hay repos configuradas",
                                detalle: "Se configuran en programador/repos.json, en tu servidor.")
                }
                ForEach(m.repos) { r in
                    NavigationLink {
                        ProyectoDetalleView(nombre: r.nombre)
                    } label: {
                        tarjeta(r)
                    }
                    .buttonStyle(.plain)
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
        .toolbar {
            ToolbarItem(placement: .barraDerecha) {
                Button { Task { await m.cargar(app, refrescar: true) } } label: {
                    Label("Actualizar GitHub", systemImage: "arrow.clockwise")
                }
                .disabled(m.cargando)
            }
        }
        .refreshable { await m.cargar(app) }
        .overlay {
            if m.cargando && !m.cargado { ProgressView() }
        }
        .task(id: app.conectado) { await m.cargar(app) }
    }

    private var cabecera: some View {
        HStack(spacing: 12) {
            Image(systemName: "hammer")
                .font(.title2)
                .foregroundStyle(Calma.plum)
                .frame(width: 44, height: 44)
                .background(Calma.plumSoft, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                .accessibilityHidden(true)
            VStack(alignment: .leading, spacing: 2) {
                Text("Proyectos")
                    .font(.system(.title, design: .default).weight(.semibold))
                    .foregroundStyle(Calma.ink)
                    .accessibilityAddTraits(.isHeader)
                Text(m.repos.isEmpty ? "Repos del programador, su estado y los encargos."
                     : "\(m.repos.count) \(m.repos.count == 1 ? "repo" : "repos") del programador")
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
            }
            Spacer(minLength: 0)
        }
    }

    private func textoDelCommit(_ c: ProyectoCommit) -> String {
        guard let f = PODate.parse(c.date) else { return c.subject }
        return c.subject + " · " + PODate.hace(f)
    }

    private func textoDePR(_ r: ProyectoResumen) -> String {
        let base = "\(r.github.prs.count) PR"
        return r.github.prStaging != nil ? base + " (staging)" : base
    }

    private func textoDeEncargos(_ r: ProyectoResumen) -> String {
        let base = "\(r.encargos) encargos"
        return r.encargosPendientes > 0 ? base + " · \(r.encargosPendientes) en marcha" : base
    }

    private func tarjeta(_ r: ProyectoResumen) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(alignment: .firstTextBaseline, spacing: 8) {
                Image(systemName: "shippingbox").foregroundStyle(Calma.accInk).accessibilityHidden(true)
                Text(r.nombre).font(.body.weight(.semibold)).foregroundStyle(Calma.ink).lineLimit(1)
                Spacer(minLength: 8)
                if let a = r.area, !a.isEmpty {
                    Pastilla(texto: app.instancia?.areas?[a] ?? a)
                }
            }
            if let c = r.local.ultimoCommit {
                Text(textoDelCommit(c))
                    .font(.footnote).foregroundStyle(Calma.t2).lineLimit(2).multilineTextAlignment(.leading)
            } else {
                Text("Sin clonar").font(.footnote).foregroundStyle(Calma.t3)
            }
            HStack(spacing: 14) {
                Label(textoDePR(r), systemImage: "arrow.triangle.pull")
                    .foregroundStyle(r.github.prStaging != nil ? Calma.accInk : Calma.t2)
                Label("\(r.github.issues.count) issues", systemImage: "circle.dotted").foregroundStyle(Calma.t2)
            }
            .font(.caption)
            HStack(spacing: 14) {
                Text(textoDeEncargos(r))
                    .foregroundStyle(Calma.t2)
                if r.local.staging == true, let d = r.local.stagingPorDelante, d > 0 {
                    Text("staging +\(d)").foregroundStyle(Calma.warn)
                }
            }
            .font(.caption)
            if let e = r.github.error, !e.isEmpty {
                Text("GitHub: \(e)").font(.caption).foregroundStyle(Calma.bad).lineLimit(2)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta()
        .accessibilityElement(children: .combine)
    }
}
