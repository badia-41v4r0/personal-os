import SwiftUI
import PersonalOSKit

enum EduPestana: String, CaseIterable, Identifiable {
    case hoy, asignaturas, plan, repaso
    var id: String { rawValue }
    var titulo: String {
        switch self {
        case .hoy: return "Hoy"
        case .asignaturas: return "Asignaturas"
        case .plan: return "Plan"
        case .repaso: return "Repaso"
        }
    }
}

/// Educación con pantalla propia: hoy, asignaturas, plan por semanas y repaso espaciado.
/// Lo pesado (cruces con ofertas y salud, archivos de la uni, simulacros y gestión de tarjetas) sigue en el panel.
struct EducacionView: View {
    @Environment(AppModel.self) private var app
    @State private var m = EducacionModel()
    @State private var pestana: EduPestana = .hoy

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                cabecera
                Picker("Sección", selection: $pestana) {
                    ForEach(EduPestana.allCases) { Text($0.titulo).tag($0) }
                }
                .pickerStyle(.segmented)
                if let e = m.error {
                    BannerError(mensaje: e) { Task { await m.cargar() } }
                }
                if !app.esAdmin {
                    Label("Tu cuenta solo puede ver Educación. Para marcar o cambiar cosas hace falta una cuenta de administrador.",
                          systemImage: "lock")
                        .font(.footnote)
                        .foregroundStyle(Calma.t2)
                }
                switch pestana {
                case .hoy: EduHoyPestana(m: m)
                case .asignaturas: EduAsignaturasPestana(m: m)
                case .plan: EduPlanPestana(m: m)
                case .repaso: EduRepasoPestana(m: m)
                }
                enElPanel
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
            Image(systemName: "graduationcap")
                .font(.title2)
                .foregroundStyle(Calma.info)
                .frame(width: 44, height: 44)
                .background(Calma.infoSoft, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                .accessibilityHidden(true)
            VStack(alignment: .leading, spacing: 2) {
                Text("Educación")
                    .font(.system(.title, design: .default).weight(.semibold))
                    .foregroundStyle(Calma.ink)
                    .accessibilityAddTraits(.isHeader)
                Text("Tu plan, tus entregas y el repaso. Marcar aquí cuenta igual que en el Panel de Obsidian.")
                    .font(.footnote).foregroundStyle(Calma.t2)
            }
        }
    }

    private var enElPanel: some View {
        VStack(alignment: .leading, spacing: 0) {
            TituloSeccion(texto: "En el panel")
            enlace("Cruces: ofertas, energía y coste", "/educacion/?tab=cruces", "Cruces", "chart.xyaxis.line")
            enlace("Archivos de la uni", "/educacion/?tab=archivos", "Archivos", "folder")
            enlace("Simulacros y gestión de tarjetas", "/educacion/?tab=repaso", "Repaso", "rectangle.stack")
        }
    }

    private func enlace(_ texto: String, _ ruta: String, _ titulo: String, _ icono: String) -> some View {
        NavigationLink {
            PanelWebView(ruta: ruta, titulo: titulo)
        } label: {
            HStack {
                Label(texto, systemImage: icono).foregroundStyle(Calma.accInk)
                Spacer()
                Image(systemName: "chevron.right").font(.footnote).foregroundStyle(Calma.t3)
            }
            .frame(minHeight: 44)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
    }
}

// MARK: - Piezas compartidas

/// Una fila con casilla: bloque, objetivo, entrega o tarea.
struct EduFilaMarca: View {
    let texto: String
    let hecho: Bool
    var detalle: String?
    var aviso: String?
    var habilitado = true
    let alternar: () -> Void

