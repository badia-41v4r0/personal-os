import SwiftUI
import PersonalOSKit

/// Una repo del programador: ramas con sus commits, encargos, pull requests e issues.
struct ProyectoDetalleView: View {
    @Environment(AppModel.self) private var app
    let nombre: String
    @State private var m = ProyectoDetalleModel()

    /// Las issues que piden una decisión van primero.
    private func esDecision(_ i: ProyectoEnlace) -> Bool { (i.etiquetas ?? []).contains("decision") }

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                Text(nombre)
                    .font(.system(.title, design: .default).weight(.semibold))
                    .foregroundStyle(Calma.ink)
                    .accessibilityAddTraits(.isHeader)
                if let e = m.error {
                    BannerError(mensaje: e) { Task { await m.cargar(app, nombre) } }
                }
                if let d = m.detalle {
                    resumen(d)
                    estado(d)
                    ForEach(d.ramas, id: \.self) { rama in
                        commits(rama, d.commits[rama] ?? [])
                    }
                    if !d.local.clonada {
                        EstadoVacio(icono: "externaldrive.badge.questionmark", titulo: "La repo no está clonada",
                                    detalle: "No hay copia en repos/ del servidor.")
                    }
                    encargos(d)
                    enlaces("Pull requests", d.github.prs, vacio: "Ningún pull request abierto.", error: d.github.error)
                    enlaces("Issues", d.github.issues.sorted { esDecision($0) && !esDecision($1) },
                            vacio: "Ninguna issue abierta.", error: nil)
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
        .toolbar {
            ToolbarItem(placement: .barraDerecha) {
                if let d = m.detalle, let o = d.owner, !o.isEmpty,
                   let url = URL(string: "https://github.com/\(o)/\(d.nombre)") {
                    Link(destination: url) { Label("GitHub", systemImage: "arrow.up.right.square") }
                }
            }
        }
        .refreshable { await m.cargar(app, nombre) }
        .overlay {
            if m.cargando && m.detalle == nil { ProgressView() }
        }
        .task(id: nombre) { await m.cargar(app, nombre) }
    }

    // MARK: Secciones

    private func resumen(_ d: ProyectoDetalle) -> some View {
        let area = d.area.map { app.instancia?.areas?[$0] ?? $0 }
        var partes: [String] = []
        if let a = area, !a.isEmpty { partes.append(a) }
        if let mo = d.modelo, !mo.isEmpty {
            partes.append("programador con \(mo)" + (d.minutos.map { ", \($0) min" } ?? "") + (d.conSubagentes ? ", con subagentes" : ""))
        }
        return Text(partes.joined(separator: " · "))
            .font(.footnote)
            .foregroundStyle(Calma.t2)
    }

