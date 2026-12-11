import SwiftUI
import PersonalOSKit

/// Salud con pantalla propia: cada medida con su evolución y el registro de una nueva.
struct SaludView: View {
    @Environment(AppModel.self) private var app
    @State private var m = SaludModel()
    @State private var registrando = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                cabecera
                if let e = m.error {
                    BannerError(mensaje: e) { Task { await m.cargar() } }
                }
                if !app.esAdmin {
                    Label("Tu cuenta solo puede ver las medidas. Para registrarlas hace falta una cuenta de administrador.",
                          systemImage: "lock")
                        .font(.footnote)
                        .foregroundStyle(Calma.t2)
                }
                if m.series.isEmpty && m.cargado {
                    EstadoVacio(icono: "heart", titulo: "Aún no hay medidas", detalle: "Registra tu peso, el sueño o lo que quieras seguir.")
                        .tarjeta()
                }
                ForEach(m.series) { s in
                    TarjetaMedidaSalud(serie: s)
                }
                if !m.ultimas.isEmpty { ultimos }
            }
            .padding(.horizontal, 20)
            .padding(.top, 8)
            .padding(.bottom, 32)
            .frame(maxWidth: 720, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .fondoCalma()
        .navigationTitle("Salud")
        .tituloEnLinea()
        .toolbar {
            ToolbarItem(placement: .barraDerecha) {
                Button { registrando = true } label: { Label("Registrar medida", systemImage: "plus") }
                    .disabled(!app.esAdmin)
            }
        }
        .sheet(isPresented: $registrando) { SaludRegistroForm(m: m) }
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
            Image(systemName: "heart")
                .font(.title2)
                .foregroundStyle(Calma.bad)
                .frame(width: 44, height: 44)
                .background(Calma.badSoft, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                .accessibilityHidden(true)
            VStack(alignment: .leading, spacing: 2) {
                Text("Salud")
                    .font(.system(.title, design: .default).weight(.semibold))
                    .foregroundStyle(Calma.ink)
                    .accessibilityAddTraits(.isHeader)
                Text(m.series.isEmpty ? "Peso, medidas, sueño o lo que quieras seguir."
                     : "\(m.series.count) \(m.series.count == 1 ? "medida" : "medidas")")
                    .font(.footnote)
                    .foregroundStyle(Calma.t2)
            }
        }
    }

    private var ultimos: some View {
        VStack(alignment: .leading, spacing: 10) {
            TituloSeccion(texto: "Últimos registros")
            VStack(spacing: 0) {
                ForEach(m.ultimas) { r in
                    HStack(alignment: .firstTextBaseline) {
                        VStack(alignment: .leading, spacing: 2) {
                            Text(saludMayuscula(r.metrica))
                                .font(.body)
                                .foregroundStyle(Calma.ink)
                            if let n = r.nota, !n.isEmpty {
                                Text(n).font(.caption).foregroundStyle(Calma.t2)
                            }
                        }
                        Spacer()
                        VStack(alignment: .trailing, spacing: 2) {
                            Text(Formato.numero(r.valor, decimales: 2)).font(.body.weight(.semibold)).foregroundStyle(Calma.ink)
                            Text(Formato.fechaCorta(r.dia)).font(.caption).foregroundStyle(Calma.t2)
                        }
                    }
                    .padding(.vertical, 10)
                    .frame(minHeight: 44)
                    if r.id != m.ultimas.last?.id { Divider().overlay(Calma.line) }
                }
            }
            .tarjeta()
        }
    }
}

private func saludMayuscula(_ s: String) -> String {
    guard let primera = s.first else { return s }
    return String(primera).uppercased() + String(s.dropFirst())
}

// MARK: - Una medida

private struct TarjetaMedidaSalud: View {
    let serie: SaludSerie

