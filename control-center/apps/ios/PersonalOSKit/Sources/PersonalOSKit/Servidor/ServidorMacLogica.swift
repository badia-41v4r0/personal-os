import Foundation

// Lógica pura (sin Virtualization ni interfaz) del modo servidor del Mac: la app de Mac arranca una máquina virtual con
// Ubuntu y le instala Personal OS. Aquí viven las partes que se pueden probar: de dónde sale la imagen, qué versión
// instalar, el cloud-init que se le da a la máquina, cómo se lee lo que cuenta por su consola y cómo se encuentra su
// dirección. Lo que toca Virtualization.framework está en `PersonalOS/Servidor/`.

public enum ServidorMacConst {
    /// Usuario de Linux dentro de la máquina virtual.
    public static let usuarioInvitado = "pos"
    public static let nombreHost = "personal-os"
    /// Puerto del panel dentro de la máquina (solo en 127.0.0.1 de la máquina).
    public static let puertoPanelInvitado = 8770
    /// Puerto por el que la máquina reenvía el panel a la red NAT del Mac (socat). Es otro porque el 8770 ya lo ocupa el
    /// panel en 127.0.0.1 de la máquina.
    public static let puertoReenvio = 8771
    /// MAC fija (administrada localmente) para encontrar la dirección de la máquina en las concesiones DHCP del Mac.
    public static let macInvitado = "02:50:4f:53:00:01"
    public static let repo = "badia-41v4r0/personal-os"
    /// Disco de la máquina: se crea disperso, solo ocupa lo que se escribe.
    public static let discoBytes: UInt64 = 64 * 1024 * 1024 * 1024
    public static let espacioLibreMinimoBytes: Int64 = 12 * 1024 * 1024 * 1024
}

// MARK: - Imagen de Ubuntu

public enum ImagenUbuntu {
    /// Ubuntu Server 26.04 LTS para arm64, imagen de nube oficial (qcow2). Se elige esta porque es la única oficial
    /// que arranca por EFI con tabla de particiones; el `.tar.gz` solo trae una partición ext4 sin cargador y el
    /// `.squashfs`/`root.tar.xz` no son discos. Virtualization solo lee discos RAW: la app la convierte (ver `Qcow2`).
    public static let nombre = "ubuntu-26.04-server-cloudimg-arm64.img"
    public static let carpeta = "https://cloud-images.ubuntu.com/releases/26.04/release"
    public static var urlImagen: URL { URL(string: "\(carpeta)/\(nombre)")! }
    public static var urlSumas: URL { URL(string: "\(carpeta)/SHA256SUMS")! }

    /// El SHA-256 de `archivo` según el texto de `SHA256SUMS` (líneas `<hash> *<archivo>` o `<hash>  <archivo>`).
    public static func hashEsperado(sumas: String, archivo: String = nombre) -> String? {
        for linea in sumas.split(whereSeparator: \.isNewline) {
            let partes = linea.split(separator: " ", maxSplits: 1, omittingEmptySubsequences: true)
            guard partes.count == 2 else { continue }
            var f = partes[1].trimmingCharacters(in: .whitespaces)
            if f.hasPrefix("*") { f.removeFirst() }
            guard f == archivo else { continue }
            let h = String(partes[0]).lowercased()
            return (h.count == 64 && h.allSatisfy { $0.isHexDigit }) ? h : nil
        }
        return nil
    }
}

// MARK: - Versión que se instala

public enum VersionesServidor {
    public static let urlUltimaRelease = URL(string: "https://api.github.com/repos/\(ServidorMacConst.repo)/releases/latest")!

    /// Una etiqueta o rama que se puede pasar al guest sin peligro (va en una línea de comandos y en una URL).
    public static func refValido(_ ref: String) -> Bool {
        guard !ref.isEmpty, ref.count <= 64, !ref.contains(".."), let primero = ref.first,
              primero.isLetter || primero.isNumber else { return false }
        return ref.allSatisfy { $0.isASCII && ($0.isLetter || $0.isNumber || ".-_/".contains($0)) }
    }

