import XCTest
@testable import PersonalOSKit
#if canImport(Compression)
import Compression
#endif

final class ServidorMacTests: XCTestCase {
    // MARK: Imagen y versiones

    func testHashEsperadoDeSHA256SUMS() {
        let h1 = String(repeating: "a", count: 64)
        let h2 = String(repeating: "b", count: 64)
        let sumas = "\(h1) *otra-cosa.img\n\(h2) *\(ImagenUbuntu.nombre)\n"
        XCTAssertEqual(ImagenUbuntu.hashEsperado(sumas: sumas), h2)
        XCTAssertEqual(ImagenUbuntu.hashEsperado(sumas: "\(h2)  \(ImagenUbuntu.nombre)\n"), h2)
        XCTAssertNil(ImagenUbuntu.hashEsperado(sumas: "\(h1) *otra-cosa.img\n"))
        XCTAssertNil(ImagenUbuntu.hashEsperado(sumas: "zzzz *\(ImagenUbuntu.nombre)\n"))
    }

    func testRefValido() {
        XCTAssertTrue(VersionesServidor.refValido("v0.1.1"))
        XCTAssertTrue(VersionesServidor.refValido("main"))
        XCTAssertTrue(VersionesServidor.refValido("rama/nueva-1"))
        XCTAssertFalse(VersionesServidor.refValido(""))
        XCTAssertFalse(VersionesServidor.refValido("-x"))
        XCTAssertFalse(VersionesServidor.refValido("a b"))
        XCTAssertFalse(VersionesServidor.refValido("a;rm"))
        XCTAssertFalse(VersionesServidor.refValido("a/../b"))
        XCTAssertFalse(VersionesServidor.refValido("$(x)"))
    }

