import SwiftUI
import PersonalOSKit

/// Entrenamiento con pantalla propia: la sesión de hoy, la semana, el historial y el entreno en curso.
/// Lo complejo (progreso por ejercicio, recuperación, rutinas, coach) sigue en el panel, con enlaces directos.
struct EntrenamientoView: View {
    @Environment(AppModel.self) private var app
    @State private var enEntreno = false

    var body: some View {
        let g = app.gym
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                cabecera(g)
                if let e = g.error {
                    BannerError(mensaje: e) { Task { await g.cargar() } }
                }
                tarjetaDeHoy(g)
                if let r = g.resumen { semana(g, r) }
                historial(g)
                enElPanel(g)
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
        .refreshable { await g.cargar() }
        .overlay {
            if g.cargando && !g.cargado { ProgressView() }
        }
        .navigationDestination(isPresented: $enEntreno) { EntrenoEnCursoView() }
        .task(id: app.conectado) { await g.cargar() }
    }

    // MARK: Cabecera

    private func cabecera(_ g: GymModel) -> some View {
        let previstas = g.semanaPrevistas
        let partes = [g.resumen?.rutina?.nombre, previstas > 0 ? "\(previstas) sesiones por semana" : nil]
            .compactMap { $0 }.filter { !$0.isEmpty }
        return HStack(spacing: 12) {
            Image(systemName: "figure.strengthtraining.traditional")
                .font(.title2)
                .foregroundStyle(Calma.warn)
                .frame(width: 44, height: 44)
                .background(Calma.warnSoft, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                .accessibilityHidden(true)
            VStack(alignment: .leading, spacing: 2) {
                Text("Entrenamiento")
                    .font(.system(.title, design: .default).weight(.semibold))
                    .foregroundStyle(Calma.ink)
                    .accessibilityAddTraits(.isHeader)
                if !partes.isEmpty {
                    Text(partes.joined(separator: " · ")).font(.footnote).foregroundStyle(Calma.t2)
                }
            }
        }
    }

    // MARK: Hoy

    private func tarjetaDeHoy(_ g: GymModel) -> some View {
        VStack(alignment: .leading, spacing: 0) {
            if let curso = g.enCurso {
                HStack {
                    Text("En curso").font(.sobretitulo).textCase(.uppercase).tracking(1).foregroundStyle(Calma.warn)
                    Spacer()
                    Text("\(curso.seriesHechas) de \(curso.seriesTotales) series").font(.footnote).foregroundStyle(Calma.t2)
                }
                Text(curso.sesion ?? "Entreno libre")
                    .font(.title2.weight(.semibold)).foregroundStyle(Calma.ink).padding(.top, 6)
                Text("Empezado \(Formato.diaRelativo(curso.fecha).lowercased()). Sigue donde lo dejaste.")
                    .font(.subheadline).foregroundStyle(Calma.t2).padding(.top, 3)
                Button { enEntreno = true } label: { Text("Continuar entreno") }
                    .buttonStyle(EstiloBotonPrincipal())
                    .padding(.top, 14)
            } else if let s = g.resumen?.sesionDeHoy {
                let hechas = g.semanaHechas
                let previstas = g.semanaPrevistas
                HStack {
                    Text(etiquetaDeSesion(s)).font(.sobretitulo).textCase(.uppercase).tracking(1).foregroundStyle(Calma.t2)
                    Spacer()
                    if previstas > 0 {
                        Text("sesión \(min(hechas + 1, previstas)) de \(previstas)").font(.footnote).foregroundStyle(Calma.t2)
                    }
                }
                Text(s.nombre).font(.title2.weight(.semibold)).foregroundStyle(Calma.ink).padding(.top, 6)
                Text(resumenEjercicios(s)).font(.subheadline).foregroundStyle(Calma.t2).padding(.top, 3)
                if previstas > 0 { segmentos(hechas: hechas, total: previstas).padding(.top, 14) }
                HStack(spacing: 8) {
                    Button { g.empezar(desde: s); enEntreno = true } label: { Text(s.hecha ? "Repetir" : "Empezar") }
                        .buttonStyle(EstiloBotonPrincipal())
                        .disabled(!app.esAdmin)
                    NavigationLink { SesionPlanView(sesion: s) } label: { Text("Ver rutina").frame(maxWidth: .infinity) }
                        .buttonStyle(EstiloBotonSuave(tono: .neutro))
                }
                .padding(.top, 14)
                if !app.esAdmin {
                    Text("Tu cuenta solo puede ver el entrenamiento. Para apuntar series hace falta una cuenta de administrador.")
                        .font(.footnote).foregroundStyle(Calma.t2).padding(.top, 8)
                }
            } else if g.cargado {
                Text("Hoy").font(.sobretitulo).textCase(.uppercase).tracking(1).foregroundStyle(Calma.t2)
                Text("Sin sesión prevista").font(.title2.weight(.semibold)).foregroundStyle(Calma.ink).padding(.top, 6)
                Text("No hay una próxima sesión en la rutina. Puedes apuntar un entreno libre.")
                    .font(.subheadline).foregroundStyle(Calma.t2).padding(.top, 3)
                Button { g.empezar(desde: nil); enEntreno = true } label: { Text("Entreno libre") }
                    .buttonStyle(EstiloBotonSuave(tono: .acc))
                    .disabled(!app.esAdmin)
                    .padding(.top, 14)
            } else {
                Text("Cargando…").font(.subheadline).foregroundStyle(Calma.t2)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta()
    }

    private func etiquetaDeSesion(_ s: GymSesionPlan) -> String {
        if s.hecha { return "Hecha · \(Formato.diaRelativo(s.fecha))" }
        let dia = Formato.diaRelativo(s.fecha)
        return s.estado == "recomendacion" || s.id == nil ? "\(dia) · recomendada" : "\(dia) · planificada"
    }

    private func resumenEjercicios(_ s: GymSesionPlan) -> String {
        let l = s.lista
        guard !l.isEmpty else { return "Sin ejercicios" }
        var partes: [String] = []
        for (i, e) in l.prefix(2).enumerated() {
            partes.append(i == 0 && !e.seriesTexto.isEmpty ? "\(e.nombre) \(e.seriesTexto)" : e.nombre)
        }
        if l.count > 2 { partes.append("\(l.count - 2) más") }
        return partes.joined(separator: " · ")
    }

    private func segmentos(hechas: Int, total: Int) -> some View {
        HStack(spacing: 5) {
            ForEach(0..<max(total, 1), id: \.self) { i in
                RoundedRectangle(cornerRadius: 4, style: .continuous)
                    .fill(i < hechas ? Calma.acc : Calma.fill)
                    .frame(height: 7)
            }
        }
        .accessibilityElement(children: .ignore)
        .accessibilityLabel("\(hechas) de \(total) sesiones esta semana")
    }

    // MARK: Semana

    private func semana(_ g: GymModel, _ r: GymResumen) -> some View {
        let semanas = r.semanas ?? []
        let maximo = max(semanas.compactMap(\.volumen).max() ?? 0, 1)
        return VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .firstTextBaseline) {
                TituloSeccion(texto: "Esta semana")
                Spacer()
                if let v = r.semana?.volumen, v > 0 {
                    Text(Formato.kg(v)).font(.footnote.weight(.bold)).foregroundStyle(Calma.accInk)
                }
            }
            if !semanas.isEmpty {
                HStack(alignment: .bottom, spacing: 7) {
                    ForEach(Array(semanas.enumerated()), id: \.offset) { i, w in
                        VStack(spacing: 6) {
                            RoundedRectangle(cornerRadius: 7, style: .continuous)
                                .fill(i == semanas.count - 1 ? Calma.acc : Calma.fill)
                                .frame(height: max(8, CGFloat((w.volumen ?? 0) / maximo) * 84))
                            Text(etiquetaSemana(w.semana)).font(.caption2).foregroundStyle(Calma.t2)
                        }
                        .frame(maxWidth: .infinity)
                    }
                }
                .frame(height: 112, alignment: .bottom)
                .accessibilityElement(children: .ignore)
                .accessibilityLabel("Volumen de las últimas \(semanas.count) semanas, la actual: \(Formato.kg(semanas.last?.volumen))")
            }
            VStack(spacing: 0) {
                filaProgreso("Sesiones esta semana", valor: Double(g.semanaHechas), total: Double(max(g.semanaPrevistas, 1)),
                             texto: "\(g.semanaHechas)/\(g.semanaPrevistas)")
                if let p = r.consistencia?.porcentaje {
                    filaProgreso("Constancia, últimas 4 semanas", valor: p, total: 100, texto: "\(Int(p.rounded())) %", ultima: true)
                }
            }
            .overlay(alignment: .top) { Rectangle().fill(Calma.line).frame(height: 1) }
        }
    }

    private func filaProgreso(_ titulo: String, valor: Double, total: Double, texto: String, ultima: Bool = false) -> some View {
        HStack(spacing: 12) {
            Text(titulo).font(.subheadline.weight(.medium)).foregroundStyle(Calma.ink).frame(maxWidth: .infinity, alignment: .leading)
            Capsule().fill(Calma.fill).frame(width: 92, height: 6)
                .overlay(alignment: .leading) {
                    Capsule().fill(Calma.acc).frame(width: 92 * CGFloat(min(max(valor / total, 0), 1)), height: 6)
                }
            Text(texto).font(.footnote).foregroundStyle(Calma.t2).frame(minWidth: 40, alignment: .trailing)
        }
        .frame(minHeight: 52)
        .overlay(alignment: .bottom) { if !ultima { Rectangle().fill(Calma.line).frame(height: 1) } }
        .accessibilityElement(children: .combine)
    }

    private func etiquetaSemana(_ clave: String) -> String {
        guard let d = PODate.dia(clave) else { return "" }
        return "S\(Calendar(identifier: .iso8601).component(.weekOfYear, from: d))"
    }

    // MARK: Historial

    private func historial(_ g: GymModel) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            TituloSeccion(texto: "Historial reciente")
            if g.entrenos.isEmpty && g.cargado {
                Text("Todavía no hay entrenos registrados.").font(.subheadline).foregroundStyle(Calma.t2).padding(.vertical, 8)
            }
            ForEach(g.entrenos.prefix(8)) { e in
                NavigationLink { EntrenoDetalleView(id: e.id, titulo: e.nombre) } label: { filaEntreno(e) }
                    .buttonStyle(.plain)
            }
            enlace(titulo: "Ver todo el historial", icono: "clock.arrow.circlepath", ruta: "/entrenamiento/?tab=history", titulo2: "Historial")
        }
    }

    private func filaEntreno(_ e: GymEntrenoResumen) -> some View {
        let detalle = [Formato.fechaConDia(e.fecha), e.series.map { "\($0) series" }, e.volumen.map { Formato.kg($0) }]
            .compactMap { $0 }.joined(separator: " · ")
        return HStack(spacing: 12) {
            VStack(alignment: .leading, spacing: 2) {
                Text(e.nombre).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                Text(detalle).font(.footnote).foregroundStyle(Calma.t2)
            }
            Spacer(minLength: 0)
            Image(systemName: "chevron.right").font(.footnote).foregroundStyle(Calma.t3)
        }
        .frame(minHeight: 52)
        .contentShape(Rectangle())
        .overlay(alignment: .bottom) { Rectangle().fill(Calma.line).frame(height: 1) }
        .accessibilityElement(children: .combine)
    }

    // MARK: Lo que sigue en el panel

    private func enElPanel(_ g: GymModel) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            TituloSeccion(texto: "En el panel")
            enlace(titulo: "Progreso por ejercicio", icono: "chart.line.uptrend.xyaxis", ruta: "/entrenamiento/?tab=progress", titulo2: "Progreso")
            enlace(titulo: "Recuperación", icono: "bed.double", ruta: "/entrenamiento/?tab=recovery", titulo2: "Recuperación")
            enlace(titulo: "Rutinas", icono: "list.bullet.rectangle", ruta: "/entrenamiento/?tab=routines", titulo2: "Rutinas")
            let pendientes = g.resumen?.decisionesPendientes ?? 0
            enlace(titulo: pendientes > 0 ? "Coach · \(pendientes) por revisar" : "Coach", icono: "sparkles",
                   ruta: "/entrenamiento/?tab=coach", titulo2: "Coach")
            enlace(titulo: "Ver todo en el panel", icono: "safari", ruta: "/entrenamiento/", titulo2: "Entrenamiento")
        }
    }

    private func enlace(titulo: String, icono: String, ruta: String, titulo2: String) -> some View {
        NavigationLink { PanelWebView(ruta: ruta, titulo: titulo2) } label: {
            HStack(spacing: 12) {
                Image(systemName: icono).foregroundStyle(Calma.accInk).frame(width: 24)
                Text(titulo).font(.body).foregroundStyle(Calma.ink)
                Spacer(minLength: 0)
                Image(systemName: "chevron.right").font(.footnote).foregroundStyle(Calma.t3)
            }
            .frame(minHeight: 48)
            .contentShape(Rectangle())
            .overlay(alignment: .bottom) { Rectangle().fill(Calma.line).frame(height: 1) }
        }
        .buttonStyle(.plain)
    }
}

