import SwiftUI
import PersonalOSKit

/// «Qué sé de ti»: lo que el asistente da por cierto. Lo propuesto por un agente no cuenta hasta que lo confirmes.
struct ConocimientoSobreTiView: View {
    @Environment(AppModel.self) private var app
    @State private var m = ConocimientoHechosModel()

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                Text("Qué sé de ti")
                    .font(.system(.title, design: .default).weight(.semibold))
                    .foregroundStyle(Calma.ink)
                    .accessibilityAddTraits(.isHeader)
                Text("Lo que \(app.nombreAsistente) da por cierto. Lo propuesto por un agente no cuenta hasta que lo confirmes.")
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
                if let e = m.error {
                    BannerError(mensaje: e) { Task { await m.cargar(app) } }
                }
                if !app.esAdmin {
                    Label("Para confirmar o descartar hechos hace falta una cuenta de administrador.", systemImage: "lock")
                        .font(.footnote)
                        .foregroundStyle(Calma.t2)
                }
                if m.hechos.isEmpty && m.cargado && m.error == nil {
                    EstadoVacio(icono: "person.text.rectangle", titulo: "Todavía no hay hechos guardados")
                }
                if !m.porConfirmar.isEmpty {
                    seccion("Por confirmar", m.porConfirmar)
                }
                if !m.resto.isEmpty {
                    seccion(m.porConfirmar.isEmpty ? "Hechos" : "Confirmados y otros", m.resto)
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
        .refreshable { await m.cargar(app) }
        .overlay {
            if m.cargando && !m.cargado { ProgressView() }
        }
        .task(id: app.conectado) { await m.cargar(app) }
    }

    private func seccion(_ titulo: String, _ lista: [HechoSobreTi]) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            TituloSeccion(texto: titulo)
            VStack(spacing: 0) {
                ForEach(lista) { h in
                    fila(h)
                    if h.id != lista.last?.id { Divider() }
                }
            }
            .tarjeta()
        }
    }

    private func fila(_ h: HechoSobreTi) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            VStack(alignment: .leading, spacing: 2) {
                Text("\(h.subject) · \(h.predicate)")
                    .font(.caption)
                    .foregroundStyle(Calma.t2)
                Text(h.valorTexto)
                    .font(.body.weight(.semibold))
                    .foregroundStyle(Calma.ink)
                    .multilineTextAlignment(.leading)
                Pastilla(texto: h.etiquetaDeOrigen, tono: h.verification == "confirmed" ? .acc : (h.verification == "inferred" ? .warn : .neutro))
                    .padding(.top, 2)
            }
            HStack(spacing: 8) {
                if h.verification != "confirmed" {
                    Button("Confirmar") { Task { await m.confirmar(app, h) } }
                        .buttonStyle(EstiloBotonSuave(tono: .acc))
                }
                Button("Descartar") { Task { await m.descartar(app, h) } }
                    .buttonStyle(EstiloBotonSuave(tono: .neutro))
            }
            .disabled(!app.esAdmin)
        }
        .padding(.vertical, 10)
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}
