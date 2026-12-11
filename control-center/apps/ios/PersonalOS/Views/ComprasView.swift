import SwiftUI
import PersonalOSKit

/// Compras con pantalla propia: lo que quieres comprar, en carpetas. Las fotos se ven; subir una foto nueva se hace en el panel.
struct ComprasView: View {
    @Environment(AppModel.self) private var app
    @State private var m = ComprasModel()
    @State private var elegida: Int?
    @State private var estado = "pendiente"
    @State private var orden: ComprasOrden = .prioridad
    @State private var conSubcarpetas = true
    @State private var hoja: ComprasHoja?
    @State private var comprada: ComprasCosa?

    private static let estados = ["pendiente", "comprado", "descartado"]

    private func tituloDeEstado(_ e: String) -> String {
        switch e {
        case "comprado": return "Comprado"
        case "descartado": return "Descartado"
        default: return "Pendiente"
        }
    }

    private var tituloDeCarpeta: String {
        guard let a = actual else { return "Todo" }
        let icono = a.icono.isEmpty ? "" : a.icono + " "
        return icono + a.ruta.joined(separator: " / ")
    }

    /// Si la carpeta elegida desaparece (borrada o movida), se vuelve a «Todo».
    private var actual: ComprasCarpeta? { m.carpeta(elegida) }

    private var enCarpeta: [ComprasCosa] {
        guard let a = actual else { return m.cosas }
        if conSubcarpetas {
            let ids = ComprasLista.idsDentro(m.carpetas, de: a.id)
            return m.cosas.filter { ids.contains($0.carpetaId) }
        }
        return m.cosas.filter { $0.carpetaId == a.id }
    }

    private func cuenta(_ e: String) -> Int { enCarpeta.filter { $0.estado == e }.count }

