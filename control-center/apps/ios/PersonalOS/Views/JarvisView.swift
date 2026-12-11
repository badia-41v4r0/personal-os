import SwiftUI
import PersonalOSKit

/// El chat único con Jarvis: él orquesta y encarga trabajo a los asistentes de cada apartado.
struct JarvisView: View {
    @Environment(AppModel.self) private var app
    @State private var texto = ""
    @State private var verHistorial = false
    @State private var encargoAbierto: Encargo?
    @FocusState private var escribiendo: Bool

    var body: some View {
        let chat = app.chat
        NavigationStack {
            VStack(spacing: 0) {
                transcripcion(chat)
                Divider().overlay(Calma.line)
                composer(chat)
            }
            .fondoCalma()
            .navigationTitle(app.nombreAsistente)
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .barraIzquierda) {
                    Button { verHistorial = true } label: { Label("Conversaciones", systemImage: "clock.arrow.circlepath") }
                }
                ToolbarItem(placement: .barraDerecha) {
                    Button { chat.nueva() } label: { Label("Nueva conversación", systemImage: "square.and.pencil") }
                        .disabled(chat.conversacionId == nil && chat.items.isEmpty)
                }
            }
            .sheet(isPresented: $verHistorial) { HistorialView(cerrar: { verHistorial = false }) }
            .sheet(item: $encargoAbierto) { e in EncargoDetalleView(encargo: e) }
            .task { await chat.iniciar() }
            .onChange(of: app.enfocarChat) { _, _ in escribiendo = true }
        }
    }

    // MARK: Conversación

    private func transcripcion(_ chat: ChatModel) -> some View {
        ScrollViewReader { proxy in
            ScrollView {
                LazyVStack(alignment: .leading, spacing: 14) {
                    if chat.items.isEmpty && !chat.ocupada && !chat.cargando {
                        EstadoVacio(icono: "sparkles", titulo: "¿En qué te ayudo?",
                                    detalle: "Pídeme algo o menciona a un asistente con @ para que se encargue de su apartado.")
                            .padding(.top, 60)
                    }
                    ForEach(chat.items) { item in
                        Burbuja(item: item).id(item.id)
                    }
                    if !chat.encargos.isEmpty {
                        EncargosBloque(encargos: chat.encargos) { encargoAbierto = $0 }
                    }
                    if chat.ocupada { EnVivo(herramientas: chat.herramientasEnVivo, texto: chat.textoEnVivo) }
                    if chat.cargando { ProgressView().frame(maxWidth: .infinity) }
                    Color.clear.frame(height: 1).id("fin")
                }
                .padding(16)
            }
            .cierraTecladoAlDeslizar()
            .defaultScrollAnchor(.bottom)
            .onChange(of: chat.items.count) { _, _ in alFinal(proxy) }
            .onChange(of: chat.textoEnVivo) { _, _ in alFinal(proxy, animado: false) }
            .onChange(of: chat.herramientasEnVivo.count) { _, _ in alFinal(proxy) }
        }
    }

    private func alFinal(_ proxy: ScrollViewProxy, animado: Bool = true) {
        if animado {
            withAnimation { proxy.scrollTo("fin", anchor: .bottom) }
        } else {
            proxy.scrollTo("fin", anchor: .bottom)
        }
    }

    // MARK: Composer

    private func composer(_ chat: ChatModel) -> some View {
        VStack(spacing: 8) {
            if let error = chat.error { BannerError(mensaje: error) }
            let sugerencias = chat.sugerencias(para: texto)
            if !sugerencias.isEmpty {
                ScrollView(.horizontal, showsIndicators: false) {
                    HStack(spacing: 8) {
                        ForEach(sugerencias) { s in
                            Button {
                                texto = ChatModel.insertarMencion(s.clave, en: texto)
                            } label: {
                                Text("@\(s.clave)")
                                    .font(.subheadline.weight(.semibold))
                                    .padding(.horizontal, 12)
                                    .frame(minHeight: 36)
                                    .background(Calma.accSoft, in: Capsule())
                                    .foregroundStyle(Calma.accInk)
                            }
                            .accessibilityLabel("Mencionar a \(s.nombre)")
                        }
                    }
                }
            }
            HStack(alignment: .bottom, spacing: 8) {
                Menu {
                    Button {
                        texto += (texto.isEmpty || texto.hasSuffix(" ") || texto.hasSuffix("\n") ? "" : " ") + "@"
                        escribiendo = true
                    } label: {
                        Label("Mencionar a un asistente (@)", systemImage: "at")
                    }
                    if !chat.subagentes.isEmpty {
                        Section("Encargar a") {
                            ForEach(chat.subagentes) { s in
                                Button(s.nombre) { texto = ChatModel.insertarMencion(s.clave, en: texto); escribiendo = true }
                            }
                        }
                    }
                } label: {
                    Image(systemName: "plus")
                        .font(.body.weight(.semibold))
                        .frame(width: 44, height: 44)
                        .background(Calma.fill, in: Circle())
                        .foregroundStyle(Calma.ink)
                }
                .accessibilityLabel("Más opciones")

                TextField("Escribe a \(app.nombreAsistente)…", text: $texto, axis: .vertical)
                    .lineLimit(1...5)
                    .focused($escribiendo)
                    .onSubmit { if puedeEnviar && !chat.ocupada { enviar(chat) } }
                    .padding(.horizontal, 14)
                    .padding(.vertical, 11)
                    .background(Calma.surface, in: RoundedRectangle(cornerRadius: 22, style: .continuous))
                    .overlay(RoundedRectangle(cornerRadius: 22, style: .continuous).stroke(Calma.line2, lineWidth: 1))

                if chat.ocupada {
                    Button { Task { await chat.interrumpir() } } label: {
                        Image(systemName: "stop.fill")
                            .frame(width: 44, height: 44)
                            .background(Calma.bad, in: Circle())
                            .foregroundStyle(Color.white)
                    }
                    .accessibilityLabel("Interrumpir")
                } else {
                    Button { enviar(chat) } label: {
                        Image(systemName: "arrow.up")
                            .font(.body.weight(.bold))
                            .frame(width: 44, height: 44)
                            .background(puedeEnviar ? Calma.acc : Calma.line2, in: Circle())
                            .foregroundStyle(Color.white)
                    }
                    .disabled(!puedeEnviar)
                    .accessibilityLabel("Enviar")
                }
            }
        }
        .padding(12)
        .background(Calma.bg)
    }

    private var puedeEnviar: Bool { !texto.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }

    private func enviar(_ chat: ChatModel) {
        let t = texto
        texto = ""
        Task { await chat.enviar(t) }
    }
}

