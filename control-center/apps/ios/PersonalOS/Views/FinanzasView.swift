import SwiftUI
import PersonalOSKit

/// Finanzas con pantalla propia: el mes, los movimientos, el presupuesto y las cuentas de ahorro.
/// Lo pesado (importar extractos, conectar el banco, fotos de tickets) se queda en el panel.
struct FinanzasView: View {
    @Environment(AppModel.self) private var app
    @State private var m = FinanzasModel()
    @State private var pestana: FinanzasPestana = .resumen
    @State private var recordar = true
    @State private var aRevertir: FinanzasAsiento?
    @State private var hoja: FinanzasHoja?

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 18) {
                if !app.esAdmin {
                    Label("Tu cuenta solo puede ver las finanzas. Para cambiarlas hace falta una cuenta de administrador.",
                          systemImage: "lock")
                        .font(.footnote)
                        .foregroundStyle(Calma.t2)
                }
                if let e = m.errorAccion { BannerError(mensaje: e) }
                if let e = m.errores["resumen"] { BannerError(mensaje: e) { Task { await m.cargar() } } }
                pestanas
                switch pestana {
                case .resumen: resumen
                case .movimientos: movimientos
                case .presupuesto: FinanzasPresupuestoEditor(m: m)
                case .cuentas: cuentas
                }
                NavigationLink {
                    PanelWebView(ruta: "/finanzas/", titulo: "Finanzas")
                } label: {
                    Label("Importar extractos, banco y tickets en el panel", systemImage: "safari")
                        .foregroundStyle(Calma.accInk)
                        .frame(minHeight: 44)
                }
            }
            .padding(.horizontal, 20)
            .padding(.top, 8)
            .padding(.bottom, 32)
            .frame(maxWidth: 720, alignment: .leading)
            .frame(maxWidth: .infinity)
        }
        .fondoCalma()
        .navigationTitle("Finanzas")
        .tituloEnLinea()
        .refreshable { await m.cargar() }
        .overlay {
            if m.cargando && !m.cargado { ProgressView() }
        }
        .sheet(item: $hoja) { h in
            FinanzasFormularioHoja(hoja: h, m: m)
        }
        .confirmationDialog("¿Revertir este movimiento?", isPresented: Binding(get: { aRevertir != nil }, set: { if !$0 { aRevertir = nil } }),
                            titleVisibility: .visible, presenting: aRevertir) { a in
            Button("Revertir «\(a.descripcion)»", role: .destructive) { Task { await m.revertir(a) } }
            Button("Cancelar", role: .cancel) {}
        } message: { _ in
            Text("Se apunta un asiento que lo anula; el original no se borra.")
        }
        .task(id: app.conectado) {
            m.app = app
            await m.cargar()
        }
    }

    // MARK: Pestañas

    private var pestanas: some View {
        ScrollView(.horizontal, showsIndicators: false) {
            HStack(spacing: 8) {
                ForEach(FinanzasPestana.allCases) { p in
                    let activa = pestana == p
                    Button { pestana = p } label: {
                        HStack(spacing: 6) {
                            Text(p.titulo)
                            if p == .movimientos, let n = m.resumen?.porRevisar, n > 0 {
                                Text("\(n)")
                                    .font(.caption2.weight(.bold))
                                    .padding(.horizontal, 6)
                                    .padding(.vertical, 2)
                                    .background(Calma.warnSoft, in: Capsule())
                                    .foregroundStyle(Calma.warn)
                            }
                        }
                        .font(.subheadline.weight(.semibold))
                        .foregroundStyle(activa ? Calma.accInk : Calma.t2)
                        .padding(.horizontal, 14)
                        .frame(minHeight: 40)
                        .background(activa ? Calma.accSoft : Calma.fill, in: Capsule())
                    }
                    .buttonStyle(.plain)
                    .accessibilityAddTraits(activa ? .isSelected : [])
                }
            }
        }
    }

    // MARK: Resumen

    @ViewBuilder
    private var resumen: some View {
        if let r = m.resumen {
            if !m.descuadres.isEmpty {
                let texto = m.descuadres.map {
                    "\(FinanzasNombre.corto($0.cuenta)) el \(Formato.fechaCorta($0.fecha)) (\(FinanzasFormato.eur($0.diferencia.valor)))"
                }.joined(separator: ", ")
                BannerError(mensaje: "Hay descuadres con el banco: \(texto)")
            }
            if r.hayDatos {
                LazyVGrid(columns: [GridItem(.flexible(), spacing: 12), GridItem(.flexible(), spacing: 12)], spacing: 12) {
                    cifra("Saldo en la cuenta", r.conciliadas.first.map { FinanzasFormato.eur($0.balance.valor) } ?? "—")
                    cifra("Ingresos del mes", FinanzasFormato.eur(r.resumen.ingresos.valor))
                    cifra("Gastos del mes", FinanzasFormato.eur(r.resumen.gastos.valor))
                    cifra("Ahorro del mes", FinanzasFormato.eur(r.resumen.ahorro.valor))
                }
            } else {
                EstadoVacio(icono: "eurosign.circle", titulo: "Aún no hay movimientos",
                            detalle: "Importa un extracto en el panel y aquí verás el mes.")
                    .tarjeta()
            }
        } else if m.errores["resumen"] == nil && m.cargado {
            EstadoVacio(icono: "eurosign.circle", titulo: "Sin datos").tarjeta()
        }
        analisis
        if let r = m.resumen, !r.presupuesto.isEmpty {
            seccion("Presupuesto de este mes") {
                ForEach(r.presupuesto) { p in
                    barra(nombre: FinanzasNombre.corto(p.cuenta), valor: p.gastado.valor, total: p.presupuesto.valor,
                          detalle: "\(FinanzasFormato.eur(p.gastado.valor)) de \(FinanzasFormato.eur(p.presupuesto.valor))", mala: p.excedido)
                }
            }
        }
        if let e = m.errores["anual"] { BannerError(mensaje: e) { Task { await m.cargar() } } }
        if let a = m.anual {
            let cats = Array(a.categoriasOrdenadas.prefix(8))
            if !cats.isEmpty {
                seccion("Gastos del año por categoría") {
                    let maximo = cats.first?.valor ?? 1
                    ForEach(cats) { c in
                        barra(nombre: FinanzasNombre.corto(c.nombre), valor: c.valor, total: maximo, detalle: FinanzasFormato.eur(c.valor), mala: false)
                    }
                }
            }
            if !a.meses.isEmpty {
                seccion("Mes a mes", pie: "Sin Bizum, que va aparte porque gran parte es dinero compartido.") {
                    ForEach(a.meses) { mes in
                        VStack(alignment: .leading, spacing: 4) {
                            Text(FinanzasFormato.nombreMes(mes.mes)).font(.subheadline.weight(.semibold)).foregroundStyle(Calma.ink)
                            HStack {
                                datoMes("Ingresos", mes.ingresos.valor)
                                datoMes("Gastos", mes.gastos.valor)
                                datoMes("Bizum neto", mes.bizumNeto)
                            }
                        }
                        .frame(maxWidth: .infinity, alignment: .leading)
                    }
                }
            }
        }
    }

    private var analisis: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(alignment: .firstTextBaseline) {
                Label("Análisis de tus gastos", systemImage: "sparkles")
                    .font(.footnote.weight(.bold))
                    .textCase(.uppercase)
                    .foregroundStyle(Calma.ink)
                Spacer()
                Button(m.analisisPedido ? "Analizando…" : "Actualizar") { Task { await m.pedirAnalisis() } }
                    .font(.footnote.weight(.semibold))
                    .foregroundStyle(Calma.accInk)
                    .frame(minHeight: 44)
                    .disabled(!app.esAdmin || m.analisisPedido)
            }
            if let e = m.errores["analisis"] {
                Text(e).font(.subheadline).foregroundStyle(Calma.bad)
            } else if let t = m.analisis?.texto, !t.isEmpty {
                if let f = m.analisis?.fecha, f.count >= 10 {
                    Text("Del agente de finanzas · \(Formato.fechaCorta(String(f.prefix(10))))")
                        .font(.caption).foregroundStyle(Calma.t2)
                }
                Text(markdown(t)).font(.subheadline).foregroundStyle(Calma.ink)
            } else {
                Text("Pulsa «Actualizar» para que el agente analice tus gastos.").font(.subheadline).foregroundStyle(Calma.t2)
            }
            if m.analisisPedido {
                Text("Tarda un poco. Tira hacia abajo para ver el resultado cuando esté.").font(.caption).foregroundStyle(Calma.t2)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta(Calma.accSoft)
    }

    // MARK: Movimientos

    @ViewBuilder
    private var movimientos: some View {
        if let e = m.errores["movimientos"] { BannerError(mensaje: e) { Task { await m.cargar() } } }
        if !m.pendientes.isEmpty {
            seccion("Por revisar (\(m.pendientes.count))", pie: "No cuentan en los totales hasta que los categorices.") {
                Toggle("Recordar para este comercio", isOn: $recordar)
                    .font(.subheadline)
                    .tint(Calma.acc)
                    .frame(minHeight: 44)
                ForEach(m.pendientes) { a in
                    HStack(alignment: .center, spacing: 10) {
                        VStack(alignment: .leading, spacing: 2) {
                            Text(a.descripcion).font(.subheadline).foregroundStyle(Calma.ink).lineLimit(2)
                            Text("\(Formato.fechaCorta(a.fecha)) · \(a.lineaDeBanco.map { FinanzasFormato.eur($0.importe.valor) } ?? "")")
                                .font(.caption).foregroundStyle(Calma.t2)
                        }
                        Spacer(minLength: 8)
                        Menu {
                            ForEach(m.destinos) { c in
                                Button(FinanzasNombre.corto(c.name)) {
                                    Task { await m.categorizar(a, en: c.name, recordar: recordar) }
                                }
                            }
                        } label: {
                            Text("Categoría…")
                                .font(.subheadline.weight(.semibold))
                                .foregroundStyle(Calma.accInk)
                                .padding(.horizontal, 12)
                                .frame(minHeight: 44)
                        }
                        .disabled(!app.esAdmin || m.ocupado)
                    }
                    .frame(maxWidth: .infinity, alignment: .leading)
                }
            }
        }
        seccion("Últimos movimientos") {
            if m.movimientos.isEmpty && m.cargado && m.errores["movimientos"] == nil {
                Text("Sin movimientos todavía.").font(.subheadline).foregroundStyle(Calma.t2)
            }
            ForEach(m.movimientos) { a in
                HStack(spacing: 10) {
                    Text(Formato.fechaCorta(a.fecha))
                        .font(.caption).foregroundStyle(Calma.t2)
                        .frame(width: 52, alignment: .leading)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(a.descripcion).font(.subheadline).foregroundStyle(Calma.ink).lineLimit(2)
                        if a.pendiente { Text("Por revisar").font(.caption).foregroundStyle(Calma.warn) }
                    }
                    Spacer(minLength: 8)
                    if let l = a.lineaDeBanco {
                        Text(FinanzasFormato.eur(l.importe.valor))
                            .font(.subheadline.monospacedDigit())
                            .foregroundStyle(l.importe.valor > 0 ? Calma.accInk : Calma.ink)
                    }
                    if app.esAdmin && a.confirmado {
                        Menu {
                            Button(role: .destructive) { aRevertir = a } label: { Label("Revertir", systemImage: "arrow.uturn.backward") }
                        } label: {
                            Image(systemName: "ellipsis.circle")
                                .foregroundStyle(Calma.t2)
                                .frame(width: 44, height: 44)
                        }
                        .accessibilityLabel("Más opciones de \(a.descripcion)")
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
            }
        }
    }

    // MARK: Cuentas y ahorro

    @ViewBuilder
    private var cuentas: some View {
        if let e = m.errores["ahorro"] { BannerError(mensaje: e) { Task { await m.cargar() } } }
        if let s = m.ahorro {
            if let p = s.patrimonio {
                cifra("Patrimonio", FinanzasFormato.eur(p.valor))
            }
            seccion("Cuentas, ahorro e inversión",
                    pie: "Pon lo que tienes de verdad en cada sitio. El patrimonio aparece cuando todas las cuentas tienen su valor.") {
                let visibles = s.cuentas.filter { $0.cuenta != "asset:banco" || $0.saldo.valor != 0 }
                if visibles.isEmpty { Text("Aún no hay cuentas.").font(.subheadline).foregroundStyle(Calma.t2) }
                ForEach(visibles) { c in
                    HStack(alignment: .center, spacing: 10) {
                        VStack(alignment: .leading, spacing: 2) {
                            Text(FinanzasNombre.corto(c.cuenta)).font(.subheadline.weight(.semibold)).foregroundStyle(Calma.ink)
                            Text(c.dudosa ? "Sin valor real todavía" : (c.valorada.map { "Valor del \(Formato.fechaCorta($0))" } ?? "Sin movimientos"))
                                .font(.caption)
                                .foregroundStyle(c.dudosa ? Calma.warn : Calma.t2)
                        }
                        Spacer(minLength: 8)
                        Text(FinanzasFormato.eur(c.saldo.valor)).font(.subheadline.monospacedDigit()).foregroundStyle(Calma.ink)
                        Button("Valorar") { hoja = .valor(c) }
                            .font(.subheadline.weight(.semibold))
                            .foregroundStyle(Calma.accInk)
                            .frame(minHeight: 44)
                            .disabled(!app.esAdmin)
                    }
                    .frame(maxWidth: .infinity, alignment: .leading)
                }
            }
        }
        HStack(spacing: 10) {
            Button("Nueva cuenta de ahorro") { hoja = .ahorro }
                .buttonStyle(EstiloBotonSuave())
            Button("Nueva categoría") { hoja = .categoria }
                .buttonStyle(EstiloBotonSuave(tono: .neutro))
        }
        .disabled(!app.esAdmin)
    }

    // MARK: Piezas

    private func cifra(_ titulo: String, _ valor: String) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(titulo).font(.caption.weight(.semibold)).foregroundStyle(Calma.t2)
            Text(valor).font(.cifra(.title3)).foregroundStyle(Calma.ink).minimumScaleFactor(0.7).lineLimit(1)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta()
        .accessibilityElement(children: .combine)
    }

    private func datoMes(_ titulo: String, _ valor: Double) -> some View {
        VStack(alignment: .leading, spacing: 1) {
            Text(titulo).font(.caption2).foregroundStyle(Calma.t2)
            Text(FinanzasFormato.eur(valor)).font(.caption.monospacedDigit()).foregroundStyle(Calma.ink)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    private func barra(nombre: String, valor: Double, total: Double, detalle: String, mala: Bool) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text(nombre).font(.subheadline).foregroundStyle(Calma.ink).lineLimit(1)
                Spacer(minLength: 8)
                Text(detalle).font(.caption.monospacedDigit()).foregroundStyle(mala ? Calma.bad : Calma.t2)
            }
            ProgressView(value: min(max(valor, 0), max(total, 0.01)), total: max(total, 0.01))
                .tint(mala ? Calma.bad : Calma.acc)
        }
        .accessibilityElement(children: .combine)
    }

    private func seccion<C: View>(_ titulo: String, pie: String? = nil, @ViewBuilder _ contenido: () -> C) -> some View {
        VStack(alignment: .leading, spacing: 12) {
            Text(titulo)
                .font(.footnote.weight(.bold))
                .textCase(.uppercase)
                .foregroundStyle(Calma.ink)
                .accessibilityAddTraits(.isHeader)
            if let pie { Text(pie).font(.caption).foregroundStyle(Calma.t2) }
            contenido()
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta()
    }
}