    func testResolverRef() {
        XCTAssertEqual(VersionesServidor.resolver(respuestaGitHub: Data(#"{"tag_name":"v0.2.0"}"#.utf8)), "v0.2.0")
        XCTAssertEqual(VersionesServidor.resolver(respuestaGitHub: Data(#"{"tag_name":"v1; reboot"}"#.utf8)), "main")
        XCTAssertEqual(VersionesServidor.resolver(respuestaGitHub: Data(#"{"message":"Not Found"}"#.utf8)), "main")
        XCTAssertEqual(VersionesServidor.resolver(respuestaGitHub: nil), "main")
        XCTAssertEqual(VersionesServidor.urlPosInvitado(ref: "v0.1.1")?.absoluteString,
                       "https://raw.githubusercontent.com/badia-41v4r0/personal-os/v0.1.1/bin/pos-invitado")
        XCTAssertNil(VersionesServidor.urlPosInvitado(ref: "a b"))
    }

    func testRecursos() {
        let gb: UInt64 = 1_073_741_824
        XCTAssertEqual(RecursosVM.calcular(nucleos: 8, memoriaFisicaBytes: 8 * gb), RecursosVM(cpu: 4, memoriaMB: 4096))
        XCTAssertEqual(RecursosVM.calcular(nucleos: 10, memoriaFisicaBytes: 16 * gb).memoriaMB, 6144)
        XCTAssertEqual(RecursosVM.calcular(nucleos: 16, memoriaFisicaBytes: 64 * gb), RecursosVM(cpu: 8, memoriaMB: 8192))
        XCTAssertEqual(RecursosVM.calcular(nucleos: 2, memoriaFisicaBytes: 8 * gb).cpu, 2)
    }

    // MARK: Consola

    func testConsolaPasosYListo() {
        let texto = "POS-INICIO\r\n== Preparando el sistema\r\n  apt cosas\n== Descargando el instalador\n== Paquetes del sistema\n"
            + "POS-IP=192.168.64.5\nPOS-LISTO puerto=8770\n"
        let p = Consola.analizar(texto)
        XCTAssertEqual(p.pasos.map(\.titulo), ["Preparando el sistema", "Descargando el instalador", "Paquetes del sistema"])
        XCTAssertTrue(p.pasos.allSatisfy { $0.estado == .hecho })
        XCTAssertTrue(p.listo)
        XCTAssertEqual(p.puerto, 8770)
        XCTAssertEqual(p.ip, "192.168.64.5")
        XCTAssertNil(p.error)
    }

    func testConsolaEnCursoErrorYReintento() {
        var p = Consola.analizar("POS-INICIO\n== Uno\n== Dos\n")
        XCTAssertEqual(p.pasos.map(\.estado), [.hecho, .enCurso])
        XCTAssertFalse(p.listo)
        p = Consola.analizar("POS-INICIO\n== Uno\n== Dos\nPOS-ERROR No hay internet\n")
        XCTAssertEqual(p.pasos.map(\.estado), [.hecho, .fallido])
        XCTAssertEqual(p.error, "No hay internet")
        // Un reintento empieza de cero y borra el error.
        p = Consola.analizar("POS-INICIO\n== Uno\nPOS-ERROR x\nPOS-INICIO\n== Uno otra vez\n")
        XCTAssertNil(p.error)
        XCTAssertEqual(p.pasos.map(\.titulo), ["Uno otra vez"])
    }

    func testConsolaIgnoraColoresYIPInvalida() {
        let p = Consola.analizar("\u{1B}[32m== Con color\u{1B}[0m\nPOS-IP=999.1.1.1\n")
        XCTAssertEqual(p.pasos.map(\.titulo), ["Con color"])
        XCTAssertNil(p.ip)
    }

    func testUltimasLineas() {
        XCTAssertEqual(Consola.ultimasLineas("a\nb\nc\nd", 2), "c\nd")
    }

    // MARK: Concesiones DHCP

    func testIPDeConcesiones() {
        let texto = """
        {
        \tname=otra
        \tip_address=192.168.64.2
        \thw_address=1,aa:bb:cc:dd:ee:ff
        \tidentifier=1,aa:bb:cc:dd:ee:ff
        \tlease=0x6700aaaa
        }
        {
        \tname=personal-os
        \tip_address=192.168.64.7
        \thw_address=1,2:50:4f:53:0:1
        \tidentifier=1,2:50:4f:53:0:1
        \tlease=0x6700bbbb
        }
        {
        \tname=personal-os
        \tip_address=192.168.64.9
        \thw_address=1,2:50:4f:53:0:1
        \tidentifier=1,2:50:4f:53:0:1
        \tlease=0x6800cccc
        }
        """
        XCTAssertEqual(Concesiones.ip(deMac: "02:50:4f:53:00:01", en: texto), "192.168.64.9")
        XCTAssertNil(Concesiones.ip(deMac: "02:50:4f:53:00:99", en: texto))
        XCTAssertEqual(Concesiones.normalizaMAC("2:50:4f:53:0:1"), "02:50:4f:53:00:01")
        XCTAssertNil(Concesiones.normalizaMAC("xx"))
    }

    // MARK: cloud-init

    func testUserData() throws {
        let clave = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIExample personal-os-mac"
        let ud = try XCTUnwrap(CloudInit.userData(clavePublica: clave, ref: "v0.1.1", zonaHoraria: "Europe/Madrid"))
        XCTAssertTrue(ud.hasPrefix("#cloud-config\n"))
        XCTAssertTrue(ud.contains("- \(clave)\n"))
        XCTAssertTrue(ud.contains("timezone: Europe/Madrid"))
        XCTAssertTrue(ud.contains("ExecStart=/usr/local/bin/pos-aprovisionar v0.1.1"))
        XCTAssertFalse(ud.contains("@@REF@@"))
        XCTAssertEqual(ud.components(separatedBy: "  - path: ").count - 1, 7)
        XCTAssertTrue(ud.contains("TCP-LISTEN:8771,fork,reuseaddr TCP:127.0.0.1:8770"))
        // Dentro de write_files todo es sangría de YAML: ninguna línea no vacía por debajo de 4 espacios.
        let medio = ud.components(separatedBy: "write_files:\n")[1].components(separatedBy: "runcmd:\n")[0]
        for l in medio.split(separator: "\n", omittingEmptySubsequences: true) {
            XCTAssertTrue(l.hasPrefix("  "), "línea sin sangría: \(l)")
        }
        XCTAssertTrue(ud.hasSuffix("systemctl start --no-block pos-aprovisionar.service\n"))
        // Referencia o clave peligrosas: se sustituye o se rechaza.
        XCTAssertTrue(try XCTUnwrap(CloudInit.userData(clavePublica: clave, ref: "x; reboot", zonaHoraria: "x y")).contains("pos-aprovisionar main"))
        XCTAssertNil(CloudInit.userData(clavePublica: "ssh-ed25519 A\nroot: x", ref: "main", zonaHoraria: "UTC"))
        XCTAssertNil(CloudInit.userData(clavePublica: "ssh-rsa AAAA", ref: "main", zonaHoraria: "UTC"))
        XCTAssertEqual(CloudInit.metaData(idInstancia: "abc"), "instance-id: pos-abc\nlocal-hostname: personal-os\n")
    }

    func testEstadoSeLeeAunqueFalteCampos() throws {
        let e = try JSONDecoder().decode(EstadoServidorMac.self, from: Data(#"{"instalada":true}"#.utf8))
        XCTAssertTrue(e.instalada)
        XCTAssertFalse(e.preparada)
        XCTAssertTrue(e.arrancarAlAbrir)
        let otra = try JSONDecoder().decode(EstadoServidorMac.self, from: JSONEncoder().encode(e))
        XCTAssertEqual(otra, e)
    }

    // MARK: SHA-256

    #if canImport(CryptoKit)
    func testSha256DeArchivo() throws {
        let url = FileManager.default.temporaryDirectory.appendingPathComponent("sha-\(UUID().uuidString).txt")
        try Data("abc".utf8).write(to: url)
        defer { try? FileManager.default.removeItem(at: url) }
        XCTAssertEqual(try Sha256Archivo.hash(de: url), "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad")
    }
    #endif

    // MARK: qcow2

    #if canImport(Compression)
    private func be(_ v: UInt64, _ n: Int) -> [UInt8] {
        (0..<n).map { UInt8((v >> UInt64(8 * (n - 1 - $0))) & 0xff) }
    }

    /// Un qcow2 v3 de 4 clústeres de 512 B: normal, comprimido (con relleno detrás, como en las imágenes reales),
    /// sin asignar y marcado como ceros.
    private func construirQcow2() -> (imagen: Data, esperado: Data) {
        var cab: [UInt8] = []
        cab += be(0x514649fb, 4); cab += be(3, 4)
        cab += be(0, 8); cab += be(0, 4)
        cab += be(9, 4); cab += be(4 * 512, 8)
        cab += be(0, 4); cab += be(1, 4); cab += be(512, 8)
        cab += be(0, 8); cab += be(0, 4); cab += be(0, 4); cab += be(0, 8)
        cab += be(0, 8); cab += be(0, 8); cab += be(0, 8)
        cab += be(4, 4); cab += be(112, 4)
        cab += be(0, 8)
        XCTAssertEqual(cab.count, 112)

        let patron = (0..<512).map { UInt8($0 % 251 + 1) }
        let uno = [UInt8](repeating: 0x42, count: 512)
        var comprimido = [UInt8](repeating: 0, count: 512)
        let n = compression_encode_buffer(&comprimido, 512, uno, 512, nil, COMPRESSION_ZLIB)
        XCTAssertGreaterThan(n, 0)
        XCTAssertLessThan(n, 512)

        var imagen = Data(cab + [UInt8](repeating: 0, count: 512 - cab.count))
        imagen.append(contentsOf: be(1024 | (1 << 63), 8) + [UInt8](repeating: 0, count: 504))      // L1 en 512
        var l2: [UInt8] = []
        l2 += be(1536 | (1 << 63), 8)           // clúster 0: normal
        l2 += be((1 << 62) | 2048, 8)           // clúster 1: comprimido, 1 sector
        l2 += be(0, 8)                          // clúster 2: sin asignar
        l2 += be(1, 8)                          // clúster 3: ceros
        l2 += [UInt8](repeating: 0, count: 512 - l2.count)
        imagen.append(contentsOf: l2)           // L2 en 1024
        imagen.append(contentsOf: patron)       // datos en 1536
        imagen.append(contentsOf: comprimido)   // comprimido en 2048

        var esperado = Data(patron)
        esperado.append(contentsOf: uno)
        esperado.append(Data(count: 1024))
        return (imagen, esperado)
    }

    func testQcow2ARaw() throws {
        let (imagen, esperado) = construirQcow2()
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("qcow-\(UUID().uuidString)")
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: dir) }
        let origen = dir.appendingPathComponent("a.qcow2")
        let destino = dir.appendingPathComponent("a.raw")
        try imagen.write(to: origen)
        var ultimo = 0.0
        let tam = try Qcow2.convertirARaw(origen: origen, destino: destino) { ultimo = $0 }
        XCTAssertEqual(tam, 2048)
        XCTAssertEqual(ultimo, 1.0)
        XCTAssertEqual(try Data(contentsOf: destino), esperado)
    }

    func testQcow2RechazaOtrosArchivos() throws {
        let url = FileManager.default.temporaryDirectory.appendingPathComponent("no-\(UUID().uuidString)")
        try Data(repeating: 0, count: 600).write(to: url)
        defer { try? FileManager.default.removeItem(at: url) }
        XCTAssertThrowsError(try Qcow2.convertirARaw(origen: url, destino: url.appendingPathExtension("raw"))) {
            XCTAssertEqual($0 as? Qcow2Error, .noEsQcow2)
        }
    }
    #endif
}