    var body: some View {
        Button(action: alternar) {
            HStack(alignment: .top, spacing: 12) {
                Image(systemName: hecho ? "checkmark.circle.fill" : "circle")
                    .font(.title3)
                    .foregroundStyle(hecho ? Calma.acc : Calma.t3)
                    .frame(width: 28, height: 28)
                Text(texto)
                    .font(.body)
                    .strikethrough(hecho)
                    .foregroundStyle(hecho ? Calma.t2 : Calma.ink)
                    .multilineTextAlignment(.leading)
                    .frame(maxWidth: .infinity, alignment: .leading)
                if detalle != nil || aviso != nil {
                    VStack(alignment: .trailing, spacing: 4) {
                        if let d = detalle { Text(d).font(.caption).foregroundStyle(Calma.t2) }
                        if let a = aviso { Pastilla(texto: a, tono: .bad) }
                    }
                }
            }
            .frame(minHeight: 44, alignment: .top)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .disabled(!habilitado)
        .accessibilityAddTraits(hecho ? .isSelected : [])
    }
}

/// El código de una asignatura en una pastilla.
struct EduCodigo: View {
    let codigo: String?
    var body: some View {
        if let c = codigo, !c.isEmpty { Pastilla(texto: c, tono: .info) }
    }
}

func eduCuentaAtras(_ dias: Int?) -> String {
    guard let d = dias else { return "" }
    if d < 0 { return "hace \(-d) d" }
    if d == 0 { return "hoy" }
    if d == 1 { return "mañana" }
    return "en \(d) d"
}

/// «Asignatura: PEC 1» → «PEC 1».
func eduSinAsignatura(_ texto: String) -> String {
    guard let i = texto.firstIndex(of: ":") else { return texto }
    let resto = texto[texto.index(after: i)...].trimmingCharacters(in: .whitespaces)
    return resto.isEmpty ? texto : resto
}

// MARK: - Hoy

private struct EduEstadoEntrega: Identifiable {
    let clave: String
    let titulo: String
    var id: String { clave }
    static let todos = [
        EduEstadoEntrega(clave: "sin_empezar", titulo: "Sin empezar"),
        EduEstadoEntrega(clave: "en_curso", titulo: "En curso"),
        EduEstadoEntrega(clave: "revisando", titulo: "Revisando"),
        EduEstadoEntrega(clave: "entregada", titulo: "Entregada"),
    ]
    static func titulo(_ clave: String?) -> String {
        todos.first { $0.clave == clave }?.titulo ?? "Sin empezar"
    }
}

private struct EduHoyPestana: View {
    @Environment(AppModel.self) private var app
    let m: EducacionModel
    @State private var confirmarReprogramar = false

    var body: some View {
        VStack(alignment: .leading, spacing: 22) {
            if let c = m.cronometro { EduCronometroTarjeta(m: m, c: c) }
            if !m.cambiosCanvas.isEmpty { canvas }
            if let r = m.resumen { comoVas(r) }
            planDeHoy
            entregas
            objetivos
            tareas
            acciones
        }
    }

    private var admin: Bool { app.esAdmin && !m.ocupado }

    // Cómo vas

    private func comoVas(_ r: EduResumen) -> some View {
        let p = r.progreso
        let margen = p?.margen ?? 0
        let fin = Formato.fechaCorta(p?.fin)
        let texto: String
        switch p?.estado ?? "" {
        case "no_cabe": texto = "Faltan \(-margen) bloques de hueco: el plan no cabe hasta el \(fin)."
        case "justo": texto = "Te sobran solo \(margen) bloques hasta el \(fin)."
        default: texto = "Te sobran \(margen) bloques hasta el \(fin)."
        }
        return VStack(alignment: .leading, spacing: 12) {
            Text("Cómo vas").font(.sobretitulo).textCase(.uppercase).tracking(1).foregroundStyle(Calma.t2)
            HStack(alignment: .top) {
                cifra("\(p?.hechos ?? 0)/\(p?.planificadosHastaHoy ?? 0)", "hechos hasta hoy")
                cifra("\(p?.restantes ?? 0)", "por hacer · caben \(p?.capacidad ?? 0)")
                cifra(margen > 0 ? "+\(margen)" : "\(margen)", "margen")
            }
            ProgressView(value: Double(min(p?.hechos ?? 0, max(p?.planificadosHastaHoy ?? 0, 1))),
                         total: Double(max(p?.planificadosHastaHoy ?? 0, 1)))
                .tint(Calma.acc)
                .accessibilityLabel("Bloques hechos frente a planificados")
            if p != nil {
                Text(texto)
                    .font(.footnote)
                    .foregroundStyle(p?.estado == "no_cabe" ? Calma.bad : Calma.t2)
            }
            if let a = p?.avisos, a > 0 {
                Text("El planificador no encuentra hueco antes del límite para \(a) tareas. «Reprogramar desde hoy» las recoloca y te lo detalla.")
                    .font(.footnote).foregroundStyle(Calma.t2)
            }
            if let t = r.tiempo, let sesiones = t.sesiones, sesiones > 0, let media = t.mediaMin, let plan = t.planMin {
                Text("Tus \(sesiones) sesiones cronometradas (30 días) duran de media \(Int(media.rounded())) min frente a los \(plan) que supone el plan.")
                    .font(.footnote).foregroundStyle(Calma.t2)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta()
    }

    private func cifra(_ valor: String, _ pie: String) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(valor).font(.cifra(.title2)).foregroundStyle(Calma.ink)
            Text(pie).font(.caption).foregroundStyle(Calma.t2)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .accessibilityElement(children: .combine)
    }

    // Canvas

    private var canvas: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("Canvas ha cambiado").font(.sobretitulo).textCase(.uppercase).tracking(1).foregroundStyle(Calma.warn)
            ForEach(m.cambiosCanvas.prefix(8)) { x in
                Text(textoCambio(x)).font(.subheadline).foregroundStyle(Calma.ink)
            }
            Text("Sale del calendario de Canvas en Google. Compruébalo en el aula antes de mover nada.")
                .font(.footnote).foregroundStyle(Calma.t2)
            Button("Marcar vistos") { Task { await m.canvasVistos() } }
                .buttonStyle(EstiloBotonSuave(tono: .warn))
                .disabled(!admin)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta(Calma.warnSoft)
    }