    /// El `tag_name` de la respuesta de `GET /releases/latest`, si es válido.
    public static func refDeRelease(_ json: Data) -> String? {
        guard let obj = try? JSONSerialization.jsonObject(with: json) as? [String: Any],
              let tag = obj["tag_name"] as? String, refValido(tag) else { return nil }
        return tag
    }

    /// Qué instalar: la última release si se pudo leer, y si no la rama `main`.
    public static func resolver(respuestaGitHub: Data?) -> String {
        if let d = respuestaGitHub, let tag = refDeRelease(d) { return tag }
        return "main"
    }

    public static func urlPosInvitado(ref: String) -> URL? {
        guard refValido(ref) else { return nil }
        return URL(string: "https://raw.githubusercontent.com/\(ServidorMacConst.repo)/\(ref)/bin/pos-invitado")
    }
}

// MARK: - Recursos de la máquina

public struct RecursosVM: Equatable, Sendable {
    public let cpu: Int
    public let memoriaMB: Int

    /// La mitad de los núcleos (de 2 a 8) y de 4 a 8 GB de memoria según la del Mac.
    public static func calcular(nucleos: Int, memoriaFisicaBytes: UInt64) -> RecursosVM {
        let cpu = max(2, min(8, nucleos / 2))
        let gb = Double(memoriaFisicaBytes) / 1_073_741_824
        let mem: Int
        if gb >= 32 { mem = 8192 } else if gb >= 16 { mem = 6144 } else { mem = 4096 }
        return RecursosVM(cpu: cpu, memoriaMB: mem)
    }
}

// MARK: - Estado que se guarda en disco

public struct EstadoServidorMac: Codable, Equatable, Sendable {
    /// Disco, semilla de cloud-init, NVRAM y clave SSH creados.
    public var preparada = false
    /// El instalador de la máquina llegó a `POS-LISTO`.
    public var instalada = false
    /// El modo servidor está activo: la app arranca la máquina al abrirse.
    public var activado = false
    public var arrancarAlAbrir = true
    /// Ya se cambió la contraseña inicial (admin/admin) del panel de esta máquina.
    public var contrasenaElegida = false
    public var ref: String?
    public var ultimaIP: String?
    public var idInstancia = UUID().uuidString.lowercased()

    public init() {}

    enum CodingKeys: String, CodingKey {
        case preparada, instalada, activado, arrancarAlAbrir, contrasenaElegida, ref, ultimaIP, idInstancia
    }

    public init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        preparada = try c.decodeIfPresent(Bool.self, forKey: .preparada) ?? false
        instalada = try c.decodeIfPresent(Bool.self, forKey: .instalada) ?? false
        activado = try c.decodeIfPresent(Bool.self, forKey: .activado) ?? false
        arrancarAlAbrir = try c.decodeIfPresent(Bool.self, forKey: .arrancarAlAbrir) ?? true
        contrasenaElegida = try c.decodeIfPresent(Bool.self, forKey: .contrasenaElegida) ?? false
        ref = try c.decodeIfPresent(String.self, forKey: .ref)
        ultimaIP = try c.decodeIfPresent(String.self, forKey: .ultimaIP)
        idInstancia = try c.decodeIfPresent(String.self, forKey: .idInstancia) ?? UUID().uuidString.lowercased()
    }
}

// MARK: - Lo que cuenta la máquina por su consola

public struct PasoInstalacion: Equatable, Identifiable, Sendable {
    public enum Estado: Equatable, Sendable { case hecho, enCurso, fallido }
    public let id: Int
    public let titulo: String
    public var estado: Estado
}

public struct ProgresoConsola: Equatable, Sendable {
    public var pasos: [PasoInstalacion] = []
    public var ip: String?
    public var listo = false
    public var puerto: Int?
    public var error: String?

    public static let vacio = ProgresoConsola()
}