// MARK: - La sesión que toca, con todo el detalle

struct SesionPlanView: View {
    @Environment(AppModel.self) private var app
    let sesion: GymSesionPlan
    @State private var enEntreno = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                VStack(alignment: .leading, spacing: 4) {
                    Text(sesion.nombre).font(.title2.weight(.semibold)).foregroundStyle(Calma.ink)
                        .accessibilityAddTraits(.isHeader)
                    let partes = [Formato.diaRelativo(sesion.fecha), sesion.duracionEstimadaMin.map { "unos \(Int($0)) min" }]
                        .compactMap { $0 }.joined(separator: " · ")
                    Text(partes).font(.footnote).foregroundStyle(Calma.t2)
                    if let o = sesion.objetivo, !o.isEmpty { Text(o).font(.subheadline).foregroundStyle(Calma.t2).padding(.top, 4) }
                }
                ForEach(Array(sesion.lista.enumerated()), id: \.offset) { i, e in tarjetaEjercicio(i + 1, e) }
                if let j = sesion.justificacion, !j.isEmpty {
                    Text(j).font(.footnote).foregroundStyle(Calma.t2)
                }
                Button { app.gym.empezar(desde: sesion); enEntreno = true } label: { Text("Empezar") }
                    .buttonStyle(EstiloBotonPrincipal())
                    .disabled(!app.esAdmin || app.gym.enCurso != nil)
                if app.gym.enCurso != nil {
                    Text("Ya tienes un entreno en curso: termínalo o descártalo antes de empezar otro.")
                        .font(.footnote).foregroundStyle(Calma.t2)
                }
                NavigationLink { PanelWebView(ruta: "/entrenamiento/?tab=training", titulo: "Entreno de hoy") } label: {
                    Label("Ver y modificar en el panel", systemImage: "safari").frame(maxWidth: .infinity, minHeight: 44)
                }
                .buttonStyle(EstiloBotonSuave(tono: .neutro))
            }
            .padding(.horizontal, 20)
            .padding(.vertical, 12)
            .frame(maxWidth: 720, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .fondoCalma()
        .navigationTitle("Rutina de hoy")
        .tituloEnLinea()
        .navigationDestination(isPresented: $enEntreno) { EntrenoEnCursoView() }
    }

    private func tarjetaEjercicio(_ n: Int, _ e: GymEjercicioPlan) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack(alignment: .firstTextBaseline) {
                Text("\(n). \(e.nombre)").font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                Spacer(minLength: 8)
                if e.opcional == true { Pastilla(texto: "Opcional") }
                if let a = e.objetivo?.accion, let t = textoAccion(a) { Pastilla(texto: t, tono: tonoAccion(a)) }
            }
            let linea = lineaDeEjercicio(e)
            if !linea.isEmpty { Text(linea).font(.subheadline.monospacedDigit()).foregroundStyle(Calma.ink) }
            if let m = e.objetivo?.motivo, !m.isEmpty { Text(m).font(.footnote).foregroundStyle(Calma.t2) }
            if let p = e.objetivo?.precaucion, !p.isEmpty {
                Label(p, systemImage: "exclamationmark.triangle").font(.footnote).foregroundStyle(Calma.warn)
            }
            if let u = e.ultimo?.series, !u.isEmpty {
                Text("Último: " + u.joined(separator: ", ")).font(.caption).foregroundStyle(Calma.t2)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta()
    }

    private func lineaDeEjercicio(_ e: GymEjercicioPlan) -> String {
        var partes: [String] = []
        if !e.seriesTexto.isEmpty { partes.append(e.seriesTexto) }
        if let top = e.objetivo?.top { partes.append("top " + GymModel.textoObjetivo(top)) }
        if e.descansoSegundos > 0 { partes.append("descanso " + Formato.reloj(e.descansoSegundos)) }
        return partes.joined(separator: " · ")
    }

    private func textoAccion(_ a: String) -> String? {
        switch a {
        case "subir_peso": return "Subir peso"
        case "mas_reps": return "+1 rep"
        case "mantener": return "Consolidar"
        case "bajar_peso": return "Bajar peso"
        case "precaucion": return "Precaución"
        case "lastre": return "Lastre"
        default: return nil
        }
    }

    private func tonoAccion(_ a: String) -> Tono {
        switch a {
        case "subir_peso", "lastre", "mas_reps": return .acc
        case "bajar_peso", "precaucion": return .warn
        default: return .neutro
        }
    }
}