// MARK: - Pestañas, hojas y formato

private enum FinanzasPestana: String, CaseIterable, Identifiable {
    case resumen, movimientos, presupuesto, cuentas
    var id: String { rawValue }
    var titulo: String {
        switch self {
        case .resumen: return "Resumen"
        case .movimientos: return "Movimientos"
        case .presupuesto: return "Presupuesto"
        case .cuentas: return "Cuentas y ahorro"
        }
    }
}

private enum FinanzasHoja: Identifiable {
    case valor(FinanzasAhorroCuenta)
    case ahorro
    case categoria

    var id: String {
        switch self {
        case .valor(let c): return "valor-\(c.cuenta)"
        case .ahorro: return "ahorro"
        case .categoria: return "categoria"
        }
    }
}

enum FinanzasFormato {
    private static let formateador: NumberFormatter = {
        let f = NumberFormatter()
        f.locale = Locale(identifier: "es_ES")
        f.numberStyle = .decimal
        f.minimumFractionDigits = 2
        f.maximumFractionDigits = 2
        return f
    }()

    /// «1.234,50 €».
    static func eur(_ v: Double) -> String {
        (formateador.string(from: NSNumber(value: v)) ?? String(v)) + " €"
    }

    /// «dic 2026» a partir de «2026-12».
    static func nombreMes(_ clave: String) -> String {
        let meses = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"]
        let partes = clave.split(separator: "-")
        guard partes.count >= 2, let n = Int(partes[1]), n >= 1, n <= 12 else { return clave }
        return "\(meses[n - 1]) \(partes[0])"
    }
}

