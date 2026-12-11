import SwiftUI
#if os(iOS)
import UIKit
#elseif os(macOS)
import AppKit
#endif

// Diferencias entre iPhone y Mac en un solo sitio, para que las vistas se compartan sin `#if` por todas partes.

enum Plataforma {
    /// «este iPhone» / «este Mac», para los textos.
    static var equipo: String {
        #if os(iOS)
        return "este iPhone"
        #else
        return "este Mac"
        #endif
    }

    /// Nombre con el que se registra el dispositivo en el servidor.
    @MainActor static var nombreDispositivo: String {
        #if os(iOS)
        return UIDevice.current.name
        #else
        return Host.current().localizedName ?? ProcessInfo.processInfo.hostName
        #endif
    }

    /// Abre una dirección en el navegador del sistema.
    @MainActor static func abrir(_ url: URL) {
        #if os(iOS)
        UIApplication.shared.open(url)
        #else
        NSWorkspace.shared.open(url)
        #endif
    }

    /// Abre los ajustes de notificaciones del sistema.
    @MainActor static func abrirAjustesDeAvisos() {
        #if os(iOS)
        if let url = URL(string: UIApplication.openSettingsURLString) { UIApplication.shared.open(url) }
        #else
        if let url = URL(string: "x-apple.systempreferences:com.apple.Notifications-Settings.extension") {
            NSWorkspace.shared.open(url)
        }
        #endif
    }

    static var nombreAjustesDeAvisos: String {
        #if os(iOS)
        return "Abrir los ajustes de notificaciones de iOS"
        #else
        return "Abrir los ajustes de notificaciones de macOS"
        #endif
    }
}

extension ToolbarItemPlacement {
    /// Lado derecho de la barra superior.
    static var barraDerecha: ToolbarItemPlacement {
        #if os(iOS)
        return .topBarTrailing
        #else
        return .automatic
        #endif
    }

    /// Lado izquierdo de la barra superior.
    static var barraIzquierda: ToolbarItemPlacement {
        #if os(iOS)
        return .topBarLeading
        #else
        return .navigation
        #endif
    }
}

extension View {
    /// Título pequeño en la barra (solo existe en iPhone).
    func tituloEnLinea() -> some View {
        #if os(iOS)
        return self.navigationBarTitleDisplayMode(.inline)
        #else
        return self
        #endif
    }

    /// Esconde la barra superior (solo iPhone; en Mac la barra de la ventana se queda).
    func sinBarraSuperior() -> some View {
        #if os(iOS)
        return self.toolbar(.hidden, for: .navigationBar)
        #else
        return self
        #endif
    }

    /// El teclado se esconde al deslizar (solo iPhone).
    func cierraTecladoAlDeslizar() -> some View {
        #if os(iOS)
        return self.scrollDismissesKeyboard(.interactively)
        #else
        return self
        #endif
    }

    /// Alturas de las hojas modales (solo iPhone).
    func hojaMediaOGrande() -> some View {
        #if os(iOS)
        return self.presentationDetents([.medium, .large])
        #else
        return self
        #endif
    }

    /// Hoja a media altura (solo iPhone).
    func hojaMedia() -> some View {
        #if os(iOS)
        return self.presentationDetents([.medium])
        #else
        return self
        #endif
    }

    /// Tamaño mínimo de una hoja en Mac (en iPhone la hoja ocupa lo que le toca).
    func tamanoDeHoja(ancho: CGFloat = 460, alto: CGFloat = 440) -> some View {
        #if os(macOS)
        return self.frame(minWidth: ancho, minHeight: alto)
        #else
        return self
        #endif
    }

    /// Campo de dirección: sin mayúsculas ni autocorrección, con teclado de direcciones en iPhone.
    func campoDireccion() -> some View {
        #if os(iOS)
        return self.keyboardType(.URL).textContentType(.URL).textInputAutocapitalization(.never).autocorrectionDisabled()
        #else
        return self.autocorrectionDisabled()
        #endif
    }

    /// Campo de código: en mayúsculas en iPhone.
    func campoCodigo() -> some View {
        #if os(iOS)
        return self.textInputAutocapitalization(.characters).autocorrectionDisabled()
        #else
        return self.autocorrectionDisabled()
        #endif
    }

    /// Campo de usuario: sin mayúsculas ni autocorrección.
    func campoUsuario() -> some View {
        #if os(iOS)
        return self.textContentType(.username).textInputAutocapitalization(.never).autocorrectionDisabled()
        #else
        return self.autocorrectionDisabled()
        #endif
    }

    /// Campo de contraseña.
    func campoContrasena() -> some View {
        #if os(iOS)
        return self.textContentType(.password)
        #else
        return self
        #endif
    }

    /// Campo numérico con decimales (teclado de números en iPhone).
    func campoDecimal() -> some View {
        #if os(iOS)
        return self.keyboardType(.decimalPad).autocorrectionDisabled()
        #else
        return self.autocorrectionDisabled()
        #endif
    }

    /// Campo numérico entero (teclado de números en iPhone).
    func campoEntero() -> some View {
        #if os(iOS)
        return self.keyboardType(.numberPad).autocorrectionDisabled()
        #else
        return self.autocorrectionDisabled()
        #endif
    }

    /// Botón «Listo» sobre el teclado numérico (en iPhone no tiene tecla de intro).
    func botonListoEnElTeclado() -> some View {
        #if os(iOS)
        return self.toolbar {
            ToolbarItemGroup(placement: .keyboard) {
                Spacer()
                Button("Listo") {
                    UIApplication.shared.sendAction(#selector(UIResponder.resignFirstResponder), to: nil, from: nil, for: nil)
                }
            }
        }
        #else
        return self
        #endif
    }
}

/// Aviso háptico (solo iPhone; en Mac no hace nada).
enum Vibracion { case exito, suave }

extension Plataforma {
    @MainActor static func vibrar(_ tipo: Vibracion) {
        #if os(iOS)
        switch tipo {
        case .exito: UINotificationFeedbackGenerator().notificationOccurred(.success)
        case .suave: UIImpactFeedbackGenerator(style: .light).impactOccurred()
        }
        #endif
    }
}
