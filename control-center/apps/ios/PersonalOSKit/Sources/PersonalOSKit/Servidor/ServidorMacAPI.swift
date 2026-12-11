import Foundation

// Lo que la app necesita del servidor de este Mac, además del emparejamiento normal: cambiar la contraseña inicial
// (el panel recién instalado trae admin/admin y exige cambiarla).

private struct CuentaBody: Encodable {
    let actual: String
    let nueva: String
}

public extension PairingResult {
    /// El mismo resultado tras cambiar la contraseña inicial (el token sigue valiendo).
    func conContrasenaCambiada() -> PairingResult {
        PairingResult(token: token, username: username, role: role, deviceId: deviceId, expiresAt: expiresAt,
                      mustChangePassword: false, api: api)
    }
}

public extension APIClient {
    /// `POST /api/v1/auth/cuenta`: cambia la contraseña propia (pide la actual). Con la sesión de la app vale aunque el
    /// servidor aún exija el cambio. Cierra las demás sesiones de esa cuenta.
    func cambiarContrasena(actual: String, nueva: String) async throws {
        _ = try await data(.post, "/api/v1/auth/cuenta", body: CuentaBody(actual: actual, nueva: nueva))
    }
}