/// Crear una cuenta de ahorro o una categoría, o poner el valor de hoy de una cuenta.
private struct FinanzasFormularioHoja: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    let hoja: FinanzasHoja
    let m: FinanzasModel
    @State private var texto = ""
    @State private var tipo = "expense"
    @State private var guardando = false

    private var titulo: String {
        switch hoja {
        case .valor(let c): return FinanzasNombre.corto(c.cuenta)
        case .ahorro: return "Nueva cuenta de ahorro"
        case .categoria: return "Nueva categoría"
        }
    }

    private var valido: Bool {
        let t = texto.trimmingCharacters(in: .whitespacesAndNewlines)
        if case .valor = hoja { return Formato.leerNumero(t) != nil }
        return t.count >= 2
    }

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    switch hoja {
                    case .valor:
                        TextField("Valor de hoy (€)", text: $texto).campoDecimal()
                    case .ahorro:
                        TextField("fondo, broker, efectivo…", text: $texto)
                    case .categoria:
                        TextField("mascotas, regalos…", text: $texto)
                        Picker("Tipo", selection: $tipo) {
                            Text("Gastos").tag("expense")
                            Text("Ingresos").tag("income")
                        }
                    }
                } footer: {
                    if case .valor = hoja {
                        Text("Lo que vale esa cuenta ahora. La diferencia queda como un asiento que se puede revertir.")
                    }
                }
                if let e = m.errorAccion { Section { Text(e).foregroundStyle(Calma.bad) } }
            }
            .navigationTitle(titulo)
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Guardar") { Task { await guardar() } }
                        .disabled(guardando || !valido || !app.esAdmin)
                }
            }
        }
        .hojaMediaOGrande()
        .tamanoDeHoja(ancho: 420, alto: 280)
    }

    private func guardar() async {
        guardando = true
        defer { guardando = false }
        let t = texto.trimmingCharacters(in: .whitespacesAndNewlines)
        let ok: Bool
        switch hoja {
        case .valor(let c):
            guard let v = Formato.leerNumero(t) else { return }
            ok = await m.valorar(c.cuenta, valor: v)
        case .ahorro:
            ok = await m.crearCuenta(nombre: t, tipo: "asset")
        case .categoria:
            ok = await m.crearCuenta(nombre: t, tipo: tipo)
        }
        if ok { dismiss() }
    }
}

