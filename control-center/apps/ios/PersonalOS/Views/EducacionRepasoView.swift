import SwiftUI
import PersonalOSKit

/// La pestaña Repaso de Educación: cifras, la sesión de repaso espaciado y el acierto por asignatura.
/// Los simulacros y la gestión de tarjetas siguen en el panel.
struct EduRepasoPestana: View {
    @Environment(AppModel.self) private var app
    let m: EducacionModel
    @State private var verRespuesta = false

    var body: some View {
        VStack(alignment: .leading, spacing: 22) {
            if let e = m.errorRepaso {
                BannerError(mensaje: e) { Task { await m.empezarRepaso() } }
            }
            if let cola = m.cola {
                sesion(cola)
            } else {
                resumen
                retencion
            }
        }
        .task { m.app = app }
    }

    // MARK: Resumen

    private var resumen: some View {
        let s = m.repaso
        return VStack(alignment: .leading, spacing: 14) {
            Text("Repaso espaciado").font(.sobretitulo).textCase(.uppercase).tracking(1).foregroundStyle(Calma.t2)
            HStack(alignment: .top) {
                dato("\(s?.hoy ?? 0)", "hoy")
                dato("\(s?.total ?? 0)", "total")
                dato("\(s?.nuevas ?? 0)", "nuevas")
                dato("\(s?.rachaDias ?? 0) d", "racha")
            }
            let hoy = s?.hoy ?? 0
            Button { verRespuesta = false; Task { await m.empezarRepaso() } } label: {
                Text(hoy > 0 ? "Repasar \(min(hoy, 20))" : "Nada que repasar hoy")
            }
            .buttonStyle(EstiloBotonPrincipal())
            .disabled(hoy == 0 || !app.esAdmin || m.ocupado)
            if !app.esAdmin {
                Text("Repasar guarda tus notas: hace falta una cuenta de administrador.")
                    .font(.footnote).foregroundStyle(Calma.t2)
            }
            NavigationLink {
                PanelWebView(ruta: "/educacion/?tab=repaso", titulo: "Repaso")
            } label: {
                Label("Simulacro y tarjetas en el panel", systemImage: "safari").foregroundStyle(Calma.accInk).frame(minHeight: 44)
            }
            .buttonStyle(.plain)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta()
    }

    private func dato(_ valor: String, _ pie: String) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(valor).font(.cifra(.title2)).foregroundStyle(Calma.ink)
            Text(pie).font(.caption).foregroundStyle(Calma.t2)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .accessibilityElement(children: .combine)
    }

    private var retencion: some View {
        VStack(alignment: .leading, spacing: 8) {
            TituloSeccion(texto: "Acierto por asignatura (30 días)")
            let lista = m.repaso?.retencion ?? []
            if lista.isEmpty {
                Text("Aún no hay repasos que medir.").font(.subheadline).foregroundStyle(Calma.t2)
            }
            ForEach(lista) { r in
                VStack(alignment: .leading, spacing: 4) {
                    HStack {
                        Pastilla(texto: r.asig, tono: .info)
                        Spacer()
                        Text("\(r.acierto ?? 0) % · \(r.revisiones ?? 0) repasos").font(.caption).foregroundStyle(Calma.t2)
                    }
                    ProgressView(value: Double(min(max(r.acierto ?? 0, 0), 100)), total: 100)
                        .tint(Calma.acc)
                        .accessibilityLabel("Acierto en \(r.asig)")
                }
            }
            Text("Acierto = «difícil», «bien» o «fácil». Las que más fallas vuelven antes.")
                .font(.footnote).foregroundStyle(Calma.t2)
        }
    }

    // MARK: Sesión

    private func sesion(_ cola: [EduTarjeta]) -> some View {
        VStack(alignment: .leading, spacing: 16) {
            HStack {
                if m.tarjetaActual != nil {
                    Text("\(m.indice + 1) de \(cola.count)").font(.footnote).foregroundStyle(Calma.t2)
                }
                Spacer()
                Button("Salir") { verRespuesta = false; Task { await m.terminarRepaso() } }
                    .font(.subheadline.weight(.semibold))
                    .foregroundStyle(Calma.accInk)
                    .frame(minHeight: 44)
            }
            if let t = m.tarjetaActual {
                VStack(alignment: .leading, spacing: 14) {
                    HStack(spacing: 8) {
                        Pastilla(texto: t.asignatura, tono: .info)
                        Text(t.tipo == "examen" ? "Tipo examen" : "Concepto").font(.caption).foregroundStyle(Calma.t2)
                    }
                    Text(t.frente).font(.title3.weight(.medium)).foregroundStyle(Calma.ink)
                    if verRespuesta {
                        Text(t.dorso)
                            .font(.body)
                            .foregroundStyle(Calma.ink)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .padding(14)
                            .background(Calma.fill, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
                        HStack(spacing: 8) {
                            nota("Otra vez", 0, .bad)
                            nota("Difícil", 3, .warn)
                            nota("Bien", 4, .acc)
                            nota("Fácil", 5, .info)
                        }
                    } else {
                        Button { verRespuesta = true } label: { Text("Ver respuesta") }
                            .buttonStyle(EstiloBotonPrincipal())
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .tarjeta()
            } else {
                VStack(spacing: 12) {
                    EstadoVacio(icono: "checkmark.circle",
                                titulo: m.repasadas > 0 ? "Sesión terminada" : "No hay tarjetas pendientes hoy",
                                detalle: m.repasadas > 0 ? "\(m.repasadas) tarjetas repasadas." : "")
                    Button { Task { await m.terminarRepaso() } } label: { Text("Volver") }
                        .buttonStyle(EstiloBotonSuave(tono: .neutro))
                }
            }
        }
    }

    private func nota(_ titulo: String, _ valor: Int, _ tono: Tono) -> some View {
        Button {
            verRespuesta = false
            Task { await m.responder(nota: valor) }
        } label: {
            Text(titulo)
                .font(.subheadline.weight(.semibold))
                .foregroundStyle(tono.texto)
                .frame(maxWidth: .infinity, minHeight: 48)
                .background(tono.fondo, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
        }
        .buttonStyle(.plain)
        .disabled(!app.esAdmin || m.ocupado)
    }
}
