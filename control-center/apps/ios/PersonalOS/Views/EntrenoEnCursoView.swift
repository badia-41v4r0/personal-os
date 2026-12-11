import SwiftUI
import PersonalOSKit

/// El entreno que estás haciendo: series con peso y repeticiones, descanso y, al terminar, el registro en el servidor.
struct EntrenoEnCursoView: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    @AppStorage("gymDescansoAuto") private var descansoAuto = true
    @State private var anadiendo = false
    @State private var nombreNuevo = ""
    @State private var resumenAbierto = false
    @State private var confirmarDescartar = false

    var body: some View {
        let g = app.gym
        Group {
            if let e = g.enCurso {
                ScrollView {
                    VStack(alignment: .leading, spacing: 14) {
                        cabecera(e)
                        if let a = g.aviso {
                            Label(a, systemImage: "exclamationmark.circle").font(.footnote).foregroundStyle(Calma.warn)
                        }
                        ForEach(e.ejercicios) { ej in
                            TarjetaEjercicioEnCurso(ejercicio: ej)
                        }
                        Button { anadiendo = true } label: {
                            Label("Añadir ejercicio", systemImage: "plus").frame(maxWidth: .infinity)
                        }
                        .buttonStyle(EstiloBotonSuave(tono: .neutro))
                    }
                    .padding(.horizontal, 20)
                    .padding(.vertical, 12)
                    .frame(maxWidth: 720, alignment: .leading)
                    .frame(maxWidth: .infinity)
                }
                .cierraTecladoAlDeslizar()
                .safeAreaInset(edge: .bottom, spacing: 0) {
                    if g.descansoFin != nil { BarraDescanso().padding(.horizontal, 16).padding(.bottom, 8) }
                }
            } else {
                EstadoVacio(icono: "figure.strengthtraining.traditional", titulo: "No hay un entreno en curso",
                            detalle: "Empieza uno desde Entrenamiento.")
            }
        }
        .fondoCalma()
        .navigationTitle(g.enCurso?.sesion ?? "Entreno")
        .tituloEnLinea()
        .toolbar {
            ToolbarItem(placement: .barraDerecha) {
                Menu {
                    Toggle("Descanso automático", isOn: $descansoAuto)
                    Button(role: .destructive) { confirmarDescartar = true } label: { Label("Descartar el entreno", systemImage: "trash") }
                } label: {
                    Label("Más", systemImage: "ellipsis.circle")
                }
                .disabled(g.enCurso == nil)
            }
            ToolbarItem(placement: .barraDerecha) {
                Button("Terminar") { resumenAbierto = true }
                    .disabled(g.enCurso == nil)
            }
        }
        .botonListoEnElTeclado()
        .sheet(isPresented: $resumenAbierto) { ResumenEntrenoView() }
        .alert("Añadir ejercicio", isPresented: $anadiendo) {
            TextField("Nombre del ejercicio", text: $nombreNuevo)
            Button("Añadir") {
                g.anadirEjercicio(nombre: nombreNuevo)
                nombreNuevo = ""
            }
            Button("Cancelar", role: .cancel) { nombreNuevo = "" }
        }
        .confirmationDialog("¿Descartar el entreno?", isPresented: $confirmarDescartar, titleVisibility: .visible) {
            Button("Descartar", role: .destructive) { g.descartar() }
            Button("Seguir entrenando", role: .cancel) {}
        } message: {
            Text("Se pierden las series que has apuntado y no se guarda nada.")
        }
        .onChange(of: g.enCurso != nil) { _, hay in
            if !hay { dismiss() }
        }
    }

    private func cabecera(_ e: EntrenoEnCurso) -> some View {
        HStack(alignment: .firstTextBaseline) {
            VStack(alignment: .leading, spacing: 2) {
                Text(e.sesion ?? "Entreno libre").font(.title2.weight(.semibold)).foregroundStyle(Calma.ink)
                    .accessibilityAddTraits(.isHeader)
                Text(Formato.diaRelativo(e.fecha)).font(.footnote).foregroundStyle(Calma.t2)
            }
            Spacer()
            Text("\(e.seriesHechas)/\(e.seriesTotales) series").font(.subheadline.weight(.semibold).monospacedDigit())
                .foregroundStyle(Calma.accInk)
        }
    }
}