/// El presupuesto mensual: la media de los tres últimos meses de cada categoría y su límite editable.
private struct FinanzasPresupuestoEditor: View {
    @Environment(AppModel.self) private var app
    let m: FinanzasModel
    @State private var valores: [String: String] = [:]

    private func original(_ f: FinanzasPlanFila) -> Double { f.presupuesto?.valor ?? 0 }

    private func texto(_ f: FinanzasPlanFila) -> String {
        if let v = valores[f.cuenta] { return v }
        if let p = f.presupuesto { return Formato.numero(p.valor, decimales: 2) }
        return ""
    }

    private var cambiadas: [(cuenta: String, importe: Double)] {
        m.plan.compactMap { f -> (cuenta: String, importe: Double)? in
            guard let v = valores[f.cuenta] else { return nil }
            let n = Formato.leerNumero(v) ?? 0
            return n != original(f) ? (cuenta: f.cuenta, importe: n) : nil
        }
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("Presupuesto mensual")
                .font(.footnote.weight(.bold))
                .textCase(.uppercase)
                .foregroundStyle(Calma.ink)
                .accessibilityAddTraits(.isHeader)
            Text("Cada límite sigue vigente los meses siguientes hasta que lo cambies.")
                .font(.caption).foregroundStyle(Calma.t2)
            if let e = m.errores["plan"] {
                BannerError(mensaje: e) { Task { await m.cargar() } }
            } else if m.plan.isEmpty && m.cargado {
                Text("Aún no hay gastos con los que calcular.").font(.subheadline).foregroundStyle(Calma.t2)
            }
            ForEach(m.plan) { f in
                HStack(spacing: 10) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text(FinanzasNombre.corto(f.cuenta)).font(.subheadline).foregroundStyle(Calma.ink).lineLimit(1)
                        Text("Media 3 meses: \(FinanzasFormato.eur(f.media.valor))").font(.caption).foregroundStyle(Calma.t2)
                    }
                    Spacer(minLength: 8)
                    TextField("Límite", text: Binding(get: { texto(f) }, set: { valores[f.cuenta] = $0 }))
                        .campoDecimal()
                        .multilineTextAlignment(.trailing)
                        .frame(width: 90, height: 44)
                        .disabled(!app.esAdmin)
                        .accessibilityLabel("Límite de \(FinanzasNombre.corto(f.cuenta))")
                }
            }
            if !m.plan.isEmpty {
                HStack(spacing: 10) {
                    Button("Rellenar vacíos con la media") {
                        for f in m.plan where f.presupuesto == nil {
                            valores[f.cuenta] = String(Int(f.media.valor.rounded(.up)))
                        }
                    }
                    .buttonStyle(EstiloBotonSuave(tono: .neutro))
                    Button("Guardar\(cambiadas.isEmpty ? "" : " (\(cambiadas.count))")") {
                        let c = cambiadas
                        Task {
                            if await m.fijarPresupuestos(c) { valores = [:] }
                        }
                    }
                    .buttonStyle(EstiloBotonSuave())
                    .disabled(cambiadas.isEmpty || m.ocupado)
                }
                .disabled(!app.esAdmin)
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta()
        .botonListoEnElTeclado()
    }
}