public enum Consola {
    /// Lee el texto de la consola. Cada paso empieza con `== `; `POS-INICIO` reinicia la cuenta (nueva ejecución);
    /// `POS-IP=a.b.c.d` es la dirección de la máquina; `POS-LISTO puerto=N` cierra la instalación y
    /// `POS-ERROR texto` la da por fallida.
    public static func analizar(_ texto: String) -> ProgresoConsola {
        var p = ProgresoConsola()
        for cruda in texto.split(whereSeparator: \.isNewline) {
            let linea = limpiar(String(cruda))
            if linea == "POS-INICIO" {
                p.pasos = []; p.listo = false; p.puerto = nil; p.error = nil
            } else if linea.hasPrefix("== ") {
                let titulo = linea.dropFirst(3).trimmingCharacters(in: .whitespaces)
                if !titulo.isEmpty { p.pasos.append(PasoInstalacion(id: p.pasos.count, titulo: titulo, estado: .hecho)) }
            } else if linea.hasPrefix("POS-IP=") {
                let ip = String(linea.dropFirst(7)).trimmingCharacters(in: .whitespaces)
                if Concesiones.esIPv4(ip) { p.ip = ip }
            } else if linea.hasPrefix("POS-LISTO") {
                p.listo = true
                p.error = nil
                if let r = linea.range(of: "puerto=") {
                    p.puerto = Int(linea[r.upperBound...].prefix { $0.isNumber })
                }
            } else if linea.hasPrefix("POS-ERROR") {
                p.error = String(linea.dropFirst(9)).trimmingCharacters(in: .whitespaces)
                if p.error?.isEmpty == true { p.error = "La instalación ha fallado." }
                p.listo = false
            }
        }
        if !p.pasos.isEmpty {
            let i = p.pasos.count - 1
            if p.error != nil { p.pasos[i].estado = .fallido }
            else if !p.listo { p.pasos[i].estado = .enCurso }
        }
        return p
    }

    /// Quita caracteres de control (retornos de carro, códigos de color) de una línea de consola.
    static func limpiar(_ s: String) -> String {
        var fuera = ""
        var enEscape = false
        for c in s.unicodeScalars {
            if enEscape {
                if (c.value >= 0x40 && c.value <= 0x7E) && c != "[" { enEscape = false }
                continue
            }
            if c.value == 0x1B { enEscape = true; continue }
            if c.value < 0x20 && c != "\t" { continue }
            fuera.unicodeScalars.append(c)
        }
        return fuera.trimmingCharacters(in: .whitespaces)
    }

    /// Las últimas `n` líneas, para enseñarlas en la app.
    public static func ultimasLineas(_ texto: String, _ n: Int) -> String {
        let lineas = texto.split(omittingEmptySubsequences: false, whereSeparator: \.isNewline).map { limpiar(String($0)) }
        return lineas.suffix(n).joined(separator: "\n")
    }
}

// MARK: - Dirección de la máquina

public enum Concesiones {
    public static func esIPv4(_ s: String) -> Bool {
        let partes = s.split(separator: ".", omittingEmptySubsequences: false)
        return partes.count == 4 && partes.allSatisfy { p in
            if let n = Int(p), (0...255).contains(n), p.count <= 3 { return true }
            return false
        }
    }

    /// `2:50:4f:53:0:1` → `02:50:4f:53:00:01` (el archivo de concesiones quita los ceros a la izquierda).
    public static func normalizaMAC(_ s: String) -> String? {
        let partes = s.trimmingCharacters(in: .whitespaces).split(separator: ":", omittingEmptySubsequences: false)
        guard partes.count == 6 else { return nil }
        var fuera: [String] = []
        for p in partes {
            guard let n = UInt8(p, radix: 16) else { return nil }
            fuera.append(String(format: "%02x", n))
        }
        return fuera.joined(separator: ":")
    }