    private func textoCambio(_ x: EduCambioCanvas) -> String {
        let antes = Formato.fechaCorta(String((x.antes ?? "").prefix(10)))
        let ahora = Formato.fechaCorta(String((x.ahora ?? "").prefix(10)))
        switch x.tipo {
        case "nuevo": return "Nuevo: \(x.titulo) (\(ahora))"
        case "movido": return "\(x.titulo): \(antes) → \(ahora)"
        default: return "Retirado: \(x.titulo) (\(antes))"
        }
    }

    // Plan de hoy

    private var planDeHoy: some View {
        VStack(alignment: .leading, spacing: 4) {
            TituloSeccion(texto: "Plan de hoy")
            let bloques = m.hoy?.bloquesHoy ?? []
            if bloques.isEmpty && m.cargado {
                Text("Nada planificado hoy.").font(.subheadline).foregroundStyle(Calma.t2).frame(minHeight: 44, alignment: .leading)
            }
            ForEach(bloques) { b in
                HStack(spacing: 4) {
                    EduFilaMarca(texto: b.texto, hecho: b.hecho ?? false, habilitado: admin) {
                        Task { await m.marcar(clave: b.clave, hecho: !(b.hecho ?? false)) }
                    }
                    if m.cronometro == nil && !(b.hecho ?? false) {
                        Button { Task { await m.iniciarCronometro(etiqueta: b.texto) } } label: {
                            Image(systemName: "play.circle")
                                .font(.title3)
                                .foregroundStyle(Calma.accInk)
                                .frame(width: 44, height: 44)
                                .contentShape(Rectangle())
                        }
                        .buttonStyle(.plain)
                        .disabled(!admin)
                        .accessibilityLabel("Empezar el cronómetro de «\(b.texto)»")
                    }
                }
            }
        }
    }

    // Entregas

    private var entregas: some View {
        VStack(alignment: .leading, spacing: 4) {
            TituloSeccion(texto: "Entregas")
            let atrasadas = m.entregasAtrasadas
            ForEach(atrasadas) { x in
                EduFilaMarca(texto: x.texto, hecho: false,
                             detalle: [Formato.fechaCorta(x.fecha), x.hora].compactMap { $0 }.filter { !$0.isEmpty }.joined(separator: " "),
                             aviso: "Sin marcar", habilitado: admin) {
                    Task { await m.marcar(clave: x.clave, hecho: true) }
                }
            }
            let proximas = m.entregasProximas
            if proximas.isEmpty && atrasadas.isEmpty && m.cargado {
                Text("Sin entregas en los próximos 14 días.").font(.subheadline).foregroundStyle(Calma.t2).frame(minHeight: 44, alignment: .leading)
            }
            ForEach(proximas) { x in
                HStack(alignment: .top, spacing: 8) {
                    VStack(alignment: .leading, spacing: 3) {
                        HStack(spacing: 6) {
                            EduCodigo(codigo: x.asig)
                            Text(eduSinAsignatura(x.texto)).font(.body).foregroundStyle(Calma.ink)
                        }
                        let cuando = [Formato.fechaCorta(x.fecha), x.hora, eduCuentaAtras(x.dias)]
                            .compactMap { $0 }.filter { !$0.isEmpty }.joined(separator: " · ")
                        Text(cuando).font(.caption).foregroundStyle((x.dias ?? 9) <= 2 ? Calma.bad : Calma.t2)
                    }
                    .frame(maxWidth: .infinity, alignment: .leading)
                    estadoMenu(x)
                }
                .frame(minHeight: 44)
            }
        }
    }