// MARK: - Un ejercicio con sus series

private struct TarjetaEjercicioEnCurso: View {
    @Environment(AppModel.self) private var app
    let ejercicio: EjercicioEnCurso

    var body: some View {
        let g = app.gym
        VStack(alignment: .leading, spacing: 6) {
            HStack(alignment: .firstTextBaseline) {
                VStack(alignment: .leading, spacing: 2) {
                    Text(ejercicio.nombre).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                    if let r = ejercicio.resumen { Text(r).font(.caption).foregroundStyle(Calma.t2) }
                }
                Spacer(minLength: 8)
                if ejercicio.opcional { Pastilla(texto: "Opcional") }
                Menu {
                    Button { g.anadirSerie(ejercicio.id) } label: { Label("Añadir serie", systemImage: "plus") }
                    Button(role: .destructive) { g.quitarEjercicio(ejercicio.id) } label: {
                        Label("Quitar el ejercicio", systemImage: "trash")
                    }
                } label: {
                    Image(systemName: "ellipsis").frame(width: 44, height: 44).contentShape(Rectangle())
                }
                .accessibilityLabel("Opciones de \(ejercicio.nombre)")
            }
            ForEach(Array(ejercicio.series.enumerated()), id: \.element.id) { i, s in
                FilaSerieEnCurso(ejercicio: ejercicio.id, serie: s.id, numero: i + 1)
            }
            Button { g.anadirSerie(ejercicio.id) } label: {
                Label("Serie", systemImage: "plus").font(.subheadline.weight(.semibold)).frame(minHeight: 44)
            }
            .buttonStyle(.plain)
            .foregroundStyle(Calma.accInk)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta()
    }
}

private struct FilaSerieEnCurso: View {
    @Environment(AppModel.self) private var app
    let ejercicio: UUID
    let serie: UUID
    let numero: Int

