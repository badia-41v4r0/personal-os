import Foundation

/// Un bloque de la lista de tareas: atrasadas, hoy, próximas o sin fecha.
public struct GrupoTareas: Equatable, Identifiable, Sendable {
    public enum Clave: String, Sendable {
        case atrasadas, hoy, proximas, sinFecha
    }

    public let clave: Clave
    public let tareas: [Tarea]
    public var id: String { clave.rawValue }

    public var titulo: String {
        switch clave {
        case .atrasadas: return "Atrasadas"
        case .hoy: return "Hoy"
        case .proximas: return "Próximas"
        case .sinFecha: return "Sin fecha"
        }
    }
}

public enum AgrupadorTareas {
    /// Reparte las tareas pendientes por fecha (`hoy` es «AAAA-MM-DD»). Si `area` no es nil, solo las de esa área.
    /// Cada grupo va ordenado por fecha y después por texto; los grupos vacíos no salen.
    public static func agrupar(_ tareas: [Tarea], hoy: String, area: String? = nil) -> [GrupoTareas] {
        var atrasadas: [Tarea] = [], deHoy: [Tarea] = [], proximas: [Tarea] = [], sinFecha: [Tarea] = []
        for t in tareas {
            if let a = area, t.area != a { continue }
            guard let f = t.fecha, !f.isEmpty else { sinFecha.append(t); continue }
            if f < hoy { atrasadas.append(t) } else if f == hoy { deHoy.append(t) } else { proximas.append(t) }
        }
        func orden(_ l: [Tarea]) -> [Tarea] {
            l.sorted { a, b in
                let fa = a.fecha ?? "", fb = b.fecha ?? ""
                return fa == fb ? a.texto.localizedCaseInsensitiveCompare(b.texto) == .orderedAscending : fa < fb
            }
        }
        let todos: [(GrupoTareas.Clave, [Tarea])] = [(.atrasadas, atrasadas), (.hoy, deHoy), (.proximas, proximas), (.sinFecha, sinFecha)]
        return todos.filter { !$0.1.isEmpty }.map { GrupoTareas(clave: $0.0, tareas: orden($0.1)) }
    }
}
