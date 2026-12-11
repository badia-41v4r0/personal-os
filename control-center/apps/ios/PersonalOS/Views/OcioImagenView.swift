import SwiftUI
import PersonalOSKit
#if os(iOS)
import UIKit
#else
import AppKit
#endif

/// Las fotos de Ocio y Compras son del servidor y piden sesión: no sirve `AsyncImage` con una dirección, hay que
/// pedirlas con el cliente. Esta vista las descarga una vez y las guarda en memoria.
@MainActor
private enum OcioCacheDeImagenes {
    static let cache = NSCache<NSString, NSData>()
}

struct OcioImagenRemota: View {
    @Environment(AppModel.self) private var app
    /// Identifica la imagen en la memoria (vacío = no hay imagen).
    let clave: String
    let icono: String
    var llenar: Bool = true
    let cargar: (APIClient) async throws -> Data

    @State private var imagen: Image?

    var body: some View {
        Color.clear
            .overlay {
                if let imagen {
                    if llenar {
                        imagen.resizable().scaledToFill()
                    } else {
                        imagen.resizable().scaledToFit()
                    }
                } else {
                    ZStack {
                        Calma.fill
                        Image(systemName: icono).font(.title).foregroundStyle(Calma.t3)
                    }
                }
            }
            .clipped()
            .task(id: clave) { await leer() }
            .accessibilityHidden(true)
    }

    private func leer() async {
        imagen = nil
        guard !clave.isEmpty else { return }
        if let d = OcioCacheDeImagenes.cache.object(forKey: clave as NSString) {
            imagen = Self.convertir(d as Data)
            return
        }
        guard let c = app.client else { return }
        guard let d = try? await cargar(c) else { return }
        OcioCacheDeImagenes.cache.setObject(d as NSData, forKey: clave as NSString)
        imagen = Self.convertir(d)
    }

    private static func convertir(_ datos: Data) -> Image? {
        #if os(iOS)
        guard let i = UIImage(data: datos) else { return nil }
        return Image(uiImage: i)
        #else
        guard let i = NSImage(data: datos) else { return nil }
        return Image(nsImage: i)
        #endif
    }
}