    var body: some View {
        let g = app.gym
        let s = g.serie(ejercicio, serie)
        let hecha = s?.hecha ?? false
        VStack(alignment: .leading, spacing: 2) {
            HStack(spacing: 10) {
                Text("\(numero)").font(.callout.monospacedDigit()).foregroundStyle(Calma.t2).frame(width: 22, alignment: .leading)
                campo("kg", Binding(get: { g.serie(ejercicio, serie)?.peso ?? "" }, set: { g.ponerPeso(ejercicio, serie, $0) }))
                    .campoDecimal()
                    .accessibilityLabel("Peso en kilos de la serie \(numero)")
                Text("×").foregroundStyle(Calma.t2)
                campo("reps", Binding(get: { g.serie(ejercicio, serie)?.reps ?? "" }, set: { g.ponerReps(ejercicio, serie, $0) }))
                    .campoEntero()
                    .accessibilityLabel("Repeticiones de la serie \(numero)")
                Spacer(minLength: 0)
                Button { g.alternarSerie(ejercicio, serie) } label: {
                    Image(systemName: hecha ? "checkmark.circle.fill" : "circle")
                        .font(.title)
                        .foregroundStyle(hecha ? Calma.acc : Calma.t3)
                        .frame(width: 44, height: 44)
                        .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .accessibilityLabel(hecha ? "Serie \(numero) hecha, toca para deshacer" : "Marcar la serie \(numero) como hecha")
            }
            if let o = s?.objetivo, !hecha {
                Text("Objetivo \(o)").font(.caption2).foregroundStyle(Calma.t3).padding(.leading, 32)
            }
        }
        .contextMenu {
            Button(role: .destructive) { g.quitarSerie(ejercicio, serie) } label: { Label("Quitar la serie", systemImage: "trash") }
        }
    }

    private func campo(_ titulo: String, _ texto: Binding<String>) -> some View {
        TextField(titulo, text: texto)
            .textFieldStyle(.plain)
            .multilineTextAlignment(.center)
            .font(.body.monospacedDigit())
            .foregroundStyle(Calma.ink)
            .frame(width: 76, height: 44)
            .background(Calma.fill, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
    }
}

// MARK: - Descanso

private struct BarraDescanso: View {
    @Environment(AppModel.self) private var app

    var body: some View {
        let g = app.gym
        let fin = g.descansoFin
        let total = max(g.descansoTotal, 1)
        TimelineView(.periodic(from: .now, by: 0.5)) { contexto in
            let restante = max(0, Int((fin ?? contexto.date).timeIntervalSince(contexto.date).rounded(.up)))
            let terminado = restante == 0
            VStack(spacing: 8) {
                HStack(spacing: 10) {
                    VStack(alignment: .leading, spacing: 0) {
                        Text(terminado ? "Descanso terminado" : "Descanso").font(.caption.weight(.semibold)).foregroundStyle(Calma.t2)
                        Text(Formato.reloj(restante)).font(.cifra(.title)).foregroundStyle(terminado ? Calma.acc : Calma.ink)
                    }
                    Spacer(minLength: 0)
                    Button("−15 s") { g.ajustarDescanso(-15) }
                        .buttonStyle(EstiloBotonSuave(tono: .neutro)).disabled(terminado)
                    Button("+15 s") { g.ajustarDescanso(15) }
                        .buttonStyle(EstiloBotonSuave(tono: .neutro))
                    Button(terminado ? "Cerrar" : "Saltar") { g.pararDescanso() }
                        .buttonStyle(EstiloBotonSuave(tono: .acc))
                }
                ProgressView(value: Double(min(restante, total)), total: Double(total))
                    .tint(Calma.acc)
            }
            .accessibilityElement(children: .contain)
        }
        .tarjeta()
        .shadow(color: .black.opacity(0.08), radius: 8, y: 2)
    }
}

// MARK: - Terminar y guardar

private struct ResumenEntrenoView: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        let g = app.gym
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 14) {
                    if let e = g.enCurso {
                        Text("\(e.sesion ?? "Entreno libre") · \(Formato.diaRelativo(e.fecha).lowercased())")
                            .font(.headline).foregroundStyle(Calma.ink)
                        let hechos = e.ejercicios.filter { $0.series.contains(where: \.hecha) }
                        if hechos.isEmpty {
                            Text("Todavía no has marcado ninguna serie como hecha.").font(.subheadline).foregroundStyle(Calma.t2)
                        }
                        ForEach(hechos) { ej in
                            VStack(alignment: .leading, spacing: 2) {
                                Text(ej.nombre).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                                Text(ej.series.filter(\.hecha).map { Formato.serie(peso: Formato.leerNumero($0.peso), reps: Double($0.reps)) }
                                        .joined(separator: " · "))
                                    .font(.subheadline.monospacedDigit()).foregroundStyle(Calma.t2)
                            }
                            .accessibilityElement(children: .combine)
                        }
                        let pendientes = e.seriesTotales - e.seriesHechas
                        if pendientes > 0 && !hechos.isEmpty {
                            Text("Las \(pendientes) series sin marcar no se guardan.").font(.footnote).foregroundStyle(Calma.t2)
                        }
                    }
                    if let m = g.errorGuardar { BannerError(mensaje: m) }
                    if !app.esAdmin {
                        Text("Hace falta una cuenta de administrador para guardar el entreno en el registro.")
                            .font(.footnote).foregroundStyle(Calma.warn)
                    }
                    Button {
                        Task {
                            if await g.guardar() { dismiss() }
                        }
                    } label: {
                        Text(g.guardando ? "Guardando…" : "Guardar en el registro")
                    }
                    .buttonStyle(EstiloBotonPrincipal())
                    .disabled(g.guardando || !app.esAdmin || (g.enCurso?.seriesHechas ?? 0) == 0)
                    Button("Seguir entrenando") { dismiss() }
                        .buttonStyle(EstiloBotonSuave(tono: .neutro))
                }
                .padding(20)
            }
            .fondoCalma()
            .navigationTitle("Terminar entreno")
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Volver") { dismiss() } }
            }
        }
        .hojaMediaOGrande()
        .tamanoDeHoja(ancho: 480, alto: 460)
    }
}