// MARK: - Piezas

private struct Burbuja: View {
    let item: ChatItem

    var body: some View {
        switch item.tipo {
        case .usuario:
            Text(item.texto)
                .font(.body)
                .foregroundStyle(Calma.ink)
                .padding(.horizontal, 14)
                .padding(.vertical, 10)
                .background(Calma.accSoft, in: RoundedRectangle(cornerRadius: Calma.rMd, style: .continuous))
                .frame(maxWidth: .infinity, alignment: .trailing)
                .padding(.leading, 40)
                .accessibilityLabel("Tú: \(item.texto)")
        case .asistente:
            Text(markdown(item.texto))
                .font(.body)
                .foregroundStyle(Calma.ink)
                .textSelection(.enabled)
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(.trailing, 24)
        case .herramientas(let pasos):
            DisclosureGroup {
                VStack(alignment: .leading, spacing: 4) {
                    ForEach(Array(pasos.enumerated()), id: \.offset) { _, p in
                        Text(p).font(.caption.monospaced()).foregroundStyle(Calma.t2).lineLimit(2)
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(.top, 4)
            } label: {
                Label(pasos.count == 1 ? "Ha mirado 1 cosa" : "Ha mirado \(pasos.count) cosas", systemImage: "eye")
                    .font(.footnote.weight(.semibold))
                    .foregroundStyle(Calma.t2)
            }
            .tint(Calma.t2)
        case .resultadosEncargo:
            DisclosureGroup {
                Text(markdown(item.texto))
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .padding(.top, 4)
            } label: {
                Label("Resultados de los encargos", systemImage: "checklist")
                    .font(.footnote.weight(.semibold))
                    .foregroundStyle(Calma.plum)
            }
            .tint(Calma.plum)
            .padding(12)
            .background(Calma.plumSoft, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
        }
    }
}

private struct EnVivo: View {
    let herramientas: [String]
    let texto: String

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            ForEach(Array(herramientas.suffix(3).enumerated()), id: \.offset) { _, h in
                Label(h, systemImage: "gearshape")
                    .font(.caption.monospaced())
                    .foregroundStyle(Calma.t2)
                    .lineLimit(1)
            }
            if texto.isEmpty {
                HStack(spacing: 8) {
                    ProgressView()
                    Text("Pensando…").font(.subheadline).foregroundStyle(Calma.t2)
                }
            } else {
                Text(markdown(texto)).font(.body).foregroundStyle(Calma.ink)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .accessibilityElement(children: .combine)
        .accessibilityLabel(texto.isEmpty ? "Jarvis está pensando" : "Jarvis está respondiendo")
    }
}

private struct EncargosBloque: View {
    let encargos: [Encargo]
    let abrir: (Encargo) -> Void

    private func tono(_ e: Encargo) -> Tono {
        switch e.estado {
        case "hecha": return .acc
        case "fallida": return .bad
        case "interrumpida": return .neutro
        default: return .warn
        }
    }

    private func texto(_ e: Encargo) -> String {
        switch e.estado {
        case "en_cola": return "En cola"
        case "trabajando": return "Trabajando"
        case "hecha": return "Hecho"
        case "fallida": return "Fallido"
        case "interrumpida": return "Interrumpido"
        default: return e.estado
        }
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("Encargos").font(.footnote.weight(.bold)).textCase(.uppercase).foregroundStyle(Calma.t2)
            ForEach(encargos) { e in
                Button { abrir(e) } label: {
                    HStack(spacing: 10) {
                        VStack(alignment: .leading, spacing: 2) {
                            Text(e.asistente.capitalized).font(.subheadline.weight(.semibold)).foregroundStyle(Calma.ink)
                            Text(e.tarea ?? "").font(.footnote).foregroundStyle(Calma.t2).lineLimit(2).multilineTextAlignment(.leading)
                        }
                        Spacer(minLength: 6)
                        if e.enCurso { ProgressView() }
                        Pastilla(texto: texto(e), tono: tono(e))
                    }
                    .frame(minHeight: 44)
                }
                .buttonStyle(.plain)
                .accessibilityElement(children: .combine)
                .accessibilityHint("Ver el encargo")
                if e.id != encargos.last?.id { Divider().overlay(Calma.line) }
            }
        }
        .tarjeta()
    }
}

private struct HistorialView: View {
    @Environment(AppModel.self) private var app
    let cerrar: () -> Void

    var body: some View {
        NavigationStack {
            List {
                if app.chat.historial.isEmpty {
                    Text("Todavía no hay conversaciones.").foregroundStyle(Calma.t2)
                }
                ForEach(app.chat.historial) { c in
                    Button {
                        Task { await app.chat.abrir(c.id) }
                        cerrar()
                    } label: {
                        VStack(alignment: .leading, spacing: 2) {
                            Text(c.titulo ?? "Conversación").font(.body).foregroundStyle(Calma.ink).lineLimit(2)
                            if let d = PODate.parse(c.actividad) {
                                Text(PODate.hace(d)).font(.caption).foregroundStyle(Calma.t2)
                            }
                        }
                        .frame(minHeight: 44, alignment: .leading)
                    }
                    .listRowBackground(Calma.surface)
                }
            }
            .scrollContentBackground(.hidden)
            .fondoCalma()
            .navigationTitle("Conversaciones")
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .barraDerecha) { Button("Cerrar", action: cerrar) }
            }
            .task { await app.chat.cargarHistorial() }
        }
        .hojaMediaOGrande()
        .tamanoDeHoja()
    }
}