    private func estado(_ d: ProyectoDetalle) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            TituloSeccion(texto: "Estado")
            VStack(alignment: .leading, spacing: 8) {
                fila("Rama principal", d.local.principal ?? "—")
                fila("staging", d.local.staging == true ? "\(d.local.stagingPorDelante ?? 0) commits por delante" : "no existe aún")
                if let s = d.github.prStaging, let url = URL(string: s), esWeb(url) {
                    Link(destination: url) {
                        Label("PR de staging pendiente de revisar", systemImage: "arrow.triangle.pull")
                            .font(.subheadline)
                            .foregroundStyle(Calma.accInk)
                            .frame(minHeight: 40, alignment: .leading)
                    }
                }
                Text("Datos de repos/ (el espacio de trabajo del programador) y de GitHub (se actualizan cada 10 min).")
                    .font(.caption)
                    .foregroundStyle(Calma.t3)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .tarjeta()
        }
    }

    private func fila(_ k: String, _ v: String) -> some View {
        HStack {
            Text(k).font(.subheadline).foregroundStyle(Calma.t2)
            Spacer(minLength: 8)
            Text(v).font(.subheadline).foregroundStyle(Calma.ink).multilineTextAlignment(.trailing)
        }
    }

    private func commits(_ rama: String, _ lista: [ProyectoCommit]) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            TituloSeccion(texto: rama)
            VStack(spacing: 0) {
                if lista.isEmpty {
                    Text("Sin commits").font(.footnote).foregroundStyle(Calma.t2).frame(maxWidth: .infinity, alignment: .leading)
                }
                ForEach(lista) { c in
                    HStack(alignment: .firstTextBaseline, spacing: 10) {
                        Text(c.hash).font(.caption.monospaced()).foregroundStyle(Calma.t3)
                        Text(c.subject).font(.subheadline).foregroundStyle(Calma.ink).lineLimit(2).multilineTextAlignment(.leading)
                        Spacer(minLength: 6)
                        if let f = PODate.parse(c.date) {
                            Text(PODate.hace(f)).font(.caption).foregroundStyle(Calma.t3).lineLimit(1)
                        }
                    }
                    .padding(.vertical, 8)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    if c.id != lista.last?.id { Divider() }
                }
            }
            .tarjeta()
        }
    }

    private func encargos(_ d: ProyectoDetalle) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            TituloSeccion(texto: "Encargos del programador")
            VStack(spacing: 0) {
                if d.encargos.isEmpty {
                    Text("Ninguno todavía. Se los pides a \(app.nombreAsistente) desde el chat.")
                        .font(.footnote).foregroundStyle(Calma.t2).frame(maxWidth: .infinity, alignment: .leading)
                }
                ForEach(d.encargos) { e in
                    NavigationLink {
                        ConocimientoNotaView(ruta: e.path)
                    } label: {
                        VStack(alignment: .leading, spacing: 4) {
                            HStack(alignment: .firstTextBaseline, spacing: 8) {
                                Text(e.titulo).font(.subheadline.weight(.semibold)).foregroundStyle(Calma.ink)
                                    .lineLimit(2).multilineTextAlignment(.leading)
                                Spacer(minLength: 6)
                                Pastilla(texto: e.etiquetaDeEstado, tono: e.estado == "hechos" ? .acc : (e.estado == "en-curso" ? .warn : .neutro))
                            }
                            let sub = [e.tipo, e.mtime.map { PODate.hace(Date(timeIntervalSince1970: $0)) }]
                                .compactMap { $0 }.joined(separator: " · ")
                            if !sub.isEmpty { Text(sub).font(.caption).foregroundStyle(Calma.t2) }
                            if let r = e.resultado, !r.isEmpty {
                                Text(r).font(.caption).foregroundStyle(Calma.t2).lineLimit(3).multilineTextAlignment(.leading)
                            }
                        }
                        .padding(.vertical, 8)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .contentShape(Rectangle())
                    }
                    .buttonStyle(.plain)
                    if e.id != d.encargos.last?.id { Divider() }
                }
            }
            .tarjeta()
        }
    }

    private func enlaces(_ titulo: String, _ lista: [ProyectoEnlace], vacio: String, error: String?) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            TituloSeccion(texto: "\(titulo) · \(lista.count)")
            VStack(alignment: .leading, spacing: 0) {
                if let e = error, !e.isEmpty {
                    Text("GitHub: \(e)").font(.footnote).foregroundStyle(Calma.bad)
                        .frame(maxWidth: .infinity, alignment: .leading).padding(.vertical, 6)
                } else if lista.isEmpty {
                    Text(vacio).font(.footnote).foregroundStyle(Calma.t2).frame(maxWidth: .infinity, alignment: .leading)
                }
                ForEach(lista) { x in
                    filaEnlace(x)
                    if x.id != lista.last?.id { Divider() }
                }
            }
            .tarjeta()
        }
    }

    @ViewBuilder
    private func filaEnlace(_ x: ProyectoEnlace) -> some View {
        let contenido = HStack(alignment: .firstTextBaseline, spacing: 8) {
            Text("#\(x.numero)").font(.caption.monospaced()).foregroundStyle(Calma.t3)
            Text(x.titulo).font(.subheadline).foregroundStyle(Calma.ink).multilineTextAlignment(.leading)
            Spacer(minLength: 6)
            ForEach(x.etiquetas ?? [], id: \.self) { l in
                Pastilla(texto: l, tono: l == "decision" ? .warn : .neutro)
            }
        }
        .padding(.vertical, 8)
        .frame(maxWidth: .infinity, alignment: .leading)
        if let url = URL(string: x.url), esWeb(url) {
            Link(destination: url) { contenido }
        } else {
            contenido
        }
    }

    private func esWeb(_ url: URL) -> Bool { url.scheme == "https" || url.scheme == "http" }
}
