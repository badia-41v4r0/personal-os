#if os(macOS)
import Foundation
import Virtualization
import PersonalOSKit

/// La máquina virtual Linux (arm64) del servidor: EFI, disco RAW, semilla de cloud-init, red NAT y consola a un archivo.
/// Corre sin ventana dentro de este mismo proceso; `VZVirtualMachine` se usa siempre en el hilo principal.
@MainActor
final class MaquinaVirtual: NSObject, VZVirtualMachineDelegate {
    private var vm: VZVirtualMachine?
    private var archivoConsola: FileHandle?

    /// Se llama cuando el invitado se apaga solo o la máquina falla (con el error, si lo hubo).
    var alTerminar: ((Error?) -> Void)?

    var corriendo: Bool { vm?.state == .running }

    var detenida: Bool {
        guard let vm else { return true }
        return vm.state == .stopped || vm.state == .error
    }

    static var compatible: Bool { VZVirtualMachine.isSupported }

    func arrancar(rutas: RutasServidor, recursos: RecursosVM, consola: FileHandle) async throws {
        guard vm == nil else { throw ErrorServidor("La máquina virtual ya está en marcha.") }
        let c = VZVirtualMachineConfiguration()
        c.cpuCount = min(max(recursos.cpu, VZVirtualMachineConfiguration.minimumAllowedCPUCount),
                         VZVirtualMachineConfiguration.maximumAllowedCPUCount)
        let memoria = UInt64(recursos.memoriaMB) * 1024 * 1024
        c.memorySize = min(max(memoria, VZVirtualMachineConfiguration.minimumAllowedMemorySize),
                           VZVirtualMachineConfiguration.maximumAllowedMemorySize)

        let plataforma = VZGenericPlatformConfiguration()
        plataforma.machineIdentifier = try identificador(rutas)
        c.platform = plataforma

        let arranque = VZEFIBootLoader()
        if FileManager.default.fileExists(atPath: rutas.nvram.path) {
            arranque.variableStore = VZEFIVariableStore(url: rutas.nvram)
        } else {
            arranque.variableStore = try VZEFIVariableStore(creatingVariableStoreAt: rutas.nvram)
        }
        c.bootLoader = arranque

        let disco = try VZDiskImageStorageDeviceAttachment(url: rutas.disco, readOnly: false)
        let semilla = try VZDiskImageStorageDeviceAttachment(url: rutas.semilla, readOnly: true)
        c.storageDevices = [VZVirtioBlockDeviceConfiguration(attachment: disco),
                            VZVirtioBlockDeviceConfiguration(attachment: semilla)]

        let red = VZVirtioNetworkDeviceConfiguration()
        red.attachment = VZNATNetworkDeviceAttachment()
        if let mac = VZMACAddress(string: ServidorMacConst.macInvitado) { red.macAddress = mac }
        c.networkDevices = [red]

        c.entropyDevices = [VZVirtioEntropyDeviceConfiguration()]
        c.memoryBalloonDevices = [VZVirtioTraditionalMemoryBalloonDeviceConfiguration()]

        // Consola virtio (en Linux, /dev/hvc0): solo escritura hacia un archivo; el guion de instalación cuenta ahí sus pasos.
        let puerto = VZVirtioConsoleDeviceSerialPortConfiguration()
        puerto.attachment = VZFileHandleSerialPortAttachment(fileHandleForReading: nil, fileHandleForWriting: consola)
        c.serialPorts = [puerto]

        try c.validate()
        archivoConsola = consola
        let maquina = VZVirtualMachine(configuration: c)
        maquina.delegate = self
        vm = maquina
        do {
            try await withCheckedThrowingContinuation { (continuacion: CheckedContinuation<Void, Error>) in
                maquina.start { resultado in continuacion.resume(with: resultado) }
            }
        } catch {
            liberar()
            throw error
        }
    }

    /// Pide al invitado que se apague (como pulsar el botón de encendido). No garantiza que lo haga.
    func pedirApagado() throws {
        try vm?.requestStop()
    }

    /// Corta la máquina de golpe (como quitar la corriente).
    func forzarParada() async {
        guard let vm, vm.state != .stopped else { return }
        await withCheckedContinuation { (continuacion: CheckedContinuation<Void, Never>) in
            vm.stop { _ in continuacion.resume() }
        }
    }

    func liberar() {
        vm = nil
        try? archivoConsola?.close()
        archivoConsola = nil
    }

    /// El identificador de máquina se guarda para que sea siempre el mismo.
    private func identificador(_ rutas: RutasServidor) throws -> VZGenericMachineIdentifier {
        if let datos = try? Data(contentsOf: rutas.identificador),
           let id = VZGenericMachineIdentifier(dataRepresentation: datos) {
            return id
        }
        let id = VZGenericMachineIdentifier()
        try id.dataRepresentation.write(to: rutas.identificador, options: .atomic)
        return id
    }

    // MARK: VZVirtualMachineDelegate (se llama desde la cola principal; se salta al actor por si acaso)

    nonisolated func guestDidStop(_ virtualMachine: VZVirtualMachine) {
        Task { @MainActor in self.alTerminar?(nil) }
    }

    nonisolated func virtualMachine(_ virtualMachine: VZVirtualMachine, didStopWithError error: Error) {
        Task { @MainActor in self.alTerminar?(error) }
    }
}
#endif
