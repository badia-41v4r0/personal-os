import SwiftUI
import PersonalOSKit

/// La pestaña Plan de Educación: una semana cada vez, con bloques de estudio y entregas.
struct EduPlanPestana: View {
    @Environment(AppModel.self) private var app
    let m: EducacionModel

    private var admin: Bool { app.esAdmin && !m.ocupado }

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            navegacion
            if let e = m.errorSemana {
                BannerError(mensaje: e) { Task { await m.cargarSemana() } }
            }
            if m.cargandoSemana && m.semana.isEmpty {
                ProgressView().frame(maxWidth: .infinity)
            }
            ForEach(m.semana) { d in dia(d) }
        }
        .task {
            m.app = app
            if m.semana.isEmpty { await m.cargarSemana() }
        }
    }

    private var rango: String {
        let fin = Calendar.current.date(byAdding: .day, value: 6, to: m.semanaDesde) ?? m.semanaDesde
        return "\(Formato.fechaCorta(PODate.claveDia(m.semanaDesde))) – \(Formato.fechaCorta(PODate.claveDia(fin)))"
    }

    private var navegacion: some View {
        HStack(spacing: 8) {
            Button { Task { await m.moverSemana(-1) } } label: {
                Image(systemName: "chevron.left").frame(width: 44, height: 44).contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .foregroundStyle(Calma.accInk)
            .accessibilityLabel("Semana anterior")
            Text(rango).font(.headline).foregroundStyle(Calma.ink).frame(maxWidth: .infinity)
            Button { Task { await m.moverSemana(1) } } label: {
                Image(systemName: "chevron.right").frame(width: 44, height: 44).contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .foregroundStyle(Calma.accInk)
            .accessibilityLabel("Semana siguiente")
            Button("Hoy") { Task { await m.irASemanaActual() } }
                .buttonStyle(EstiloBotonSuave(tono: .neutro))
        }
    }

    private func dia(_ d: EduDia) -> some View {
        let esHoy = d.dia == PODate.claveDia(Date())
        let bloques = d.bloques ?? []
        let entregas = d.entregas ?? []
        return VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text(Formato.fechaConDia(d.dia)).font(.subheadline.weight(.semibold)).foregroundStyle(Calma.ink)
                if esHoy { Pastilla(texto: "hoy", tono: .acc) }
                Spacer()
            }
            ForEach(entregas) { e in
                let tono: Tono = (e.hecha ?? false) ? .neutro : ((e.dias ?? 9) <= 2 ? .bad : .warn)
                HStack(alignment: .firstTextBaseline, spacing: 6) {
                    Pastilla(texto: "Entrega \(e.hora ?? "")", tono: tono)
                    EduCodigo(codigo: e.asig)
                    Text(eduSinAsignatura(e.texto))
                        .font(.subheadline)
                        .strikethrough(e.hecha ?? false)
                        .foregroundStyle((e.hecha ?? false) ? Calma.t2 : Calma.ink)
                        .frame(maxWidth: .infinity, alignment: .leading)
                }
                .padding(.vertical, 4)
            }
            if bloques.isEmpty && entregas.isEmpty {
                Text("Libre").font(.footnote).foregroundStyle(Calma.t2)
            }
            ForEach(bloques) { b in
                EduFilaMarca(texto: b.texto, hecho: b.hecho ?? false, detalle: b.hora.map { String($0.prefix(5)) }, habilitado: admin) {
                    Task { await m.marcar(clave: b.clave, hecho: !(b.hecho ?? false)) }
                }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta(esHoy ? Calma.accSoft : Calma.surface)
    }
}