    /// La dirección que el DHCP de macOS (`/var/db/dhcpd_leases`) dio a esa MAC; si hay varias, la concesión más reciente.
    public static func ip(deMac mac: String, en texto: String) -> String? {
        guard let objetivo = normalizaMAC(mac) else { return nil }
        var mejor: (lease: UInt64, ip: String)?
        for bloque in texto.components(separatedBy: "}") {
            var ip: String?
            var hw: String?
            var lease: UInt64 = 0
            for l in bloque.split(whereSeparator: \.isNewline) {
                let t = l.trimmingCharacters(in: .whitespaces)
                if t.hasPrefix("ip_address=") {
                    ip = String(t.dropFirst("ip_address=".count))
                } else if t.hasPrefix("hw_address=") {
                    hw = t.dropFirst("hw_address=".count).split(separator: ",").last.map(String.init)
                } else if t.hasPrefix("lease=0x") {
                    lease = UInt64(t.dropFirst("lease=0x".count), radix: 16) ?? 0
                }
            }
            guard let ip, esIPv4(ip), let hw, normalizaMAC(hw) == objetivo else { continue }
            if mejor == nil || lease >= mejor!.lease { mejor = (lease, ip) }
        }
        return mejor?.ip
    }
}

// MARK: - cloud-init

public enum CloudInit {
    /// `meta-data` de la semilla NoCloud. El `instance-id` fijo hace que cloud-init configure solo la primera vez.
    public static func metaData(idInstancia: String) -> String {
        "instance-id: pos-\(idInstancia)\nlocal-hostname: \(ServidorMacConst.nombreHost)\n"
    }

    static func claveSegura(_ clave: String) -> String? {
        let c = clave.trimmingCharacters(in: .whitespacesAndNewlines)
        guard c.hasPrefix("ssh-ed25519 "), !c.contains("\n"), !c.contains("\""), !c.contains("'") else { return nil }
        return c
    }

    static func zonaSegura(_ zona: String) -> String {
        let ok = !zona.isEmpty && zona.count <= 64 && zona.allSatisfy { $0.isASCII && ($0.isLetter || $0.isNumber || "_+-/".contains($0)) }
        return ok ? zona : "UTC"
    }

    /// `user-data`: crea el usuario `pos` (sudo sin contraseña, solo con la clave SSH de la app), un swap de 4 GB, deja
    /// los guiones y servicios de la máquina y lanza la instalación de Personal OS. Devuelve nil si la clave no es válida.
    public static func userData(clavePublica: String, ref: String, zonaHoraria: String) -> String? {
        guard let clave = claveSegura(clavePublica) else { return nil }
        let refSeguro = VersionesServidor.refValido(ref) ? ref : "main"
        let zona = zonaSegura(zonaHoraria)
        func archivo(_ ruta: String, _ permisos: String, _ contenido: String) -> String {
            "  - path: \(ruta)\n    permissions: \"\(permisos)\"\n    content: |\n" + indentar(contenido, 6)
        }
        let servicioInstalar = unidadInstalar.replacingOccurrences(of: "@@REF@@", with: refSeguro)
        var s = """
        #cloud-config
        hostname: \(ServidorMacConst.nombreHost)
        timezone: \(zona)
        ssh_pwauth: false
        disable_root: true
        users:
          - name: \(ServidorMacConst.usuarioInvitado)
            gecos: Personal OS
            shell: /bin/bash
            groups: [sudo]
            sudo: ALL=(ALL) NOPASSWD:ALL
            lock_passwd: true
            ssh_authorized_keys:
              - \(clave)
        swap:
          filename: /swap.img
          size: 4294967296
        write_files:

        """
        s += [
            archivo("/usr/local/bin/pos-ip", "0755", scriptIP),
            archivo("/usr/local/bin/pos-origen", "0755", scriptOrigen),
            archivo("/usr/local/bin/pos-ip-consola", "0755", scriptIPConsola),
            archivo("/usr/local/bin/pos-aprovisionar", "0755", scriptAprovisionar),
            archivo("/etc/systemd/system/pos-aprovisionar.service", "0644", servicioInstalar),
            archivo("/etc/systemd/system/pos-reenvio.service", "0644", unidadReenvio),
            archivo("/etc/systemd/system/pos-consola.service", "0644", unidadConsola),
        ].joined()
        s += """
        runcmd:
          - systemctl daemon-reload
          - systemctl enable pos-consola.service
          - systemctl enable pos-aprovisionar.service
          - systemctl start --no-block pos-aprovisionar.service

        """
        return s
    }