private struct EncargoDetalleView: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    let encargo: Encargo
    @State private var detalle: EncargoDetalle?
    @State private var error: String?

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 14) {
                    if let tarea = (detalle?.encargo.tarea ?? encargo.tarea) {
                        Text("Tarea").font(.footnote.weight(.bold)).textCase(.uppercase).foregroundStyle(Calma.t2)
                        Text(tarea).font(.body).foregroundStyle(Calma.ink)
                    }
                    if let r = (detalle?.encargo.resultado ?? encargo.resultado), !r.isEmpty {
                        Text("Resultado").font(.footnote.weight(.bold)).textCase(.uppercase).foregroundStyle(Calma.t2)
                        Text(markdown(r)).font(.body).foregroundStyle(Calma.ink).textSelection(.enabled)
                    }
                    if let msgs = detalle?.mensajes, !msgs.isEmpty {
                        Text("Lo que hizo").font(.footnote.weight(.bold)).textCase(.uppercase).foregroundStyle(Calma.t2)
                        ForEach(msgs) { m in
                            Text(markdown(m.texto))
                                .font(m.rol == "tool" ? Font.caption.monospaced() : Font.subheadline)
                                .foregroundStyle(m.rol == "tool" ? Calma.t2 : Calma.ink)
                                .frame(maxWidth: .infinity, alignment: .leading)
                        }
                    }
                    if let error { BannerError(mensaje: error) }
                }
                .padding(16)
            }
            .fondoCalma()
            .navigationTitle(encargo.asistente.capitalized)
            .tituloEnLinea()
            .toolbar { ToolbarItem(placement: .barraDerecha) { Button("Cerrar") { dismiss() } } }
            .task { await cargar() }
        }
        .hojaMediaOGrande()
        .tamanoDeHoja()
    }

    private func cargar() async {
        guard let c = app.client, let cid = app.chat.conversacionId else { return }
        do {
            detalle = try await c.encargo(conversacion: cid, encargo: encargo.id)
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }
}
