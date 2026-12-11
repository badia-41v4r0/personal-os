import Foundation
#if canImport(CryptoKit)
import CryptoKit

public enum Sha256Archivo {
    /// SHA-256 (hexadecimal en minúsculas) de un archivo, leído por trozos para no cargarlo entero en memoria.
    public static func hash(de url: URL) throws -> String {
        let f = try FileHandle(forReadingFrom: url)
        defer { try? f.close() }
        var h = SHA256()
        while let trozo = try f.read(upToCount: 4 * 1024 * 1024), !trozo.isEmpty {
            h.update(data: trozo)
        }
        return h.finalize().map { String(format: "%02x", $0) }.joined()
    }
}
#endif