    private func estadoMenu(_ x: EduEntrega) -> some View {
        Menu {
            ForEach(EduEstadoEntrega.todos) { e in
                Button {
                    Task { await m.cambiarEstado(x, estado: e.clave) }
                } label: {
                    if e.clave == (x.estado ?? "sin_empezar") {
                        Label(e.titulo, systemImage: "checkmark")
                    } else {
                        Text(e.titulo)
                    }
                }
            }
        } label: {
            Text(EduEstadoEntrega.titulo(x.estado))
                .font(.caption.weight(.semibold))
                .foregroundStyle(Calma.t2)
                .padding(.horizontal, 10)
                .frame(minHeight: 36)
                .background(Calma.fill, in: Capsule())
        }
        .disabled(!admin)
        .accessibilityLabel("Estado de \(x.texto): \(EduEstadoEntrega.titulo(x.estado))")
    }

    // Objetivos y tareas

    private var objetivos: some View {
        VStack(alignment: .leading, spacing: 4) {
            TituloSeccion(texto: "Objetivos de la semana")
            let lista = m.hoy?.objetivosSemana ?? []
            if lista.isEmpty && m.cargado {
                Text("Sin objetivos esta semana.").font(.subheadline).foregroundStyle(Calma.t2).frame(minHeight: 44, alignment: .leading)
            }
            ForEach(lista) { o in
                EduFilaMarca(texto: o.texto, hecho: o.hecho ?? false, habilitado: admin) {
                    Task { await m.marcar(clave: o.clave, hecho: !(o.hecho ?? false)) }
                }
            }
        }
    }

    private var tareas: some View {
        VStack(alignment: .leading, spacing: 4) {
            TituloSeccion(texto: "Tareas de la uni")
            let lista = m.hoy?.tareas ?? []
            if lista.isEmpty && m.cargado {
                Text("Ninguna pendiente.").font(.subheadline).foregroundStyle(Calma.t2).frame(minHeight: 44, alignment: .leading)
            }
            ForEach(lista) { t in
                EduFilaMarca(texto: t.texto, hecho: false,
                             detalle: (t.fecha != nil && !(t.atrasada ?? false)) ? Formato.fechaCorta(t.fecha) : nil,
                             aviso: (t.atrasada ?? false) ? "Atrasada" : nil, habilitado: admin) {
                    Task { await m.marcarTarea(texto: t.texto) }
                }
            }
        }
    }

    // Acciones

    private var acciones: some View {
        VStack(alignment: .leading, spacing: 8) {
            Button { confirmarReprogramar = true } label: { Label("Reprogramar desde hoy", systemImage: "wand.and.stars") }
                .buttonStyle(EstiloBotonSuave(tono: .neutro))
                .disabled(!admin)
            if let a = m.aviso {
                Text(a).font(.footnote).foregroundStyle(Calma.t2)
            }
        }
        .confirmationDialog("¿Recalcular el plan desde hoy?", isPresented: $confirmarReprogramar, titleVisibility: .visible) {
            Button("Sí, recalcular") { Task { await m.reprogramar() } }
            Button("Cancelar", role: .cancel) {}
        } message: {
            Text("Reescribe el «Plan diario» de las notas semanales con lo que has marcado.")
        }
    }
}

private struct EduCronometroTarjeta: View {
    @Environment(AppModel.self) private var app
    let m: EducacionModel
    let c: EduTemporizador

    private func segundos(_ ahora: Date) -> Int {
        if let d = PODate.parse(c.desde) { return max(0, Int(ahora.timeIntervalSince(d))) }
        return c.segundos ?? 0
    }

    private func reloj(_ s: Int) -> String {
        String(format: "%ld:%02ld:%02ld", s / 3600, (s % 3600) / 60, s % 60)
    }

    var body: some View {
        HStack(spacing: 14) {
            TimelineView(.periodic(from: Date(), by: 1)) { ctx in
                Text(reloj(segundos(ctx.date)))
                    .font(.cifra(.title2))
                    .foregroundStyle(Calma.ink)
            }
            VStack(alignment: .leading, spacing: 2) {
                if let a = c.asignatura, !a.isEmpty { Text(a).font(.caption.weight(.bold)).foregroundStyle(Calma.info) }
                let etiqueta = c.label ?? ""
                Text(etiqueta.isEmpty ? "Sesión de estudio" : etiqueta).font(.subheadline).foregroundStyle(Calma.ink)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            Button("Terminar") { Task { await m.pararCronometro() } }
                .buttonStyle(EstiloBotonSuave(tono: .acc))
                .disabled(!app.esAdmin || m.ocupado)
        }
        .tarjeta(Calma.accSoft)
    }
}

// MARK: - Asignaturas

private struct EduAsignaturasPestana: View {
    let m: EducacionModel

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            if m.asignaturas.isEmpty && m.cargado {
                EstadoVacio(icono: "books.vertical", titulo: "Sin asignaturas",
                            detalle: "Cuando el plan tenga asignaturas, aparecerán aquí.")
            }
            ForEach(m.asignaturas) { a in ficha(a) }
        }
    }