    static func indentar(_ texto: String, _ n: Int) -> String {
        let sangria = String(repeating: " ", count: n)
        var salida = ""
        for linea in texto.split(omittingEmptySubsequences: false, whereSeparator: \.isNewline) {
            salida += (linea.isEmpty ? "" : sangria + linea) + "\n"
        }
        return salida
    }

    // Guiones que quedan dentro de la máquina. Texto literal (las `$` son de bash, no de Swift).

    /// Dirección IPv4 de la máquina en la red NAT del Mac.
    static let scriptIP = #"""
    #!/bin/sh
    ip -4 route get 1.1.1.1 2>/dev/null | sed -n 's/.* src \([0-9.]*\).*/\1/p' | head -n 1
    """# + "\n"

    /// Permite al Mac abrir el panel: añade http://IP:8771 a CC_ALLOWED_ORIGINS (las peticiones con cookie de la vista
    /// web comprueban el origen) y reinicia el panel si hizo falta. Quita las direcciones antiguas de ese puerto.
    static let scriptOrigen = #"""
    #!/usr/bin/env bash
    set -eu
    IP="${1:-$(/usr/local/bin/pos-ip)}"
    [ -n "$IP" ] || exit 1
    SEC=/home/pos/personal-os/data/control-center/secrets.env
    [ -f "$SEC" ] || exit 1
    ORI="http://$IP:8771"
    ACT=$(sed -n 's/^CC_ALLOWED_ORIGINS=//p' "$SEC" | tail -n 1)
    BASE=$(printf '%s' "$ACT" | tr ',' '\n' | grep -v ':8771$' | paste -sd, - || true)
    NUEVO="${BASE:+$BASE,}$ORI"
    [ "$NUEVO" != "$ACT" ] || exit 0
    TMP=$(mktemp)
    grep -v '^CC_ALLOWED_ORIGINS=' "$SEC" > "$TMP" || true
    printf 'CC_ALLOWED_ORIGINS=%s\n' "$NUEVO" >> "$TMP"
    cat "$TMP" > "$SEC"
    rm -f "$TMP"
    UID_POS=$(id -u pos)
    INST=$(sed -n 's/^POS_INSTANCE=//p' /home/pos/personal-os/.env 2>/dev/null | tail -n 1)
    runuser -u pos -- env "XDG_RUNTIME_DIR=/run/user/$UID_POS" "DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/$UID_POS/bus" \
      systemctl --user restart "${INST:-pos}-cc-backend.service" || true
    """# + "\n"

    /// En cada arranque cuenta por la consola cuál es su dirección y deja el panel accesible desde ella.
    static let scriptIPConsola = #"""
    #!/bin/sh
    ip=""
    for _ in $(seq 1 90); do
      ip=$(/usr/local/bin/pos-ip)
      [ -n "$ip" ] && break
      sleep 1
    done
    [ -n "$ip" ] || exit 0
    if [ -w /dev/hvc0 ]; then echo "POS-IP=$ip" > /dev/hvc0; fi
    /usr/local/bin/pos-origen "$ip" >/dev/null 2>&1 || true
    exit 0
    """# + "\n"

    /// Instala o actualiza Personal OS (el mismo guion para la primera vez, reintentar y actualizar).
    static let scriptAprovisionar = #"""
    #!/usr/bin/env bash
    # Uso: pos-aprovisionar [etiqueta|rama]. Se puede repetir. Todo lo que cuenta va a la consola (/dev/hvc0) y a un registro.
    set -uo pipefail
    REF="${1:-main}"
    CON=/dev/hvc0
    [ -w "$CON" ] || CON=/dev/null
    exec > >(tee -a /var/log/pos-aprovisionar.log "$CON") 2>&1
    fallo() { echo "POS-ERROR $*"; sleep 2; exit 1; }
    echo "POS-INICIO"
    export DEBIAN_FRONTEND=noninteractive
    # Mientras trabaja, una señal de vida cada minuto (así se ve que no está colgado).
    ( while sleep 60; do echo "… sigue trabajando ($(date +%H:%M))"; done ) &
    VIDA=$!
    trap 'kill $VIDA 2>/dev/null' EXIT

