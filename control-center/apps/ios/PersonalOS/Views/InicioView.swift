import SwiftUI
import PersonalOSKit

/// «La portada»: lo importante del día en una página, con el estilo de periódico del diseño aprobado.
struct InicioView: View {
    @Environment(AppModel.self) private var app

    var body: some View {
        let modelo = app.inicio
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 20) {
                    Cabecera()
                    if let error = modelo.error {
                        BannerError(mensaje: error) { Task { await modelo.cargar() } }
                    }
                    if let h = modelo.home {
                        Portada(home: h)
                    } else if modelo.cargando {
                        ProgressView("Preparando tu portada…")
                            .frame(maxWidth: .infinity, minHeight: 200)
                    }
                }
                .padding(.horizontal, 20)
                .padding(.bottom, 32)
            }
            .refreshable {
                await modelo.cargar()
                await app.refrescarContadores()
            }
            .fondoCalma(Calma.paper)
            .sinBarraSuperior()
            .task(id: app.conectado) { await modelo.cargar() }
        }
    }
}

// MARK: - Cabecera

private struct Cabecera: View {
    @Environment(AppModel.self) private var app

    private var fecha: String {
        let f = DateFormatter()
        f.locale = Locale(identifier: "es_ES")
        f.dateFormat = "EEE d MMM"
        return f.string(from: Date()).uppercased()
    }

    private var edicion: String {
        let h = Calendar.current.component(.hour, from: Date())
        let n = h < 15 ? "Edición de la mañana" : h < 20 ? "Edición de la tarde" : "Edición de la noche"
        let f = DateFormatter()
        f.dateFormat = "H:mm"
        return "\(n) · \(f.string(from: Date()))"
    }

    private var inicial: String {
        String(app.nombreUsuario.prefix(1)).uppercased()
    }

    var body: some View {
        VStack(spacing: 6) {
            HStack {
                Text(fecha)
                    .font(.caption.weight(.semibold))
                    .foregroundStyle(Calma.t2)
                    .frame(maxWidth: .infinity, alignment: .leading)
                Text(app.nombreAsistente)
                    .font(.system(.largeTitle, design: .serif).weight(.bold).italic())
                    .foregroundStyle(Calma.ink)
                    .minimumScaleFactor(0.6)
                    .lineLimit(1)
                    .accessibilityAddTraits(.isHeader)
                Text(inicial)
                    .font(.footnote.weight(.bold))
                    .foregroundStyle(Calma.paper)
                    .frame(width: 34, height: 34)
                    .background(Calma.ink, in: Circle())
                    .frame(maxWidth: .infinity, alignment: .trailing)
                    .accessibilityHidden(true)
            }
            Rectangle().fill(Calma.ink).frame(height: 2)
            Text(edicion)
                .font(.caption)
                .foregroundStyle(Calma.t2)
                .frame(maxWidth: .infinity, alignment: .leading)
            Rectangle().fill(Calma.line2).frame(height: 1)
        }
        .padding(.top, 8)
    }
}

// MARK: - Portada

private struct Portada: View {
    @Environment(AppModel.self) private var app
    let home: HomeResponse

    private func cuando(_ dias: Int) -> String {
        dias <= 0 ? "hoy" : dias == 1 ? "mañana" : "en \(dias) días"
    }

    private var titular: (String, String?) {
        let foco = home.foco ?? []
        let principal: String
        switch foco.count {
        case 0: principal = "Hoy no tienes nada urgente"
        case 1: principal = "Hoy toca \(foco[0])"
        default: principal = "Hoy toca \(foco[0]) y \(foco[1])"
        }
        if let p = home.estudios?.proxima, let texto = p["texto"]?.stringValue, let f = p["fecha"]?.stringValue,
           let d = PODate.dia(f) {
            let dias = Calendar.current.dateComponents([.day], from: Calendar.current.startOfDay(for: Date()),
                                                       to: Calendar.current.startOfDay(for: d)).day ?? 99
            if dias >= 0 && dias <= 7 { return (principal, "· \(texto) \(cuando(dias))") }
        }
        return (principal, nil)
    }