    private func color(_ semaforo: String?) -> Color {
        switch semaforo {
        case "rojo": return Calma.bad
        case "ambar": return Calma.warn
        default: return Calma.acc
        }
    }

    private func nombreSemaforo(_ semaforo: String?) -> String {
        switch semaforo {
        case "rojo": return "Atención"
        case "ambar": return "Entrega cerca"
        default: return "Al día"
        }
    }

    private func ficha(_ a: EduAsignatura) -> some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .firstTextBaseline, spacing: 8) {
                Pastilla(texto: a.codigo, tono: .info)
                Text(a.nombre).font(.headline).foregroundStyle(Calma.ink)
                Spacer(minLength: 4)
                HStack(spacing: 5) {
                    Circle().fill(color(a.semaforo)).frame(width: 8, height: 8)
                    Text(nombreSemaforo(a.semaforo)).font(.caption).foregroundStyle(Calma.t2)
                }
                .accessibilityElement(children: .combine)
            }
            if let f = a.formula, !f.isEmpty {
                let minimos = (a.minimos ?? "")
                Text(f + (minimos.isEmpty || minimos == "—" ? "" : " · mínimos: \(minimos)"))
                    .font(.footnote).foregroundStyle(Calma.t2)
            }
            HStack(alignment: .top) {
                dato((a.notaActual ?? "").isEmpty ? "—" : (a.notaActual ?? ""), "nota actual")
                dato("\(a.pendientes ?? 0)", (a.atrasadas ?? 0) > 0 ? "\(a.atrasadas ?? 0) sin marcar" : "entregas")
                dato("\(a.tarjetasHoy ?? 0)", "repaso hoy")
            }
            if let e = a.estado, !e.isEmpty { Text(e).font(.subheadline).foregroundStyle(Calma.ink) }
            if let s = a.siguiente {
                let cuando = [Formato.fechaCorta(s.fecha), s.hora, eduCuentaAtras(s.dias)]
                    .compactMap { $0 }.filter { !$0.isEmpty }.joined(separator: " · ")
                VStack(alignment: .leading, spacing: 2) {
                    Text("Siguiente").font(.caption.weight(.bold)).textCase(.uppercase).foregroundStyle(Calma.t2)
                    Text(eduSinAsignatura(s.texto)).font(.subheadline).foregroundStyle(Calma.ink)
                    Text(cuando).font(.caption).foregroundStyle((s.dias ?? 9) <= 3 ? Calma.bad : Calma.t2)
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(12)
                .background(Calma.fill, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
            }
            VStack(alignment: .leading, spacing: 4) {
                HStack {
                    Text("Bloques hechos").font(.caption).foregroundStyle(Calma.t2)
                    Spacer()
                    Text("\(a.bloquesHechos ?? 0)/\(a.bloquesPasados ?? 0) · quedan \(a.bloquesFuturos ?? 0)")
                        .font(.caption).foregroundStyle(Calma.t2)
                }
                ProgressView(value: Double(min(a.bloquesHechos ?? 0, max(a.bloquesPasados ?? 0, 1))),
                             total: Double(max(a.bloquesPasados ?? 0, 1)))
                    .tint(Calma.acc)
                    .accessibilityLabel("Bloques de \(a.nombre)")
            }
            NavigationLink {
                PanelWebView(ruta: "/educacion/?tab=archivos&ruta=\(a.codigo.addingPercentEncoding(withAllowedCharacters: .urlQueryAllowed) ?? a.codigo)",
                             titulo: "Archivos de \(a.codigo)")
            } label: {
                Label("Archivos de \(a.codigo)", systemImage: "folder").foregroundStyle(Calma.accInk).frame(minHeight: 44)
            }
            .buttonStyle(.plain)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta()
    }

    private func dato(_ valor: String, _ pie: String) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(valor).font(.cifra(.title3)).foregroundStyle(Calma.ink)
            Text(pie).font(.caption).foregroundStyle(Calma.t2)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .accessibilityElement(children: .combine)
    }
}
