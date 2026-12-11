import Foundation
import Security

/// Lo que se guarda en el llavero del sistema (iPhone o Mac) al emparejar: dirección del servidor y token de esta app.
struct SesionGuardada: Codable, Equatable {
    var servidor: String
    var token: String
    var usuario: String
    var rol: String
    var dispositivoId: Int
    var debeCambiarContrasena: Bool
}

enum Llavero {
    private static let servicio = "app.personalos.ios"
    private static let cuenta = "sesion"

    private static var consulta: [String: Any] {
        [kSecClass as String: kSecClassGenericPassword,
         kSecAttrService as String: servicio,
         kSecAttrAccount as String: cuenta]
    }

    static func guardar(_ sesion: SesionGuardada) {
        guard let datos = try? JSONEncoder().encode(sesion) else { return }
        borrar()
        var q = consulta
        q[kSecValueData as String] = datos
        #if os(iOS)
        // Solo con el iPhone desbloqueado al menos una vez y sin salir de este dispositivo.
        q[kSecAttrAccessible as String] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
        #endif
        // En Mac va al llavero de inicio de sesión del usuario (sin el llavero de datos protegidos, que pide
        // un perfil de aprovisionamiento).
        SecItemAdd(q as CFDictionary, nil)
    }

    static func leer() -> SesionGuardada? {
        var q = consulta
        q[kSecReturnData as String] = true
        q[kSecMatchLimit as String] = kSecMatchLimitOne
        var resultado: CFTypeRef?
        guard SecItemCopyMatching(q as CFDictionary, &resultado) == errSecSuccess,
              let datos = resultado as? Data else { return nil }
        return try? JSONDecoder().decode(SesionGuardada.self, from: datos)
    }

    static func borrar() {
        SecItemDelete(consulta as CFDictionary)
    }
}