// MARK: - Un entreno ya hecho

struct EntrenoDetalleView: View {
    @Environment(AppModel.self) private var app
    let id: String
    let titulo: String
    @State private var detalle: GymEntrenoDetalle?
    @State private var error: String?
    @State private var cargando = true

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                if let error { BannerError(mensaje: error) { Task { await cargar() } } }
                if let d = detalle { contenido(d) } else if cargando { ProgressView().frame(maxWidth: .infinity, minHeight: 160) }
                NavigationLink {
                    PanelWebView(ruta: "/entrenamiento/?tab=history&w=\(id)", titulo: titulo)
                } label: {
                    Label("Ver en el panel (comparar, plan previsto)", systemImage: "safari").frame(maxWidth: .infinity, minHeight: 44)
                }
                .buttonStyle(EstiloBotonSuave(tono: .neutro))
            }
            .padding(.horizontal, 20)
            .padding(.vertical, 12)
            .frame(maxWidth: 720, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .fondoCalma()
        .navigationTitle(titulo)
        .tituloEnLinea()
        .task { await cargar() }
        .refreshable { await cargar() }
    }

    private func cargar() async {
        guard let c = app.client else { return }
        cargando = true
        defer { cargando = false }
        do {
            detalle = try await c.gymEntreno(id)
            error = nil
        } catch {
            if let m = app.mensaje(error) { self.error = m }
        }
    }

    @ViewBuilder
    private func contenido(_ d: GymEntrenoDetalle) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            Text(d.nombre).font(.title2.weight(.semibold)).foregroundStyle(Calma.ink).accessibilityAddTraits(.isHeader)
            let partes = [Formato.fechaConDia(d.fecha), d.series.map { "\($0) series" }, d.volumen.map { Formato.kg($0) },
                          Formato.duracion(d.duracionMin)]
                .compactMap { $0 }.joined(separator: " · ")
            Text(partes).font(.footnote).foregroundStyle(Calma.t2)
            if let c = d.comparacion, c.estado == "asociada", let p = c.cumplimiento {
                Pastilla(texto: "Cumplimiento \(Int(p.rounded())) %", tono: p >= 80 ? .acc : .warn)
            }
        }
        if let records = d.records, !records.isEmpty {
            VStack(alignment: .leading, spacing: 4) {
                ForEach(Array(records.enumerated()), id: \.offset) { _, r in
                    Label([r.nombre, r.detalle].compactMap { $0 }.joined(separator: ": "), systemImage: "trophy")
                        .font(.subheadline).foregroundStyle(Calma.accInk)
                }
            }
        }
        ForEach(Array((d.ejercicios ?? []).enumerated()), id: \.offset) { _, e in
            VStack(alignment: .leading, spacing: 8) {
                Text(e.nombre).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                ForEach(Array((e.series ?? []).enumerated()), id: \.offset) { j, s in
                    HStack(spacing: 8) {
                        Text("\(j + 1)").font(.callout.monospacedDigit()).foregroundStyle(Calma.t2).frame(width: 22, alignment: .leading)
                        Text(Formato.serie(peso: s.peso, reps: s.reps)).font(.body.monospacedDigit()).foregroundStyle(Calma.ink)
                        if s.calentamiento == true { Pastilla(texto: "Calentamiento") }
                        if s.fallo == true { Pastilla(texto: "Fallo", tono: .warn) }
                        if s.drop == true { Pastilla(texto: "Drop", tono: .info) }
                        if let r = s.rpe { Text("RPE \(Formato.numero(r))").font(.caption).foregroundStyle(Calma.t2) }
                        Spacer(minLength: 0)
                    }
                    .accessibilityElement(children: .combine)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .tarjeta()
        }
    }
}