    private var nombre: String { saludMayuscula(serie.metrica) }

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(alignment: .firstTextBaseline) {
                Text(nombre).font(.headline).foregroundStyle(Calma.ink)
                Spacer()
                if let u = serie.ultimo {
                    Text(Formato.numero(u.valor, decimales: 2)).font(.cifra(.title2)).foregroundStyle(Calma.ink)
                }
            }
            HStack {
                if let u = serie.ultimo {
                    Text("Última: \(Formato.fechaCorta(u.dia))").font(.caption).foregroundStyle(Calma.t2)
                }
                Spacer()
                if let v = serie.variacion {
                    Text("\(v > 0 ? "+" : "")\(Formato.numero(v, decimales: 2)) desde la anterior")
                        .font(.caption)
                        .foregroundStyle(Calma.t2)
                }
            }
            if serie.puntos.count >= 2 {
                SaludLinea(valores: serie.puntos.map(\.valor))
                    .frame(height: 64)
                    .accessibilityLabel("Evolución de \(serie.metrica)")
            }
        }
        .tarjeta()
        .accessibilityElement(children: .combine)
    }
}

/// Línea simple de evolución (sin ejes).
private struct SaludLinea: View {
    let valores: [Double]

    var body: some View {
        GeometryReader { geo in
            let mn = valores.min() ?? 0
            let mx = valores.max() ?? 1
            let rango = (mx - mn) == 0 ? 1 : (mx - mn)
            let w = geo.size.width
            let h = geo.size.height
            let n = max(valores.count - 1, 1)
            Path { p in
                for (i, v) in valores.enumerated() {
                    let x = w * CGFloat(i) / CGFloat(n)
                    let y = h - 4 - (h - 8) * CGFloat((v - mn) / rango)
                    if i == 0 { p.move(to: CGPoint(x: x, y: y)) } else { p.addLine(to: CGPoint(x: x, y: y)) }
                }
            }
            .stroke(Calma.acc, style: StrokeStyle(lineWidth: 2, lineCap: .round, lineJoin: .round))
        }
    }
}

// MARK: - Registrar

private struct SaludRegistroForm: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    let m: SaludModel
    @State private var metrica = "peso"
    @State private var valor = ""
    @State private var dia = Date()
    @State private var nota = ""
    @State private var guardando = false
    @State private var aviso: String?

    private var valorNumerico: Double? { Formato.leerNumero(valor) }
    private var puedeGuardar: Bool {
        !guardando && app.esAdmin && valorNumerico != nil && SaludMetricas.normalizar(metrica) != nil
    }

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    TextField("Medida (peso, sueño…)", text: $metrica)
                    if !m.series.isEmpty {
                        Menu("Usar una medida que ya sigues") {
                            ForEach(m.series) { s in
                                Button(s.metrica) { metrica = s.metrica }
                            }
                        }
                    }
                    TextField("Valor", text: $valor)
                        .campoDecimal()
                        .botonListoEnElTeclado()
                    DatePicker("Fecha", selection: $dia, in: ...Date(), displayedComponents: .date)
                        .environment(\.locale, Locale(identifier: "es_ES"))
                    TextField("Nota (opcional)", text: $nota)
                }
                if SaludMetricas.normalizar(metrica) == nil && !metrica.isEmpty {
                    Section { Text("El nombre de la medida solo puede llevar letras y espacios.").foregroundStyle(Calma.bad) }
                }
                if let a = aviso ?? m.error { Section { Text(a).foregroundStyle(Calma.bad) } }
            }
            .navigationTitle("Registrar medida")
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Guardar") { Task { await guardar() } }.disabled(!puedeGuardar)
                }
            }
        }
        .hojaMediaOGrande()
        .tamanoDeHoja(ancho: 440, alto: 380)
    }

    private func guardar() async {
        guard let nombre = SaludMetricas.normalizar(metrica), let v = valorNumerico else { return }
        guardando = true
        defer { guardando = false }
        if await m.registrar(metrica: nombre, valor: v, dia: dia, nota: nota.trimmingCharacters(in: .whitespacesAndNewlines)) {
            dismiss()
        } else {
            aviso = m.error ?? "No se ha podido guardar."
        }
    }
}
