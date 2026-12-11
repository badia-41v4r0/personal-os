import Foundation
import UserNotifications
import PersonalOSKit

/// Avisos locales del sistema. No hay APNs (cuenta gratuita de Apple): llegan mientras la app tiene conexión
/// con el servidor, es decir, abierta o poco después de pasar a segundo plano.
final class Notifier: NSObject, UNUserNotificationCenterDelegate {
    static let shared = Notifier()

    /// Se llama (en el hilo principal) al tocar un aviso: ruta del panel y número del aviso.
    var alAbrir: (@MainActor (String, Int?) -> Void)?

    override private init() {
        super.init()
    }

    func configurar() {
        UNUserNotificationCenter.current().delegate = self
    }

    func pedirPermiso() {
        UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound, .badge]) { _, _ in }
    }

    func mostrar(_ aviso: AvisoEnVivo) {
        let c = UNMutableNotificationContent()
        c.title = aviso.title
        c.body = aviso.body
        c.sound = .default
        c.threadIdentifier = "personalos.avisos"
        c.userInfo = ["ruta": aviso.url, "aviso": aviso.id]
        let r = UNNotificationRequest(identifier: "aviso-\(aviso.id)", content: c, trigger: nil)
        UNUserNotificationCenter.current().add(r) { _ in }
    }

    private static let idDescanso = "descanso-gym"

    /// El aviso de «descanso terminado», para cuando el teléfono está bloqueado entre series.
    func avisarDescanso(en segundos: Int, ejercicio: String?) {
        let c = UNMutableNotificationContent()
        c.title = "Descanso terminado"
        c.body = ejercicio.map { "Siguiente serie de \($0)." } ?? "Toca la siguiente serie."
        c.sound = .default
        c.userInfo = ["ruta": "/entrenamiento/"]
        let t = UNTimeIntervalNotificationTrigger(timeInterval: TimeInterval(max(1, segundos)), repeats: false)
        UNUserNotificationCenter.current().add(UNNotificationRequest(identifier: Self.idDescanso, content: c, trigger: t)) { _ in }
    }

    func cancelarDescanso() {
        UNUserNotificationCenter.current().removePendingNotificationRequests(withIdentifiers: [Self.idDescanso])
        UNUserNotificationCenter.current().removeDeliveredNotifications(withIdentifiers: [Self.idDescanso])
    }

    func poner(insignia n: Int) {
        UNUserNotificationCenter.current().setBadgeCount(n) { _ in }
    }

    // MARK: UNUserNotificationCenterDelegate

    func userNotificationCenter(_ center: UNUserNotificationCenter, willPresent notification: UNNotification,
                                withCompletionHandler completionHandler: @escaping (UNNotificationPresentationOptions) -> Void) {
        // Con la app abierta el contador del descanso ya se ve: solo suena.
        if notification.request.identifier == Self.idDescanso { return completionHandler([.sound]) }
        completionHandler([.banner, .sound, .list])
    }

    func userNotificationCenter(_ center: UNUserNotificationCenter, didReceive response: UNNotificationResponse,
                                withCompletionHandler completionHandler: @escaping () -> Void) {
        let info = response.notification.request.content.userInfo
        let ruta = info["ruta"] as? String ?? "/bandeja/"
        let aviso = info["aviso"] as? Int
        Task { @MainActor in
            self.alAbrir?(ruta, aviso)
        }
        completionHandler()
    }
}