    private var bajada: String {
        if let i = home.insights?.first, let t = i.texto, !t.isEmpty { return "\(i.titulo). \(t)" }
        let n = home.tareas?.pendientes ?? 0
        let a = home.tareas?.atrasadas ?? 0
        if n == 0 { return "Sin tareas pendientes." }
        return "Tienes \(n) \(n == 1 ? "tarea pendiente" : "tareas pendientes")" + (a > 0 ? ", \(a) atrasada\(a == 1 ? "" : "s")." : ".")
    }

    private var cifras: [(String, String)] {
        var out: [(String, String)] = []
        if let g = home.gym, let s = g.sesiones, let p = g.planificadas, p > 0 { out.append(("\(s)/\(p)", "entrenos esta semana")) }
        if let a = home.finanzas?.ahorro?.doubleValue { out.append(("\(Int(a.rounded())) €", "ahorrados este mes")) }
        if let e = home.estudios?.entregasSemana { out.append(("\(e)", e == 1 ? "entrega esta semana" : "entregas esta semana")) }
        if let o = home.carrera?.ofertasNuevas, o > 0 { out.append(("\(o)", o == 1 ? "oferta nueva" : "ofertas nuevas")) }
        if out.count < 2, let t = home.tareas?.pendientes { out.append(("\(t)", "tareas pendientes")) }
        return Array(out.prefix(4))
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 20) {
            VStack(alignment: .leading, spacing: 10) {
                Text("PORTADA")
                    .font(.sobretitulo)
                    .tracking(1.5)
                    .foregroundStyle(Calma.red)
                let (principal, acento) = titular
                (Text(principal) + Text(acento.map { " " + $0 } ?? "").italic().foregroundColor(Calma.red))
                    .font(.titular(.largeTitle))
                    .foregroundStyle(Calma.ink)
                    .fixedSize(horizontal: false, vertical: true)
                    .accessibilityAddTraits(.isHeader)
                Text(bajada)
                    .font(.system(.title3, design: .serif).italic())
                    .foregroundStyle(Calma.t2)
                    .fixedSize(horizontal: false, vertical: true)
                Text("Por \(app.nombreAsistente)")
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
            }

            if !cifras.isEmpty {
                VStack(spacing: 0) {
                    Rectangle().fill(Calma.ink).frame(height: 1)
                    LazyVGrid(columns: [GridItem(.adaptive(minimum: 76), spacing: 8, alignment: .top)], alignment: .leading, spacing: 12) {
                        ForEach(Array(cifras.enumerated()), id: \.offset) { _, c in
                            VStack(alignment: .leading, spacing: 2) {
                                Text(c.0).font(.cifra(.title)).foregroundStyle(Calma.ink)
                                Text(c.1).font(.caption2).foregroundStyle(Calma.t2)
                            }
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .accessibilityElement(children: .combine)
                        }
                    }
                    .padding(.vertical, 12)
                    Rectangle().fill(Calma.line2).frame(height: 1)
                }
            }

            if app.porDecidir > 0 { CartasPendientes(n: app.porDecidir) }

            Programacion(items: home.agenda ?? [], error: home.agendaError)

            if let insights = home.insights, !insights.isEmpty {
                VStack(alignment: .leading, spacing: 10) {
                    TituloSeccion(texto: "Lo que merece una mirada")
                    ForEach(insights.prefix(5)) { InsightTarjeta(insight: $0) }
                }
            }

            if let t = home.tareas, (t.pendientes ?? 0) > 0 {
                Button {
                    app.tab = .agenda
                } label: {
                    HStack {
                        VStack(alignment: .leading, spacing: 2) {
                            Text("\(t.pendientes ?? 0) \(t.pendientes == 1 ? "tarea pendiente" : "tareas pendientes")")
                                .font(.headline).foregroundStyle(Calma.ink)
                            if (t.atrasadas ?? 0) > 0 {
                                Text("\(t.atrasadas ?? 0) atrasadas").font(.subheadline).foregroundStyle(Calma.bad)
                            }
                        }
                        Spacer()
                        Image(systemName: "chevron.right").foregroundStyle(Calma.t3)
                    }
                    .tarjeta()
                }
                .buttonStyle(.plain)
            }
        }
    }
}

