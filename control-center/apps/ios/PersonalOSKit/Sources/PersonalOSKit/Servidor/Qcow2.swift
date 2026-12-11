import Foundation
#if canImport(Compression)
import Compression

public enum Qcow2Error: Error, Equatable, LocalizedError {
    case noEsQcow2
    case noSoportado(String)
    case corrupto(String)

    public var errorDescription: String? {
        switch self {
        case .noEsQcow2: return "El archivo descargado no es una imagen de disco válida."
        case .noSoportado(let m): return "Esta imagen de disco usa una función que la app no entiende (\(m))."
        case .corrupto(let m): return "La imagen de disco está dañada (\(m))."
        }
    }
}

/// Convierte una imagen qcow2 (el formato de las imágenes de nube de Ubuntu) a un disco RAW, que es lo único que lee
/// Virtualization.framework. Entiende qcow2 v2/v3 con clústeres normales, a cero y comprimidos con zlib, sin imagen base,
/// cifrado ni archivo de datos externo (las de Ubuntu son así). El resultado es disperso: los clústeres a cero no se escriben.
public enum Qcow2 {
    static func be32(_ d: Data, _ o: Int) -> UInt32 {
        var v: UInt32 = 0
        for i in 0..<4 { v = (v << 8) | UInt32(d[d.startIndex + o + i]) }
        return v
    }

    static func be64(_ d: Data, _ o: Int) -> UInt64 {
        var v: UInt64 = 0
        for i in 0..<8 { v = (v << 8) | UInt64(d[d.startIndex + o + i]) }
        return v
    }

    /// Escribe el disco RAW en `destino` (lo crea o sustituye) y devuelve su tamaño virtual en bytes.
    /// `progreso` recibe una fracción de 0 a 1.
    @discardableResult
    public static func convertirARaw(origen: URL, destino: URL, progreso: ((Double) -> Void)? = nil) throws -> UInt64 {
        let entrada = try FileHandle(forReadingFrom: origen)
        defer { try? entrada.close() }
        guard let cab = try entrada.read(upToCount: 112), cab.count >= 72, be32(cab, 0) == 0x514649fb else {
            throw Qcow2Error.noEsQcow2
        }
        let version = be32(cab, 4)
        guard version == 2 || version == 3 else { throw Qcow2Error.noSoportado("versión \(version)") }
        if be64(cab, 8) != 0 { throw Qcow2Error.noSoportado("imagen con disco base") }
        let bits = Int(be32(cab, 20))
        guard (9...21).contains(bits) else { throw Qcow2Error.corrupto("tamaño de clúster") }
        let tamanoVirtual = be64(cab, 24)
        if be32(cab, 32) != 0 { throw Qcow2Error.noSoportado("cifrada") }
        let l1Tamano = Int(be32(cab, 36))
        let l1Offset = be64(cab, 40)
        if version == 3 {
            guard cab.count >= 104 else { throw Qcow2Error.corrupto("cabecera") }
            let incompatibles = be64(cab, 72)
            if incompatibles & 0x2 != 0 { throw Qcow2Error.corrupto("marcada como dañada") }
            if incompatibles & 0x4 != 0 { throw Qcow2Error.noSoportado("archivo de datos externo") }
            if incompatibles & 0x10 != 0 { throw Qcow2Error.noSoportado("L2 extendido") }
            if incompatibles & 0x8 != 0, cab.count > 104, cab[cab.startIndex + 104] != 0 {
                throw Qcow2Error.noSoportado("compresión zstd")
            }
        }
        let tamCluster = 1 << bits
        let l2Entradas = tamCluster / 8
        guard l1Tamano > 0, l1Tamano < (1 << 26) else { throw Qcow2Error.corrupto("tabla L1") }

        try entrada.seek(toOffset: l1Offset)
        guard let l1 = try entrada.read(upToCount: l1Tamano * 8), l1.count == l1Tamano * 8 else {
            throw Qcow2Error.corrupto("tabla L1 incompleta")
        }

        try? FileManager.default.removeItem(at: destino)
        guard FileManager.default.createFile(atPath: destino.path, contents: nil) else {
            throw CocoaError(.fileWriteUnknown)
        }
        let salida = try FileHandle(forWritingTo: destino)
        defer { try? salida.close() }
        try salida.truncate(atOffset: tamanoVirtual)

        let mascaraOffset: UInt64 = 0x00ff_ffff_ffff_fe00
        let desplazamientoCsize = UInt64(62 - (bits - 8))
        let mascaraSectores: UInt64 = (1 << UInt64(bits - 8)) - 1
        let mascaraComprimido: UInt64 = (1 << desplazamientoCsize) - 1
        var cluster = [UInt8](repeating: 0, count: tamCluster)
        var ultimoAviso = -1.0

        for i in 0..<l1Tamano {
            let offL2 = be64(l1, i * 8) & mascaraOffset
            if offL2 == 0 { continue }
            try entrada.seek(toOffset: offL2)
            guard let l2 = try entrada.read(upToCount: tamCluster), l2.count == tamCluster else {
                throw Qcow2Error.corrupto("tabla L2 incompleta")
            }
            for j in 0..<l2Entradas {
                let guestOffset = (UInt64(i) * UInt64(l2Entradas) + UInt64(j)) * UInt64(tamCluster)
                if guestOffset >= tamanoVirtual { break }
                let e = be64(l2, j * 8)
                let datos: Data
                if (e >> 62) & 1 == 1 {
                    // Clúster comprimido: desplazamiento en bytes y número de sectores de 512 B que ocupa.
                    let off = e & mascaraComprimido
                    let sectores = ((e >> desplazamientoCsize) & mascaraSectores) + 1
                    let tamComprimido = Int(sectores * 512 - (off & 511))
                    try entrada.seek(toOffset: off)
                    guard let comprimido = try entrada.read(upToCount: tamComprimido), !comprimido.isEmpty else {
                        throw Qcow2Error.corrupto("clúster comprimido fuera del archivo")
                    }
                    let n = comprimido.withUnsafeBytes { (origen: UnsafeRawBufferPointer) -> Int in
                        cluster.withUnsafeMutableBytes { (dst: UnsafeMutableRawBufferPointer) -> Int in
                            compression_decode_buffer(
                                dst.bindMemory(to: UInt8.self).baseAddress!, tamCluster,
                                origen.bindMemory(to: UInt8.self).baseAddress!, origen.count,
                                nil, COMPRESSION_ZLIB)
                        }
                    }
                    guard n > 0 else { throw Qcow2Error.corrupto("clúster comprimido ilegible") }
                    datos = Data(cluster[0..<n])
                } else {
                    if e & 1 == 1 { continue }  // clúster a ceros
                    let off = e & mascaraOffset
                    if off == 0 { continue }  // sin asignar: ceros
                    try entrada.seek(toOffset: off)
                    guard let d = try entrada.read(upToCount: tamCluster), d.count == tamCluster else {
                        throw Qcow2Error.corrupto("clúster fuera del archivo")
                    }
                    datos = d
                }
                if datos.contains(where: { $0 != 0 }) {
                    try salida.seek(toOffset: guestOffset)
                    try salida.write(contentsOf: datos)
                }
            }
            let fraccion = Double(i + 1) / Double(l1Tamano)
            if fraccion - ultimoAviso >= 0.01 || i == l1Tamano - 1 {
                ultimoAviso = fraccion
                progreso?(fraccion)
            }
        }
        return tamanoVirtual
    }
}
#endif
