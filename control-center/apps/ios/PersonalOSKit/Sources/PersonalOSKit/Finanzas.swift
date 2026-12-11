import Foundation

// Finanzas: los JSON son los de `/api/v1/finance/…` (backend/app/modules/finance.py). Los importes llegan como texto
// («1234.50», `money()` del servidor); aquí se aceptan también como número.

/// Un importe que el servidor manda como texto o como número.
public struct FinImporte: Decodable, Equatable, Sendable {
    public let valor: Double

    public init(_ valor: Double) { self.valor = valor }

    public init(from decoder: Decoder) throws {
        let c = try decoder.singleValueContainer()
        if let d = try? c.decode(Double.self) {
            valor = d
        } else if let s = try? c.decode(String.self), let d = Double(s.trimmingCharacters(in: .whitespaces)) {
            valor = d
        } else {
            throw DecodingError.dataCorruptedError(in: c, debugDescription: "Importe no válido")
        }
    }
}

public struct FinanzasCuenta: Decodable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let name: String
    public let kind: String
    public let balance: FinImporte?
}

public struct FinanzasResumenMes: Decodable, Equatable, Sendable {
    public let ingresos: FinImporte
    public let gastos: FinImporte
    public let ahorro: FinImporte
    public let porCategoria: [String: FinImporte]?

    enum CodingKeys: String, CodingKey {
        case ingresos, gastos, ahorro
        case porCategoria = "por_categoria"
    }
}

public struct FinanzasPatrimonio: Decodable, Equatable, Sendable {
    public let activos: FinImporte
    public let pasivos: FinImporte
    public let patrimonio: FinImporte
}

public struct FinanzasPresupuesto: Decodable, Equatable, Identifiable, Sendable {
    public let cuenta: String
    public let presupuesto: FinImporte
    public let gastado: FinImporte
    public let excedido: Bool
    public var id: String { cuenta }
}

public struct FinanzasConciliacion: Decodable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let cuenta: String
    public let fecha: String
    public let banco: FinImporte
    public let ledger: FinImporte
    public let diferencia: FinImporte
    public let cuadra: Bool
}

public struct FinanzasSaldo: Decodable, Equatable, Sendable {
    public let name: String
    public let balance: FinImporte
}

/// `/finance/summary`: el mes en curso, el patrimonio, el presupuesto, los descuadres y lo que queda por revisar.
public struct FinanzasResumen: Decodable, Equatable, Sendable {
    public let resumen: FinanzasResumenMes
    public let patrimonio: FinanzasPatrimonio
    public let presupuesto: [FinanzasPresupuesto]
    public let conciliacion: [FinanzasConciliacion]
    public let conciliadas: [FinanzasSaldo]
    public let porRevisar: Int
    public let hayDatos: Bool

    enum CodingKeys: String, CodingKey {
        case resumen, patrimonio, presupuesto, conciliacion, conciliadas
        case porRevisar = "por_revisar"
        case hayDatos = "hay_datos"
    }
}

public struct FinanzasLinea: Decodable, Equatable, Sendable {
    public let cuenta: String
    public let importe: FinImporte
}

/// Un asiento del libro: un movimiento del banco o un ajuste.
public struct FinanzasAsiento: Decodable, Equatable, Identifiable, Sendable {
    public let id: Int
    public let fecha: String
    public let descripcion: String
    public let estado: String
    public let lineas: [FinanzasLinea]

    public var pendiente: Bool { estado == "pending" }
    public var confirmado: Bool { estado == "posted" }

    /// La línea del dinero real (banco o tarjeta); si no hay, la primera.
    public var lineaDeBanco: FinanzasLinea? {
        lineas.first { $0.cuenta.hasPrefix("asset:") || $0.cuenta.hasPrefix("liability:") } ?? lineas.first
    }
}

public struct FinanzasMes: Decodable, Equatable, Identifiable, Sendable {
    public let mes: String
    public let ingresos: FinImporte
    public let gastos: FinImporte
    public let bizumRecibido: FinImporte
    public let bizumEnviado: FinImporte
    public var id: String { mes }
    public var bizumNeto: Double { bizumRecibido.valor - bizumEnviado.valor }

    enum CodingKeys: String, CodingKey {
        case mes, ingresos, gastos
        case bizumRecibido = "bizum_recibido"
        case bizumEnviado = "bizum_enviado"
    }
}

/// `/finance/overview`: el año ya agregado.
public struct FinanzasAnual: Decodable, Equatable, Sendable {
    public let meses: [FinanzasMes]
    public let categorias: [String: FinImporte]

    /// Categorías del año de más a menos gasto.
    public var categoriasOrdenadas: [FinanzasCategoriaAnual] {
        categorias.map { FinanzasCategoriaAnual(nombre: $0.key, valor: $0.value.valor) }.sorted { $0.valor > $1.valor }
    }
}

public struct FinanzasCategoriaAnual: Equatable, Identifiable, Sendable {
    public let nombre: String
    public let valor: Double
    public var id: String { nombre }
}

public struct FinanzasAnalisis: Decodable, Equatable, Sendable {
    public let texto: String?
    public let fecha: String?
}