    echo "== Preparando el sistema"
    # cloud-init y las actualizaciones automáticas del primer arranque usan apt a la vez: se les espera.
    cloud-init status --wait >/dev/null 2>&1 || true
    systemctl stop unattended-upgrades.service apt-daily.service apt-daily-upgrade.service >/dev/null 2>&1 || true
    echo "Comprobando la conexión a internet…"
    curl -4 -fsS -m 20 -o /dev/null https://ports.ubuntu.com/ || fallo "La máquina virtual no tiene internet (no llega a ports.ubuntu.com)"
    APT=(apt-get -o Acquire::ForceIPv4=true -o DPkg::Lock::Timeout=900 -o Acquire::Retries=3 -o Acquire::http::Timeout=30 -o Acquire::https::Timeout=30)
    dpkg --configure -a || true
    ok=0
    for i in 1 2 3 4 5 6; do
      echo "Instalando paquetes básicos (intento $i)…"
      if "${APT[@]}" update -q && "${APT[@]}" install -y -q socat curl ca-certificates jq; then ok=1; break; fi
      sleep 10
    done
    [ "$ok" = 1 ] || fallo "No se pudieron instalar los paquetes básicos: ¿tiene internet la máquina virtual?"
    systemctl enable --now pos-reenvio.service >/dev/null 2>&1 || fallo "No se pudo activar el reenvío del panel hacia el Mac"

    echo "== Descargando el instalador"
    RAW="https://raw.githubusercontent.com/badia-41v4r0/personal-os"
    USAR="$REF"
    if ! curl -fsSL --retry 3 "$RAW/$REF/bin/pos-invitado" -o /tmp/pos-invitado; then
      USAR=main
      curl -fsSL --retry 3 "$RAW/main/bin/pos-invitado" -o /tmp/pos-invitado || fallo "No se pudo descargar el instalador desde GitHub"
    fi
    chmod 755 /tmp/pos-invitado

    sudo -u pos -H /tmp/pos-invitado --ref "$USAR" --puerto 8770 2>&1 | sed '/^POS-LISTO/d'
    rc=${PIPESTATUS[0]}
    [ "$rc" = 0 ] || fallo "La instalación de Personal OS ha fallado (código $rc). Pulsa Reintentar o mira el registro."

    echo "== Abriendo el panel al Mac"
    /usr/local/bin/pos-origen || fallo "No se pudo permitir el acceso del Mac al panel"
    mkdir -p /var/lib
    touch /var/lib/pos-listo
    sleep 1
    echo "POS-IP=$(/usr/local/bin/pos-ip)"
    echo "POS-LISTO puerto=8770"
    sleep 2
    """# + "\n"

    static let unidadInstalar = #"""
    [Unit]
    Description=Instalación de Personal OS
    After=network-online.target cloud-final.service
    Wants=network-online.target
    ConditionPathExists=!/var/lib/pos-listo

    [Service]
    Type=oneshot
    TimeoutStartSec=infinity
    ExecStart=/usr/local/bin/pos-aprovisionar @@REF@@

    [Install]
    WantedBy=multi-user.target
    """# + "\n"

    /// Solo la red NAT del Mac llega a la máquina; por eso basta escuchar en todas las interfaces.
    static let unidadReenvio = #"""
    [Unit]
    Description=Reenvío del panel de Personal OS hacia el Mac
    After=network.target

    [Service]
    ExecStart=/usr/bin/socat TCP-LISTEN:8771,fork,reuseaddr TCP:127.0.0.1:8770
    Restart=always
    RestartSec=3

    [Install]
    WantedBy=multi-user.target
    """# + "\n"

    static let unidadConsola = #"""
    [Unit]
    Description=Dirección de la máquina para el Mac
    After=network-online.target
    Wants=network-online.target

    [Service]
    Type=oneshot
    ExecStart=/usr/local/bin/pos-ip-consola

    [Install]
    WantedBy=multi-user.target
    """# + "\n"
}
