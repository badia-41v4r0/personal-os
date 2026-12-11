#if os(macOS)
import Foundation
import PersonalOSKit

/// Dónde guarda la app todo lo del servidor de este Mac: `~/Library/Application Support/PersonalOS/vm/`.
struct RutasServidor: Sendable {
    let raiz: URL
    let copias: URL

    init() {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("PersonalOS", isDirectory: true)
        raiz = base.appendingPathComponent("vm", isDirectory: true)
        copias = base.appendingPathComponent("copias-servidor", isDirectory: true)
    }

    var disco: URL { raiz.appendingPathComponent("disco.img") }
    var discoTemporal: URL { raiz.appendingPathComponent("disco.img.tmp") }
    var semilla: URL { raiz.appendingPathComponent("semilla.iso") }
    var nvram: URL { raiz.appendingPathComponent("nvram.efi") }
    var identificador: URL { raiz.appendingPathComponent("maquina.id") }
    var consola: URL { raiz.appendingPathComponent("consola.log") }
    var estado: URL { raiz.appendingPathComponent("estado.json") }
    var descargas: URL { raiz.appendingPathComponent("descargas", isDirectory: true) }
    var imagenDescargada: URL { descargas.appendingPathComponent(ImagenUbuntu.nombre) }
    var claveSSH: URL { raiz.appendingPathComponent("ssh", isDirectory: true).appendingPathComponent("pos_ed25519") }
    var clavePublica: URL { raiz.appendingPathComponent("ssh", isDirectory: true).appendingPathComponent("pos_ed25519.pub") }
}

/// Un error con un texto ya listo para enseñar.
struct ErrorServidor: LocalizedError {
    let texto: String
    init(_ texto: String) { self.texto = texto }
    var errorDescription: String? { texto }
}

/// Ejecuta programas del sistema (ssh, ssh-keygen, hdiutil) sin bloquear el hilo principal.
enum Proceso {
    struct Resultado {
        let codigo: Int32
        let salida: String
    }

    static func ejecutar(_ ejecutable: String, _ argumentos: [String]) async -> Resultado {
        await withCheckedContinuation { (continuacion: CheckedContinuation<Resultado, Never>) in
            DispatchQueue.global(qos: .utility).async {
                let p = Process()
                p.executableURL = URL(fileURLWithPath: ejecutable)
                p.arguments = argumentos
                let tuberia = Pipe()
                p.standardOutput = tuberia
                p.standardError = tuberia
                p.standardInput = FileHandle.nullDevice
                do {
                    try p.run()
                } catch {
                    continuacion.resume(returning: Resultado(codigo: -1, salida: error.localizedDescription))
                    return
                }
                let datos = tuberia.fileHandleForReading.readDataToEndOfFile()
                p.waitUntilExit()
                continuacion.resume(returning: Resultado(codigo: p.terminationStatus, salida: String(decoding: datos, as: UTF8.self)))
            }
        }
    }
}

/// Descarga un archivo grande con progreso y se puede cancelar (cancelando la tarea que lo espera).
final class Descargador: NSObject, URLSessionDownloadDelegate, @unchecked Sendable {
    private let destino: URL
    private let progreso: @Sendable (Double) -> Void
    private var continuacion: CheckedContinuation<Void, Error>?
    private var tarea: URLSessionDownloadTask?
    private var sesion: URLSession?
    private var errorAlMover: Error?

    init(destino: URL, progreso: @escaping @Sendable (Double) -> Void) {
        self.destino = destino
        self.progreso = progreso
    }

    func descargar(_ url: URL) async throws {
        try Task.checkCancellation()
        try await withTaskCancellationHandler {
            try await withCheckedThrowingContinuation { (c: CheckedContinuation<Void, Error>) in
                continuacion = c
                let s = URLSession(configuration: .default, delegate: self, delegateQueue: nil)
                sesion = s
                let t = s.downloadTask(with: url)
                tarea = t
                t.resume()
            }
        } onCancel: {
            self.tarea?.cancel()
        }
    }

    func urlSession(_ session: URLSession, downloadTask: URLSessionDownloadTask, didWriteData bytesWritten: Int64,
                    totalBytesWritten: Int64, totalBytesExpectedToWrite: Int64) {
        if totalBytesExpectedToWrite > 0 { progreso(Double(totalBytesWritten) / Double(totalBytesExpectedToWrite)) }
    }

    func urlSession(_ session: URLSession, downloadTask: URLSessionDownloadTask, didFinishDownloadingTo location: URL) {
        // El archivo temporal desaparece al volver de aquí: hay que moverlo ya.
        if let r = downloadTask.response as? HTTPURLResponse, !(200..<300).contains(r.statusCode) { return }
        do {
            try? FileManager.default.removeItem(at: destino)
            try FileManager.default.moveItem(at: location, to: destino)
        } catch {
            errorAlMover = error
        }
    }

    func urlSession(_ session: URLSession, task: URLSessionTask, didCompleteWithError error: Error?) {
        let c = continuacion
        continuacion = nil
        session.finishTasksAndInvalidate()
        if let error {
            c?.resume(throwing: error)
        } else if let r = task.response as? HTTPURLResponse, !(200..<300).contains(r.statusCode) {
            c?.resume(throwing: ErrorServidor("La descarga ha fallado (HTTP \(r.statusCode))."))
        } else if let e = errorAlMover {
            c?.resume(throwing: e)
        } else {
            c?.resume()
        }
    }
}
#endif