public struct FinanzasPlanFila: Decodable, Equatable, Identifiable, Sendable {
    public let cuenta: String
    public let media: FinImporte
    public let presupuesto: FinImporte?
    public let gastado: FinImporte?
    public var id: String { cuenta }
}

public struct FinanzasAhorroCuenta: Decodable, Equatable, Identifiable, Sendable {
    public let cuenta: String
    public let saldo: FinImporte
    public let valorada: String?
    public let dudosa: Bool
    public var id: String { cuenta }
}

public struct FinanzasAhorro: Decodable, Equatable, Sendable {
    public let cuentas: [FinanzasAhorroCuenta]
    public let patrimonio: FinImporte?
}

public enum FinanzasNombre {
    /// «expense:comida-fuera» → «Comida fuera»; «asset:revolut» → «Revolut». Sin prefijo, el nombre tal cual.
    public static func corto(_ cuenta: String) -> String {
        let partes = cuenta.split(separator: ":", maxSplits: 1, omittingEmptySubsequences: true)
        let base = partes.count == 2 ? String(partes[1]) : cuenta
        let limpio = base.replacingOccurrences(of: "-", with: " ").replacingOccurrences(of: "_", with: " ")
        guard let primera = limpio.first else { return cuenta }
        return String(primera).uppercased() + limpio.dropFirst()
    }

    /// Cuentas a las que se puede mandar un movimiento por revisar (categorías y «otras cuentas propias»).
    public static func esDestino(_ c: FinanzasCuenta) -> Bool {
        (c.kind == "expense" || c.kind == "income" || c.name == "asset:otras-cuentas-propias") && !c.name.hasSuffix("sin-categorizar")
    }
}

private struct FinanzasPresupuestoBody: Encodable {
    let cuenta: String
    let mes: String
    let importe: Double
}

private struct FinanzasValorBody: Encodable {
    let cuenta: String
    let valor: Double
}

private struct FinanzasCuentaBody: Encodable {
    let name: String
    let kind: String
}

private struct FinanzasCategorizarBody: Encodable {
    let cuenta: String
    let recordar: Bool
}

public extension APIClient {
    func finanzasResumen() async throws -> FinanzasResumen { try await send(.get, "/api/v1/finance/summary") }

    func finanzasCuentas() async throws -> [FinanzasCuenta] { try await send(.get, "/api/v1/finance/accounts") }

    /// Movimientos del más reciente al más antiguo; con `estado: "pending"`, solo los que faltan por revisar.
    func finanzasMovimientos(limite: Int = 50, estado: String? = nil) async throws -> [FinanzasAsiento] {
        var q = [URLQueryItem(name: "limit", value: String(limite))]
        if let estado { q.append(URLQueryItem(name: "estado", value: estado)) }
        return try await send(.get, "/api/v1/finance/entries", query: q)
    }

    func finanzasAnual() async throws -> FinanzasAnual { try await send(.get, "/api/v1/finance/overview") }

    func finanzasAnalisis() async throws -> FinanzasAnalisis { try await send(.get, "/api/v1/finance/analysis") }

    /// Pide al agente de finanzas un análisis nuevo (solo administrador). Llega después; se vuelve a leer con `finanzasAnalisis`.
    func finanzasPedirAnalisis() async throws {
        _ = try await data(.post, "/api/v1/finance/analysis/run")
    }

    func finanzasPlan() async throws -> [FinanzasPlanFila] { try await send(.get, "/api/v1/finance/budgets/plan") }

    /// Fija el límite mensual de una categoría desde ese mes (`mes` es «AAAA-MM»; solo administrador).
    func finanzasFijarPresupuesto(cuenta: String, mes: String, importe: Double) async throws {
        _ = try await data(.post, "/api/v1/finance/budgets", body: FinanzasPresupuestoBody(cuenta: cuenta, mes: mes, importe: importe))
    }

    func finanzasAhorro() async throws -> FinanzasAhorro { try await send(.get, "/api/v1/finance/savings") }

    /// Pone una cuenta de ahorro en su valor real de hoy (solo administrador).
    func finanzasValorar(cuenta: String, valor: Double) async throws {
        _ = try await data(.post, "/api/v1/finance/value", body: FinanzasValorBody(cuenta: cuenta, valor: valor))
    }

    /// Crea una cuenta o categoría. `nombre` ya con prefijo («asset:fondo», «expense:mascotas»).
    func finanzasCrearCuenta(nombre: String, tipo: String) async throws {
        _ = try await data(.post, "/api/v1/finance/accounts", body: FinanzasCuentaBody(name: nombre, kind: tipo))
    }

    func finanzasCategorizar(id: Int, cuenta: String, recordar: Bool) async throws {
        _ = try await data(.post, "/api/v1/finance/entries/\(id)/categorize", body: FinanzasCategorizarBody(cuenta: cuenta, recordar: recordar))
    }

    func finanzasRevertir(id: Int) async throws {
        _ = try await data(.post, "/api/v1/finance/entries/\(id)/reverse")
    }
}
