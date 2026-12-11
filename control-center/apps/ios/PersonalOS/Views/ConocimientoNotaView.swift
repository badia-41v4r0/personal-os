import SwiftUI
import PersonalOSKit

/// Destino de un `[[enlace]]` ya resuelto.
struct ConocimientoRuta: Hashable, Identifiable {
    let ruta: String
    var id: String { ruta }
}

/// Una nota de la vault: se lee con su formato, se ve quién enlaza a ella y, con cuenta de administrador, se edita.
struct ConocimientoNotaView: View {
    @Environment(AppModel.self) private var app
    let ruta: String
    @State private var m = ConocimientoNotaModel()
    @State private var destino: ConocimientoRuta?

    private var titulo: String {
        let nombre = ruta.split(separator: "/").last.map(String.init) ?? ruta
        return nombre.hasSuffix(".md") ? String(nombre.dropLast(3)) : nombre
    }

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                if let e = m.error {
                    BannerError(mensaje: e) { Task { await m.cargar(app, ruta) } }
                }
                if let a = m.archivo {
                    contenido(a)
                }
            }
            .padding(.horizontal, 20)
            .padding(.top, 8)
            .padding(.bottom, 32)
            .frame(maxWidth: 720, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .fondoCalma()
        .navigationTitle(titulo)
        .tituloEnLinea()
        .toolbar {
            ToolbarItemGroup(placement: .barraDerecha) {
                if let a = m.archivo, a.editable {
                    if m.editando {
                        Button("Cancelar") { m.cancelarEdicion() }
                        Button("Guardar") { Task { await m.guardar(app) } }
                            .disabled(m.guardando || !m.hayCambios || !app.esAdmin)
                    } else {
                        Button { m.editando = true } label: { Label("Editar", systemImage: "pencil") }
                            .disabled(!app.esAdmin)
                    }
                }
            }
        }
        .navigationDestination(item: $destino) { d in
            ConocimientoNotaView(ruta: d.ruta)
        }
        .refreshable { if !m.editando { await m.cargar(app, ruta) } }
        .overlay {
            if m.cargando && m.archivo == nil { ProgressView() }
        }
        .task(id: ruta) { await m.cargar(app, ruta) }
    }

    @ViewBuilder
    private func contenido(_ a: ConocimientoArchivo) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(a.path).font(.caption.monospaced()).foregroundStyle(Calma.t3).lineLimit(2)
            if let t = a.mtime {
                Text("Modificada \(PODate.hace(Date(timeIntervalSince1970: t)))").font(.caption).foregroundStyle(Calma.t3)
            }
        }
        if !a.editable {
            Label("Solo lectura", systemImage: "lock").font(.footnote.weight(.semibold)).foregroundStyle(Calma.t2)
        } else if !app.esAdmin {
            Label("Para editar notas hace falta una cuenta de administrador.", systemImage: "lock")
                .font(.footnote).foregroundStyle(Calma.t2)
        }
        if let n = a.note, !n.isEmpty {
            Label(n, systemImage: a.editable ? "exclamationmark.triangle" : "info.circle")
                .font(.footnote)
                .foregroundStyle(a.editable ? Calma.warn : Calma.t2)
        }
        if let c = m.conflicto {
            VStack(alignment: .leading, spacing: 8) {
                BannerError(mensaje: c)
                Button("Recargar (perderás tus cambios)") { Task { await m.cargar(app, ruta) } }
                    .buttonStyle(EstiloBotonSuave(tono: .bad))
            }
        }
        if m.editando {
            TextEditor(text: Bindable(m).borrador)
                .font(.system(.footnote, design: .monospaced))
                .scrollContentBackground(.hidden)
                .autocorrectionDisabled()
                .frame(minHeight: 360)
                .padding(8)
                .background(Calma.fill, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
                .accessibilityLabel("Contenido de la nota")
        } else {
            lectura(a)
        }
        enlazan
    }

    @ViewBuilder
    private func lectura(_ a: ConocimientoArchivo) -> some View {
        let partes = ConocimientoTexto.separarCabecera(a.content)
        if !partes.meta.isEmpty {
            VStack(alignment: .leading, spacing: 4) {
                ForEach(Array(partes.meta.enumerated()), id: \.offset) { _, par in
                    HStack(alignment: .firstTextBaseline, spacing: 8) {
                        Text(par.0).font(.caption).foregroundStyle(Calma.t2)
                        Text(par.1).font(.caption).foregroundStyle(Calma.ink)
                        Spacer(minLength: 0)
                    }
                }
            }
            .padding(12)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(Calma.fill, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
        }
        if a.path.hasSuffix(".md") {
            ConocimientoMarkdownVista(texto: partes.cuerpo)
            let destinos = ConocimientoTexto.enlaces(partes.cuerpo)
            if !destinos.isEmpty {
                VStack(alignment: .leading, spacing: 8) {
                    TituloSeccion(texto: "Enlaces de la nota")
                    if let aviso = m.avisoDeEnlace {
                        Text(aviso).font(.footnote).foregroundStyle(Calma.bad)
                    }
                    ForEach(destinos, id: \.self) { d in
                        Button {
                            Task {
                                if let r = await m.resolver(app, nombre: d, desde: a.path) { destino = ConocimientoRuta(ruta: r) }
                            }
                        } label: {
                            Label(d, systemImage: "link")
                                .font(.subheadline)
                                .foregroundStyle(Calma.accInk)
                                .frame(maxWidth: .infinity, minHeight: 40, alignment: .leading)
                        }
                        .buttonStyle(.plain)
                    }
                }
            }
        } else {
            Text(a.content)
                .font(.system(.footnote, design: .monospaced))
                .foregroundStyle(Calma.ink)
                .textSelection(.enabled)
                .padding(12)
                .frame(maxWidth: .infinity, alignment: .leading)
                .background(Calma.fill, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
        }
    }

    @ViewBuilder
    private var enlazan: some View {
        if m.archivo != nil && !m.editando {
            VStack(alignment: .leading, spacing: 8) {
                TituloSeccion(texto: "Enlazan aquí")
                if let e = m.errorDeEnlaces {
                    Text(e).font(.footnote).foregroundStyle(Calma.bad)
                } else if m.enlazan.isEmpty {
                    Text("Ninguna nota").font(.footnote).foregroundStyle(Calma.t2)
                }
                ForEach(m.enlazan) { r in
                    NavigationLink {
                        ConocimientoNotaView(ruta: r.path)
                    } label: {
                        HStack {
                            Text(r.name).font(.subheadline).foregroundStyle(Calma.ink).lineLimit(1)
                            Spacer(minLength: 8)
                            Image(systemName: "chevron.right").font(.footnote).foregroundStyle(Calma.t3)
                        }
                        .frame(minHeight: 40)
                        .contentShape(Rectangle())
                    }
                    .buttonStyle(.plain)
                }
            }
        }
    }
}

// MARK: - Markdown sencillo

private struct ConocimientoBloque: Identifiable {
    enum Tipo { case titulo(Int), parrafo, vineta(Int), tarea(Bool), cita, codigo, regla }
    let id: Int
    let tipo: Tipo
    let texto: String
}

private enum ConocimientoMarkdownLector {
    static func bloques(_ fuente: String) -> [ConocimientoBloque] {
        var salida: [ConocimientoBloque] = []
        var parrafo: [String] = []
        var codigo: [String]?

        func agregar(_ tipo: ConocimientoBloque.Tipo, _ texto: String) {
            salida.append(ConocimientoBloque(id: salida.count, tipo: tipo, texto: texto))
        }
        func cerrarParrafo() {
            if !parrafo.isEmpty {
                agregar(.parrafo, parrafo.joined(separator: "\n"))
                parrafo = []
            }
        }

        let sinEnlaces = ConocimientoTexto.sinWikilinks(fuente)
        for linea in sinEnlaces.components(separatedBy: "\n") {
            let t = linea.trimmingCharacters(in: .whitespaces)
            if t.hasPrefix("```") {
                if let c = codigo {
                    agregar(.codigo, c.joined(separator: "\n"))
                    codigo = nil
                } else {
                    cerrarParrafo()
                    codigo = []
                }
                continue
            }
            if codigo != nil {
                codigo?.append(linea)
                continue
            }
            if t.isEmpty { cerrarParrafo(); continue }
            if t.hasPrefix("#") {
                let nivel = t.prefix(while: { $0 == "#" }).count
                let resto = t.dropFirst(nivel)
                if nivel <= 6, resto.first == " " {
                    cerrarParrafo()
                    agregar(.titulo(nivel), resto.trimmingCharacters(in: .whitespaces))
                    continue
                }
            }
            if t == "---" || t == "***" { cerrarParrafo(); agregar(.regla, ""); continue }
            if t.hasPrefix("- [ ] ") || t.hasPrefix("* [ ] ") {
                cerrarParrafo(); agregar(.tarea(false), String(t.dropFirst(6))); continue
            }
            if t.hasPrefix("- [x] ") || t.hasPrefix("- [X] ") || t.hasPrefix("* [x] ") {
                cerrarParrafo(); agregar(.tarea(true), String(t.dropFirst(6))); continue
            }
            if t.hasPrefix("- ") || t.hasPrefix("* ") || t.hasPrefix("+ ") {
                let sangria = linea.prefix(while: { $0 == " " || $0 == "\t" }).count / 2
                cerrarParrafo(); agregar(.vineta(min(sangria, 3)), String(t.dropFirst(2))); continue
            }
            if t.hasPrefix(">") {
                cerrarParrafo(); agregar(.cita, t.dropFirst().trimmingCharacters(in: .whitespaces)); continue
            }
            parrafo.append(t)
        }
        cerrarParrafo()
        if let c = codigo { agregar(.codigo, c.joined(separator: "\n")) }
        return salida
    }
}

/// Pinta el Markdown de una nota: títulos, listas, tareas, citas, código y texto con negritas y enlaces.
private struct ConocimientoMarkdownVista: View {
    let texto: String

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            ForEach(ConocimientoMarkdownLector.bloques(texto)) { b in
                bloque(b)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .textSelection(.enabled)
    }

    @ViewBuilder
    private func bloque(_ b: ConocimientoBloque) -> some View {
        switch b.tipo {
        case .titulo(let n):
            Text(markdown(b.texto))
                .font(n == 1 ? .title2.weight(.semibold) : (n == 2 ? .title3.weight(.semibold) : .headline))
                .foregroundStyle(Calma.ink)
                .padding(.top, n <= 2 ? 6 : 2)
                .accessibilityAddTraits(.isHeader)
        case .parrafo:
            Text(markdown(b.texto)).font(.body).foregroundStyle(Calma.ink)
        case .vineta(let nivel):
            HStack(alignment: .firstTextBaseline, spacing: 8) {
                Text("•").foregroundStyle(Calma.t2)
                Text(markdown(b.texto)).font(.body).foregroundStyle(Calma.ink)
            }
            .padding(.leading, CGFloat(nivel) * 16)
        case .tarea(let hecha):
            HStack(alignment: .firstTextBaseline, spacing: 8) {
                Image(systemName: hecha ? "checkmark.square.fill" : "square").foregroundStyle(hecha ? Calma.acc : Calma.t3)
                Text(markdown(b.texto)).font(.body).strikethrough(hecha).foregroundStyle(hecha ? Calma.t2 : Calma.ink)
            }
        case .cita:
            Text(markdown(b.texto))
                .font(.body.italic())
                .foregroundStyle(Calma.t2)
                .padding(.leading, 12)
                .overlay(alignment: .leading) { Rectangle().fill(Calma.line2).frame(width: 3) }
        case .codigo:
            ScrollView(.horizontal, showsIndicators: false) {
                Text(b.texto).font(.system(.footnote, design: .monospaced)).foregroundStyle(Calma.ink)
            }
            .padding(10)
            .background(Calma.fill, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
        case .regla:
            Divider()
        }
    }
}