private struct CartasPendientes: View {
    @Environment(AppModel.self) private var app
    let n: Int

    var body: some View {
        HStack(spacing: 12) {
            VStack(alignment: .leading, spacing: 2) {
                Text(n == 1 ? "1 decisión espera tu firma" : "\(n) decisiones esperan tu firma")
                    .font(.system(.headline, design: .serif))
                    .foregroundStyle(Calma.ink)
                Text("Jarvis no hará nada de esto sin tu OK.")
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
            }
            Spacer(minLength: 8)
            Button("Leer") { app.tab = .bandeja }
                .font(.subheadline.weight(.bold))
                .foregroundStyle(Color.white)
                .padding(.horizontal, 16)
                .frame(minHeight: 44)
                .background(Calma.red, in: RoundedRectangle(cornerRadius: 6, style: .continuous))
        }
        .padding(14)
        .background(Calma.red.opacity(0.08))
        .overlay(RoundedRectangle(cornerRadius: 4).stroke(Calma.red.opacity(0.6), lineWidth: 1))
        .accessibilityElement(children: .contain)
    }
}

private struct Programacion: View {
    @Environment(AppModel.self) private var app
    let items: [ItemAgenda]
    let error: String?

    private func etiqueta(_ tipo: String?) -> (String, Tono) {
        switch tipo {
        case "estudio": return ("Uni", .info)
        case "evento": return ("Calendar", .neutro)
        default: return ((tipo ?? "").capitalized, .neutro)
        }
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            TituloSeccion(texto: "Programación del día", accion: ("Agenda", { app.tab = .agenda }))
            Rectangle().fill(Calma.ink).frame(height: 1)
            if items.isEmpty {
                Text(error ?? "Hoy no tienes nada en la agenda.")
                    .font(.subheadline)
                    .foregroundStyle(Calma.t2)
                    .padding(.vertical, 8)
            }
            ForEach(items) { it in
                HStack(alignment: .firstTextBaseline, spacing: 14) {
                    Text(it.hora ?? "Hoy")
                        .font(.system(.body, design: .serif).monospacedDigit())
                        .foregroundStyle(it.hora == nil ? Calma.t3 : Calma.ink)
                        .frame(width: 56, alignment: .leading)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(it.titulo).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                        if let fin = it.fin { Text("hasta \(fin)").font(.footnote).foregroundStyle(Calma.t2) }
                    }
                    Spacer(minLength: 4)
                    let (t, tono) = etiqueta(it.tipo)
                    Pastilla(texto: t, tono: tono)
                }
                .padding(.vertical, 6)
                .accessibilityElement(children: .combine)
                Rectangle().fill(Calma.line).frame(height: 1)
            }
        }
    }
}

private struct InsightTarjeta: View {
    @Environment(AppModel.self) private var app
    let insight: Insight

    private var tono: Tono {
        switch insight.tipo {
        case "aviso": return .warn
        case "bien": return .acc
        case "siguiente": return .info
        default: return .neutro
        }
    }

    var body: some View {
        Button {
            if let u = insight.url { app.abrirRuta(u) }
        } label: {
            VStack(alignment: .leading, spacing: 6) {
                Pastilla(texto: insight.fuente ?? "Jarvis", tono: tono)
                Text(insight.titulo).font(.headline).foregroundStyle(Calma.ink)
                if let t = insight.texto {
                    Text(t).font(.subheadline).foregroundStyle(Calma.t2).multilineTextAlignment(.leading)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .tarjeta()
        }
        .buttonStyle(.plain)
    }
}
