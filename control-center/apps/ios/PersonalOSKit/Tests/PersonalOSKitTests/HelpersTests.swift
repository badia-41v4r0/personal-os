import XCTest
@testable import PersonalOSKit

final class HelpersTests: XCTestCase {
    // MARK: Dirección del servidor

    func testNormalizaDireccion() throws {
        XCTAssertEqual(try ServerAddress.normalize("https://jarvis.tailnet.ts.net/").absoluteString, "https://jarvis.tailnet.ts.net")
        XCTAssertEqual(try ServerAddress.normalize("  jarvis.local:8770 ").absoluteString, "https://jarvis.local:8770")
        XCTAssertEqual(try ServerAddress.normalize("http://192.168.1.20:8770/panel?x=1").absoluteString, "http://192.168.1.20:8770")
        XCTAssertThrowsError(try ServerAddress.normalize("   "))
        XCTAssertThrowsError(try ServerAddress.normalize("ftp://x.com"))
    }

    func testWebSocketURL() throws {
        let https = try ServerAddress.normalize("https://a.b")
        XCTAssertEqual(ServerAddress.webSocketURL(base: https, after: 42)?.absoluteString, "wss://a.b/api/v1/ws?after=42")
        let http = try ServerAddress.normalize("http://10.0.0.2:8770")
        XCTAssertEqual(ServerAddress.webSocketURL(base: http, after: 0)?.absoluteString, "ws://10.0.0.2:8770/api/v1/ws?after=0")
    }

    func testResolverPuente() throws {
        let base = try ServerAddress.normalize("https://a.b")
        let u = ServerAddress.resolve(base: base, path: "/api/v1/auth/puente/XYZ?ruta=%2Fbandeja%2F")
        XCTAssertEqual(u?.absoluteString, "https://a.b/api/v1/auth/puente/XYZ?ruta=%2Fbandeja%2F")
    }

    // MARK: URLs de la API

    func testBuildURL() throws {
        let base = URL(string: "https://a.b")!
        XCTAssertEqual(APIClient.buildURL(base: base, path: "/api/v1/notifications", query: [URLQueryItem(name: "limit", value: "5")])?.absoluteString,
                       "https://a.b/api/v1/notifications?limit=5")
        XCTAssertEqual(APIClient.buildURL(base: URL(string: "https://a.b/")!, path: "/api/v1/info")?.absoluteString, "https://a.b/api/v1/info")
    }

    func testPeticionLlevaBearer() throws {
        let c = APIClient(baseURL: URL(string: "https://a.b")!, token: "tok")
        let r = try c.makeRequest(.post, "/api/v1/tasks", query: [], body: ["texto": "x"])
        XCTAssertEqual(r.value(forHTTPHeaderField: "Authorization"), "Bearer tok")
        XCTAssertEqual(r.httpMethod, "POST")
        XCTAssertEqual(r.value(forHTTPHeaderField: "Content-Type"), "application/json")
        XCTAssertEqual(String(data: r.httpBody ?? Data(), encoding: .utf8), #"{"texto":"x"}"#)
        let sin = try APIClient(baseURL: URL(string: "https://a.b")!).makeRequest(.get, "/api/v1/info", query: [], body: nil)
        XCTAssertNil(sin.value(forHTTPHeaderField: "Authorization"))
    }

    // MARK: Enlaces

    func testDeepLink() {
        XCTAssertEqual(DeepLink.parse(URL(string: "personalos://abrir?ruta=/bandeja/&aviso=123")!), .bandeja(aviso: 123))
        XCTAssertEqual(DeepLink.parse(URL(string: "personalos://abrir?ruta=/")!), .inicio)
        XCTAssertEqual(DeepLink.parse(URL(string: "personalos://abrir")!), .inicio)
        XCTAssertEqual(DeepLink.parse(URL(string: "personalos://abrir?ruta=/agenda/")!), .agenda)
        XCTAssertEqual(DeepLink.parse(URL(string: "personalos://abrir?ruta=/tareas/")!), .agenda)
        XCTAssertEqual(DeepLink.parse(URL(string: "personalos://abrir?ruta=/conversaciones/abc")!), .jarvis(conversacion: "abc"))
        XCTAssertEqual(DeepLink.parse(URL(string: "personalos://abrir?ruta=/conversaciones/")!), .jarvis(conversacion: nil))
        XCTAssertEqual(DeepLink.parse(URL(string: "personalos://abrir?ruta=/finanzas/")!), .area(ruta: "/finanzas/"))
        XCTAssertEqual(DeepLink.parse(URL(string: "personalos://abrir?ruta=//evil.com")!), .inicio)
        XCTAssertNil(DeepLink.parse(URL(string: "https://example.com")!))
    }

    func testTargetIgnoraConsulta() {
        XCTAssertEqual(DeepLink.target(ruta: "/bandeja/?x=1", aviso: 4), .bandeja(aviso: 4))
        XCTAssertEqual(DeepLink.target(ruta: "https://evil.com/x"), .inicio)
    }

    func testURLDeEnlace() {
        let u = DeepLink.url(ruta: "/bandeja/", aviso: 9)
        XCTAssertEqual(u.flatMap(DeepLink.parse), .bandeja(aviso: 9))
    }

    // MARK: Fechas

    func testFechas() {
        XCTAssertNotNil(PODate.parse("2026-12-10T08:30:00Z"))
        XCTAssertNotNil(PODate.parse("2026-12-10T08:30:00.123456Z"))
        XCTAssertNotNil(PODate.parse("2026-12-10T08:30:00"))
        XCTAssertNotNil(PODate.parse("2026-12-10"))
        XCTAssertNil(PODate.parse(nil))
        XCTAssertEqual(PODate.parse("2026-12-10T08:30:00Z"), PODate.parse("2026-12-10T08:30:00.000Z"))
        let d = PODate.parse("2026-12-10T08:30:00Z")!
        XCTAssertEqual(PODate.hace(d, ahora: d.addingTimeInterval(7200)), "hace 2 h")
        XCTAssertEqual(PODate.claveDia(PODate.dia("2026-12-10")!), "2026-12-10")
    }

    func testJSONValue() throws {
        let v = try JSONDecoder().decode(JSONValue.self, from: Data(#"{"a":1,"b":"x","c":[true,null],"d":{"e":2.5}}"#.utf8))
        XCTAssertEqual(v["a"]?.intValue, 1)
        XCTAssertEqual(v["c"]?.arrayValue?.first?.boolValue, true)
        XCTAssertEqual(v["d"]?["e"]?.doubleValue, 2.5)
        XCTAssertEqual(v["b"]?.resumen, "x")
    }
}