    var body: some View {
        let visibles = ComprasLista.ordenar(enCarpeta, estado: estado, por: orden)
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                if !app.esAdmin {
                    Label("Tu cuenta solo puede ver las compras. Para cambiarlas hace falta una cuenta de administrador.",
                          systemImage: "lock")
                        .font(.footnote)
                        .foregroundStyle(Calma.t2)
                }
                if let e = m.error { BannerError(mensaje: e) { Task { await m.cargar() } } }
                if let e = m.errorAccion { BannerError(mensaje: e) }
                if m.carpetas.isEmpty && m.cargado {
                    EstadoVacio(icono: "bag", titulo: "Aún no hay carpetas",
                                detalle: "Crea una carpeta para empezar: Ropa, Muebles, una afición… Dentro puedes hacer subcarpetas.")
                        .tarjeta()
                    Button("Crear la primera carpeta") { hoja = .carpeta(nil, padre: nil) }
                        .buttonStyle(EstiloBotonPrincipal())
                        .disabled(!app.esAdmin)
                }
                if !m.carpetas.isEmpty {
                    selectorDeCarpeta
                    resumen
                    if let c = comprada { avisoDeCompra(c) }
                    filtros
                    if visibles.isEmpty {
                        Text(estado == "pendiente" ? "Nada pendiente aquí. Pulsa + para apuntar algo."
                             : estado == "comprado" ? "Aún no has comprado nada de aquí." : "Nada descartado.")
                            .font(.subheadline)
                            .foregroundStyle(Calma.t2)
                            .frame(maxWidth: .infinity)
                            .padding(.vertical, 24)
                    } else {
                        VStack(spacing: 0) {
                            ForEach(visibles) { c in
                                FilaCosaCompras(cosa: c, ruta: c.carpetaId != actual?.id ? m.carpeta(c.carpetaId)?.ruta.joined(separator: " / ") : nil,
                                                onAbrir: { hoja = .cosa(c) },
                                                onEstado: { nuevo in
                                                    Task {
                                                        let ok = await m.cambiarEstado(c, a: nuevo)
                                                        if ok { comprada = nuevo == "comprado" ? c : nil }
                                                    }
                                                })
                                if c.id != visibles.last?.id { Divider().overlay(Calma.line) }
                            }
                        }
                        .tarjeta()
                    }
                }
                NavigationLink {
                    PanelWebView(ruta: "/compras/", titulo: "Compras")
                } label: {
                    Label("Subir fotos y ordenar a mano en el panel", systemImage: "safari")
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
        .navigationTitle("Compras")
        .tituloEnLinea()
        .toolbar {
            ToolbarItem(placement: .barraDerecha) {
                Button { hoja = .cosa(nil) } label: { Label("Añadir", systemImage: "plus") }
                    .disabled(!app.esAdmin || m.carpetas.isEmpty)
            }
        }
        .refreshable { await m.cargar() }
        .overlay {
            if m.cargando && !m.cargado { ProgressView() }
        }
        .sheet(item: $hoja) { h in
            switch h {
            case .cosa(let c):
                ComprasCosaHoja(m: m, cosa: c, carpetaInicial: actual?.id)
            case .carpeta(let c, let padre):
                ComprasCarpetaHoja(m: m, carpeta: c, padreInicial: padre) { borrada in
                    if borrada, elegida == c?.id { elegida = nil }
                }
            }
        }
        .task(id: app.conectado) {
            m.app = app
            await m.cargar()
        }
    }

    // MARK: Piezas

    private var selectorDeCarpeta: some View {
        HStack(spacing: 10) {
            Menu {
                Button("Todo") { elegida = nil }
                ForEach(m.carpetas) { c in
                    Button(String(repeating: "– ", count: c.nivel) + (c.icono.isEmpty ? "" : c.icono + " ") + c.nombre) { elegida = c.id }
                }
            } label: {
                HStack(spacing: 8) {
                    Image(systemName: "folder")
                    Text(tituloDeCarpeta)
                        .lineLimit(1)
                    Spacer(minLength: 4)
                    Image(systemName: "chevron.up.chevron.down").font(.caption)
                }
                .font(.subheadline.weight(.semibold))
                .foregroundStyle(Calma.ink)
                .padding(.horizontal, 14)
                .frame(minHeight: 44)
                .background(Calma.fill, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
            }
            Menu {
                Button { hoja = .carpeta(nil, padre: nil) } label: { Label("Nueva carpeta", systemImage: "folder.badge.plus") }
                if let a = actual {
                    Button { hoja = .carpeta(nil, padre: a.id) } label: { Label("Nueva subcarpeta de «\(a.nombre)»", systemImage: "folder.badge.plus") }
                    Button { hoja = .carpeta(a, padre: nil) } label: { Label("Editar «\(a.nombre)»", systemImage: "pencil") }
                }
            } label: {
                Image(systemName: "folder.badge.gearshape")
                    .foregroundStyle(Calma.accInk)
                    .frame(width: 44, height: 44)
                    .background(Calma.accSoft, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
            }
            .disabled(!app.esAdmin)
            .accessibilityLabel("Carpetas")
        }
    }

    private var resumen: some View {
        let pendientes = enCarpeta.filter { $0.estado == "pendiente" }
        let total = actual?.totalPendiente ?? m.totalGlobal
        let n = actual?.pendientes ?? pendientes.count
        let sinPrecio = actual?.sinPrecio ?? pendientes.filter { $0.total == nil }.count
        return VStack(alignment: .leading, spacing: 4) {
            Text(ComprasFormato.totales(total).isEmpty ? ComprasFormato.dinero(0) : ComprasFormato.totales(total))
                .font(.cifra(.title2))
                .foregroundStyle(Calma.ink)
            Text("pendiente en \(n) cosa\(n == 1 ? "" : "s")" + (sinPrecio > 0 ? " · \(sinPrecio) sin precio (el total se queda corto)" : ""))
                .font(.footnote)
                .foregroundStyle(Calma.t2)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .tarjeta()
        .accessibilityElement(children: .combine)
    }

    private func avisoDeCompra(_ c: ComprasCosa) -> some View {
        HStack(spacing: 8) {
            Image(systemName: "checkmark.circle.fill").foregroundStyle(Calma.acc)
            Text("«\(c.nombre)» pasa a Comprado.").font(.subheadline).foregroundStyle(Calma.ink)
            Spacer(minLength: 4)
            Button("Poner lo que pagué") {
                hoja = .cosa(c)
                comprada = nil
            }
            .font(.subheadline.weight(.semibold))
            .foregroundStyle(Calma.accInk)
            Button { comprada = nil } label: { Image(systemName: "xmark").foregroundStyle(Calma.t2).frame(width: 44, height: 44) }
                .accessibilityLabel("Cerrar")
        }
        .padding(.leading, 14)
        .background(Calma.accSoft, in: RoundedRectangle(cornerRadius: Calma.rSm, style: .continuous))
    }

    private var filtros: some View {
        VStack(alignment: .leading, spacing: 10) {
            ScrollView(.horizontal, showsIndicators: false) {
                HStack(spacing: 8) {
                    ForEach(Self.estados, id: \.self) { clave in
                        let activo = estado == clave
                        Button { estado = clave } label: {
                            Text("\(tituloDeEstado(clave)) \(cuenta(clave))")
                                .font(.subheadline.weight(.semibold))
                                .foregroundStyle(activo ? Calma.accInk : Calma.t2)
                                .padding(.horizontal, 14)
                                .frame(minHeight: 40)
                                .background(activo ? Calma.accSoft : Calma.fill, in: Capsule())
                        }
                        .buttonStyle(.plain)
                        .accessibilityAddTraits(activo ? .isSelected : [])
                    }
                }
            }
            HStack {
                if let a = actual, a.subcarpetas > 0 {
                    Toggle("Con subcarpetas", isOn: $conSubcarpetas)
                        .font(.footnote)
                        .tint(Calma.acc)
                        .fixedSize()
                }
                Spacer()
                Picker("Ordenar", selection: $orden) {
                    ForEach(ComprasOrden.allCases) { o in Text(o.titulo).tag(o) }
                }
                .pickerStyle(.menu)
                .tint(Calma.accInk)
            }
        }
    }
}

// MARK: - Fila

private struct FilaCosaCompras: View {
    @Environment(AppModel.self) private var app
    let cosa: ComprasCosa
    let ruta: String?
    let onAbrir: () -> Void
    let onEstado: (String) -> Void

    private var pendiente: Bool { cosa.estado == "pendiente" }

    private var precio: String {
        if cosa.estado == "comprado", let p = cosa.pagado { return ComprasFormato.dinero(p, moneda: cosa.moneda) }
        if let t = cosa.total { return ComprasFormato.dinero(t, moneda: cosa.moneda) }
        return "Sin precio"
    }

    private var detalle: String {
        var partes: [String] = []
        if !cosa.variante.isEmpty { partes.append(cosa.variante) }
        if cosa.cantidad > 1 { partes.append("×\(cosa.cantidad)") }
        if !cosa.tienda.isEmpty { partes.append(cosa.tienda) }
        return partes.joined(separator: " · ")
    }

    var body: some View {
        HStack(spacing: 12) {
            Button(action: onAbrir) {
                HStack(spacing: 12) {
                    OcioImagenRemota(clave: cosa.imagen.isEmpty ? "" : "compras-\(cosa.imagen)", icono: "bag", llenar: false) { c in
                        try await c.comprasImagen(cosa.imagen)
                    }
                    .frame(width: 56, height: 56)
                    .background(Color.white, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
                    .clipShape(RoundedRectangle(cornerRadius: 10, style: .continuous))

                    VStack(alignment: .leading, spacing: 3) {
                        Text(cosa.nombre)
                            .font(.subheadline.weight(.semibold))
                            .foregroundStyle(pendiente ? Calma.ink : Calma.t2)
                            .multilineTextAlignment(.leading)
                            .lineLimit(2)
                        if !detalle.isEmpty { Text(detalle).font(.caption).foregroundStyle(Calma.t2).lineLimit(1) }
                        if let r = ruta { Text(r).font(.caption2).foregroundStyle(Calma.t3).lineLimit(1) }
                        HStack(spacing: 8) {
                            Text(precio)
                                .font(.subheadline.monospacedDigit())
                                .foregroundStyle(cosa.total == nil && cosa.pagado == nil ? Calma.t2 : Calma.ink)
                            if cosa.prioridad == "alta" && pendiente { Pastilla(texto: "La quiero ya", tono: .bad) }
                            if cosa.prioridad == "baja" && pendiente { Pastilla(texto: "Algún día") }
                        }
                    }
                    Spacer(minLength: 0)
                }
                .frame(minHeight: 56)
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .accessibilityHint("Toca para ver o editar")

            if let u = URL(string: cosa.enlace), !cosa.enlace.isEmpty, u.scheme == "https" || u.scheme == "http" {
                Link(destination: u) {
                    Image(systemName: "arrow.up.right.square").foregroundStyle(Calma.t2).frame(width: 40, height: 44)
                }
                .accessibilityLabel("Ver \(cosa.nombre) en la tienda")
            }
            Button {
                onEstado(pendiente ? "comprado" : "pendiente")
            } label: {
                Image(systemName: pendiente ? "checkmark.circle" : "arrow.uturn.backward.circle")
                    .font(.title3)
                    .foregroundStyle(Calma.accInk)
                    .frame(width: 44, height: 44)
            }
            .buttonStyle(.plain)
            .disabled(!app.esAdmin)
            .accessibilityLabel(pendiente ? "Marcar «\(cosa.nombre)» como comprado" : "Volver a pendiente «\(cosa.nombre)»")
        }
        .padding(.vertical, 8)
    }
}

// MARK: - Hojas

private enum ComprasHoja: Identifiable {
    case cosa(ComprasCosa?)
    case carpeta(ComprasCarpeta?, padre: Int?)

    var id: String {
        switch self {
        case .cosa(let c): return "cosa-\(c?.id ?? 0)"
        case .carpeta(let c, let p): return "carpeta-\(c?.id ?? 0)-\(p ?? 0)"
        }
    }
}

private func etiquetaDeCarpeta(_ c: ComprasCarpeta) -> String {
    String(repeating: "– ", count: c.nivel) + (c.icono.isEmpty ? "" : c.icono + " ") + c.nombre
}

private struct ComprasCosaHoja: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    let m: ComprasModel
    let cosa: ComprasCosa?
    @State private var enlace: String
    @State private var nombre: String
    @State private var carpetaId: Int
    @State private var precio: String
    @State private var moneda: String
    @State private var cantidad: Int
    @State private var prioridad: String
    @State private var variante: String
    @State private var tienda: String
    @State private var nota: String
    @State private var imagen: String
    @State private var estado: String
    @State private var pagado: String
    @State private var compradoEl: Date
    @State private var leyendo = false
    @State private var aviso: String?
    @State private var borrando = false

    init(m: ComprasModel, cosa: ComprasCosa?, carpetaInicial: Int?) {
        self.m = m
        self.cosa = cosa
        _enlace = State(initialValue: cosa?.enlace ?? "")
        _nombre = State(initialValue: cosa?.nombre ?? "")
        _carpetaId = State(initialValue: cosa?.carpetaId ?? carpetaInicial ?? m.carpetas.first?.id ?? 0)
        _precio = State(initialValue: cosa?.precio.map { Formato.numero($0, decimales: 2) } ?? "")
        _moneda = State(initialValue: cosa?.moneda ?? "EUR")
        _cantidad = State(initialValue: cosa?.cantidad ?? 1)
        _prioridad = State(initialValue: cosa?.prioridad ?? "normal")
        _variante = State(initialValue: cosa?.variante ?? "")
        _tienda = State(initialValue: cosa?.tienda ?? "")
        _nota = State(initialValue: cosa?.nota ?? "")
        _imagen = State(initialValue: cosa?.imagen ?? "")
        _estado = State(initialValue: cosa?.estado ?? "pendiente")
        _pagado = State(initialValue: cosa?.pagado.map { Formato.numero($0, decimales: 2) } ?? "")
        _compradoEl = State(initialValue: cosa?.compradoEl.flatMap { PODate.dia($0) } ?? Date())
    }

    private var valido: Bool {
        !nombre.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty && m.carpeta(carpetaId) != nil
    }

    var body: some View {
        NavigationStack {
            Form {
                Section("Enlace") {
                    TextField("https://…", text: $enlace).campoDireccion()
                    if cosa == nil || !enlace.isEmpty {
                        Button {
                            Task { await leer() }
                        } label: {
                            if leyendo { ProgressView() } else { Label("Rellenar desde el enlace", systemImage: "wand.and.stars") }
                        }
                        .disabled(leyendo || !enlace.lowercased().hasPrefix("http") || !app.esAdmin)
                    }
                    if let a = aviso { Text(a).font(.footnote).foregroundStyle(Calma.t2) }
                }
                Section {
                    TextField("Qué es", text: $nombre)
                    Picker("Carpeta", selection: $carpetaId) {
                        ForEach(m.carpetas) { c in Text(etiquetaDeCarpeta(c)).tag(c.id) }
                    }
                    if !imagen.isEmpty {
                        HStack {
                            OcioImagenRemota(clave: "compras-\(imagen)", icono: "bag", llenar: false) { c in
                                try await c.comprasImagen(imagen)
                            }
                            .frame(width: 72, height: 72)
                            .background(Color.white)
                            .clipShape(RoundedRectangle(cornerRadius: 10, style: .continuous))
                            Spacer()
                            Button("Quitar foto", role: .destructive) { imagen = "" }
                        }
                    }
                }
                Section {
                    HStack {
                        TextField("Precio (unidad)", text: $precio).campoDecimal()
                        TextField("Moneda", text: $moneda)
                            .frame(width: 56)
                            .multilineTextAlignment(.trailing)
                    }
                    Stepper("Cantidad: \(cantidad)", value: $cantidad, in: 1...999)
                    Picker("Prioridad", selection: $prioridad) {
                        Text("La quiero ya").tag("alta")
                        Text("Normal").tag("normal")
                        Text("Algún día").tag("baja")
                    }
                    TextField("Talla, color o modelo", text: $variante)
                    TextField("Tienda", text: $tienda)
                }
                if cosa != nil {
                    Section {
                        Picker("Estado", selection: $estado) {
                            Text("Pendiente").tag("pendiente")
                            Text("Comprado").tag("comprado")
                            Text("Descartado").tag("descartado")
                        }
                        if estado == "comprado" {
                            TextField("Pagado (total)", text: $pagado).campoDecimal()
                            DatePicker("Comprado el", selection: $compradoEl, displayedComponents: .date)
                                .environment(\.locale, Locale(identifier: "es_ES"))
                        }
                    }
                }
                Section("Notas") {
                    TextField("Para qué, alternativas, esperar a rebajas…", text: $nota, axis: .vertical).lineLimit(1...5)
                }
                if let e = m.errorAccion { Section { Text(e).foregroundStyle(Calma.bad) } }
                if cosa != nil {
                    Section {
                        Button("Borrar", role: .destructive) { borrando = true }
                            .disabled(!app.esAdmin)
                    }
                }
            }
            .navigationTitle(cosa == nil ? "Añadir a la lista" : "Cosa")
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Guardar") { Task { await guardar() } }
                        .disabled(m.ocupado || leyendo || !valido || !app.esAdmin)
                }
            }
            .confirmationDialog("¿Borrar esta cosa?", isPresented: $borrando, titleVisibility: .visible) {
                Button("Sí, borrar", role: .destructive) {
                    if let c = cosa {
                        Task { if await m.borrarCosa(c) { dismiss() } }
                    }
                }
                Button("Cancelar", role: .cancel) {}
            }
        }
        .hojaMediaOGrande()
        .tamanoDeHoja(ancho: 480, alto: 620)
    }

    private func leer() async {
        leyendo = true
        defer { leyendo = false }
        aviso = nil
        guard let d = await m.leerEnlace(enlace.trimmingCharacters(in: .whitespacesAndNewlines)) else { return }
        if nombre.isEmpty { nombre = d.nombre }
        if tienda.isEmpty { tienda = d.tienda }
        if !d.imagen.isEmpty { imagen = d.imagen }
        if precio.isEmpty, let p = d.precio {
            precio = Formato.numero(p, decimales: 2)
            if !d.moneda.isEmpty { moneda = d.moneda }
        }
        var falta: [String] = []
        if d.nombre.isEmpty { falta.append("el nombre") }
        if d.precio == nil { falta.append("el precio") }
        if d.imagen.isEmpty { falta.append("la imagen") }
        if !falta.isEmpty { aviso = "La tienda no da \(falta.joined(separator: ", ")): ponlo a mano." }
    }

    private func guardar() async {
        let mon = moneda.trimmingCharacters(in: .whitespaces).uppercased()
        var f = ComprasCosaForm(
            carpetaId: carpetaId,
            nombre: nombre.trimmingCharacters(in: .whitespacesAndNewlines),
            enlace: enlace.trimmingCharacters(in: .whitespacesAndNewlines),
            tienda: tienda.trimmingCharacters(in: .whitespacesAndNewlines),
            precio: Formato.leerNumero(precio),
            moneda: mon.count == 3 ? mon : "EUR",
            cantidad: cantidad,
            variante: variante.trimmingCharacters(in: .whitespacesAndNewlines),
            prioridad: prioridad,
            nota: nota,
            imagen: imagen)
        if cosa != nil {
            f.estado = estado
            if estado == "comprado" {
                f.pagado = Formato.leerNumero(pagado)
                f.compradoEl = PODate.claveDia(compradoEl)
            }
        }
        if await m.guardarCosa(id: cosa?.id, f) { dismiss() }
    }
}

private struct ComprasCarpetaHoja: View {
    @Environment(AppModel.self) private var app
    @Environment(\.dismiss) private var dismiss
    let m: ComprasModel
    let carpeta: ComprasCarpeta?
    let alTerminar: (Bool) -> Void
    @State private var nombre: String
    @State private var icono: String
    @State private var color: String
    @State private var padreId: Int
    @State private var borrando = false
    @State private var destino = 0
    @State private var confirmaTodo = false

    private static let iconos = ["🛍️", "👕", "👟", "🏋️", "🎯", "🪖", "🛋️", "🪴", "💻", "🎧", "📚", "🎁", "🧴", "🚲"]
    private static let colores = ["", "rojo", "naranja", "ambar", "verde", "azul", "violeta", "rosa"]

    private static func nombreDeColor(_ c: String) -> String {
        switch c {
        case "rojo": return "Rojo"
        case "naranja": return "Naranja"
        case "ambar": return "Ámbar"
        case "verde": return "Verde"
        case "azul": return "Azul"
        case "violeta": return "Violeta"
        case "rosa": return "Rosa"
        default: return "Sin color"
        }
    }

    init(m: ComprasModel, carpeta: ComprasCarpeta?, padreInicial: Int?, alTerminar: @escaping (Bool) -> Void) {
        self.m = m
        self.carpeta = carpeta
        self.alTerminar = alTerminar
        _nombre = State(initialValue: carpeta?.nombre ?? "")
        _icono = State(initialValue: carpeta?.icono ?? "")
        _color = State(initialValue: carpeta?.color ?? "")
        // 0 = arriba del todo.
        _padreId = State(initialValue: carpeta != nil ? (carpeta?.padreId ?? 0) : (padreInicial ?? 0))
    }

    private var conContenido: Bool { (carpeta?.cosas ?? 0) > 0 || (carpeta?.subcarpetas ?? 0) > 0 }

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    TextField("Ropa, Airsoft, Muebles…", text: $nombre)
                    Picker("Dentro de", selection: $padreId) {
                        Text("Arriba del todo").tag(0)
                        ForEach(ComprasLista.destinos(m.carpetas, excluir: carpeta?.id)) { c in Text(etiquetaDeCarpeta(c)).tag(c.id) }
                    }
                }
                Section("Icono") {
                    ScrollView(.horizontal, showsIndicators: false) {
                        HStack(spacing: 8) {
                            Button { icono = "" } label: {
                                Image(systemName: "folder").frame(width: 40, height: 40)
                                    .background(icono.isEmpty ? Calma.accSoft : Calma.fill, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
                            }
                            .buttonStyle(.plain)
                            .accessibilityLabel("Sin icono")
                            ForEach(Self.iconos, id: \.self) { i in
                                Button { icono = i } label: {
                                    Text(i).frame(width: 40, height: 40)
                                        .background(icono == i ? Calma.accSoft : Calma.fill, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
                                }
                                .buttonStyle(.plain)
                                .accessibilityLabel("Icono \(i)")
                            }
                        }
                    }
                    Picker("Color", selection: $color) {
                        ForEach(Self.colores, id: \.self) { c in Text(Self.nombreDeColor(c)).tag(c) }
                    }
                }
                if let e = m.errorAccion { Section { Text(e).foregroundStyle(Calma.bad) } }
                if let c = carpeta {
                    Section {
                        if !borrando {
                            Button("Borrar carpeta…", role: .destructive) { borrando = true }
                                .disabled(!app.esAdmin)
                        } else if conContenido {
                            Text("Tiene \(c.cosas) cosa\(c.cosas == 1 ? "" : "s") y \(c.subcarpetas) subcarpeta\(c.subcarpetas == 1 ? "" : "s"). ¿Qué hago con ellas?")
                                .font(.subheadline)
                            Picker("Mover a", selection: $destino) {
                                Text("Elige una carpeta").tag(0)
                                ForEach(ComprasLista.destinos(m.carpetas, excluir: c.id)) { d in Text(etiquetaDeCarpeta(d)).tag(d.id) }
                            }
                            Button("Mover y borrar la carpeta") {
                                Task { if await m.borrarCarpeta(c.id, moverA: destino, borrarTodo: false) { alTerminar(true); dismiss() } }
                            }
                            .disabled(destino == 0 || m.ocupado)
                            Button("Borrar la carpeta con todo lo que tiene", role: .destructive) { confirmaTodo = true }
                                .disabled(m.ocupado)
                        } else {
                            Button("Sí, borrar la carpeta", role: .destructive) {
                                Task { if await m.borrarCarpeta(c.id, moverA: nil, borrarTodo: false) { alTerminar(true); dismiss() } }
                            }
                            .disabled(m.ocupado)
                        }
                    }
                }
            }
            .navigationTitle(carpeta.map { $0.nombre } ?? "Nueva carpeta")
            .tituloEnLinea()
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Cancelar") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button("Guardar") { Task { await guardar() } }
                        .disabled(m.ocupado || nombre.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty || !app.esAdmin)
                }
            }
            .confirmationDialog("¿Borrar la carpeta con todo lo que tiene?", isPresented: $confirmaTodo, titleVisibility: .visible) {
                Button("Sí, borrarlo todo", role: .destructive) {
                    if let c = carpeta {
                        Task { if await m.borrarCarpeta(c.id, moverA: nil, borrarTodo: true) { alTerminar(true); dismiss() } }
                    }
                }
                Button("Cancelar", role: .cancel) {}
            } message: {
                Text("No se puede deshacer.")
            }
        }
        .hojaMediaOGrande()
        .tamanoDeHoja(ancho: 460, alto: 520)
    }

    private func guardar() async {
        let ok = await m.guardarCarpeta(id: carpeta?.id, nombre: nombre, padreId: padreId == 0 ? nil : padreId, icono: icono, color: color)
        if ok { alTerminar(false); dismiss() }
    }
}
