# Personal OS para iPhone y Mac

App nativa (SwiftUI, iOS 17+ y macOS 14+) que se conecta a **tu propio servidor** de Personal OS por su API y su WebSocket. No hay
servidores intermedios: la app solo habla con la dirección que le pongas.

## Qué hace

- **Hoy**: la portada («Periódico») con lo importante del día: titular, cifras, programación y avisos de Jarvis.
- **Agenda**: eventos de hoy y de la semana, y tus tareas (crear y marcar como hechas).
- **Jarvis**: el chat único. Respuesta en directo, pasos («Ha mirado 3 cosas»), encargos a los asistentes de cada
  apartado, menciones con `@` y menú «+».
- **Bandeja**: decisiones pendientes (aprobar o rechazar, también con deslizar) y avisos del sistema.
- **Áreas**: los apartados activos de tu instancia. **Tareas** y **Entrenamiento** tienen pantalla propia en la app (tareas
  por fecha y área, crear/editar/borrar; sesión de hoy, series con descanso, semana e historial); en cada una hay enlaces
  «Ver en el panel» para lo complejo. El resto abre su pantalla del panel dentro de la app, ya con sesión.
  Desde aquí también están los ajustes de la app y cerrar sesión.
- Avisos como notificaciones locales del iPhone y enlaces `personalos://abrir?ruta=/bandeja/&aviso=123`.

## Cómo se compila

Se compila en GitHub Actions (`.github/workflows/ios.yml`, llamado «Apple») en un Mac de GitHub; no hace falta Xcode en tu ordenador.
Cada cambio en `control-center/apps/ios/` ejecuta:

1. `swift test` sobre `PersonalOSKit` (decodificación de la API, direcciones, enlaces).
2. `xcodegen generate` (el proyecto sale de `project.yml`; `PersonalOS.xcodeproj` no se guarda en git).
3. `xcodebuild` en Release para iPhone, sin firmar.
4. Un `PersonalOS.ipa` sin firmar como artefacto **`PersonalOS-ipa`** de la ejecución.
5. `xcodebuild` en Release de la app de Mac (`PersonalOSMac`, Apple Silicon), firma ad hoc y un `PersonalOS-mac.zip`
   como artefacto **`PersonalOS-mac`**.

También se puede lanzar a mano desde la pestaña Actions → Apple → Run workflow.

Estructura: `PersonalOSKit/` (paquete Swift sin UI: modelos, cliente REST, WebSocket, enlaces; con pruebas) y
`PersonalOS/` (la app: diseño «Calma», modelos de pantalla y vistas).

## Instalar en tu iPhone con SideStore

Con un Apple ID gratuito (sin cuenta de desarrollador de pago):

1. Instala **SideStore** en el iPhone siguiendo su documentación oficial (necesita el Apple ID y una VPN de
   «loopback» que la propia app configura; la app se renueva cada 7 días).
2. En GitHub: Actions → la última ejecución verde de **Apple** → Artifacts → descarga **PersonalOS-ipa** (un zip con
   `PersonalOS.ipa`) y descomprímelo.
3. Pasa el `.ipa` al iPhone (AirDrop, Archivos, iCloud…) y ábrelo con SideStore («Mis apps» → «+»). SideStore lo firma con
   tu Apple ID.
4. Para que SideStore renueve la app, ábrela de vez en cuando; con la cuenta gratuita caduca a los 7 días.

## Instalar en tu Mac

La app de Mac (Apple Silicon, macOS 14 o posterior) es solo cliente: se conecta a tu servidor igual que la del iPhone.
Comparte con ella casi todo el código; cambia la navegación: barra lateral (Inicio, Jarvis, Bandeja, Agenda, Áreas y
Ajustes) con el chat de Jarvis acoplado a la derecha (se oculta con el botón de la barra; ⌘J lo vuelve a abrir).
Atajos: ⌘N conversación nueva, ⌘J ir al chat, ⌘1…⌘6 las secciones. Los enlaces `personalos://` y los avisos locales
funcionan igual que en el iPhone.

1. En GitHub: Actions → la última ejecución verde de **Apple** → Artifacts → descarga **PersonalOS-mac** y descomprime
   el zip: sale `Personal OS.app`.
2. Muévela a **Aplicaciones**.
3. La primera vez macOS la bloqueará porque no está firmada por un desarrollador identificado (lleva solo una firma ad hoc).
   Haz clic derecho sobre la app → **Abrir** → **Abrir**. Alternativa en el Terminal:
   `xattr -dr com.apple.quarantine "/Applications/Personal OS.app"`
4. Empareja como se explica abajo. La dirección del servidor, si lo tienes en Tailscale, es del estilo
   `https://<máquina>.<tailnet>.ts.net:8444`; el Mac tiene que estar en esa red.
5. Acepta los avisos del sistema cuando los pida (Ajustes del Sistema → Notificaciones → Personal OS).

La app no usa el App Sandbox (no se distribuye por la App Store). La sesión se guarda en tu llavero de inicio de sesión;
al instalar una versión nueva macOS puede pedirte la contraseña del llavero una vez. Si no tienes servidor, mira
«Modo servidor en el Mac» más abajo.

## Modo servidor en el Mac

Solo en la app de Mac con Apple Silicon (macOS 14 o posterior). El servidor de Personal OS necesita Linux, así que la
app arranca una **máquina virtual Ubuntu Server 26.04 LTS (arm64)** con Virtualization.framework (sin Docker Desktop ni
programas de pago) y le instala Personal OS. Se activa en la pantalla de conectar («Instalar mi servidor en este Mac») o en
Ajustes → «Servidor en este Mac».

**Qué hace al instalar** (una sola vez, unos 15 a 30 minutos; los pasos se ven en directo):

1. Descarga la imagen de nube oficial de Ubuntu (`cloud-images.ubuntu.com`, unos 900 MB), comprueba su SHA-256 con la
   lista `SHA256SUMS` y la convierte de qcow2 a disco RAW (Virtualization solo lee RAW; la conversión va dentro de la
   app). El disco es de 64 GB disperso: solo ocupa lo que se escriba.
2. Crea una clave SSH propia de la app, una semilla de cloud-init (un ISO con la etiqueta `cidata`, hecho con `hdiutil`) y
   la NVRAM de EFI. Todo está en `~/Library/Application Support/PersonalOS/vm/`.
3. Arranca la máquina sin ventana (la mitad de los núcleos del Mac, de 4 a 8 GB de memoria, red NAT). cloud-init crea el
   usuario `pos` (solo entra con la clave de la app) y lanza `bin/pos-invitado` de la última versión publicada (o de
   `main` si no hay), que instala Personal OS y cuenta sus pasos («== …») por la consola virtual a `consola.log`.
4. Un reenvío (`socat`, servicio `pos-reenvio`) deja el panel en `http://<IP de la máquina>:8771`, solo visible desde este
   Mac (la red NAT de la máquina es privada), y esa dirección se añade a `CC_ALLOWED_ORIGINS` del panel. El puerto es el
   8771 porque el 8770 ya lo ocupa el panel en `127.0.0.1` dentro de la máquina.

**Gestión** (Ajustes → Servidor en este Mac): estado (máquina y `/api/v1/health`), Arrancar y Parar (primero se pide el
apagado al sistema, luego por SSH y solo al final se corta), Actualizar (vuelve a ejecutar el instalador con la última
versión), Ver registros (consola de la instalación y registros del panel), Copia de seguridad (con la máquina parada se
clona el disco a `~/Library/Application Support/PersonalOS/copias-servidor/`; para restaurar, con la app cerrada, copia
esos archivos sobre `vm/`) y Desinstalar (hay que escribir `personal-os`; borra la máquina y sus datos, no las copias).

**Usar este servidor**: el panel nuevo trae el usuario `admin` con contraseña provisional y exige cambiarla; la app te pide
la contraseña nueva, la cambia y se empareja sola.

**Segundo plano**: mientras el modo servidor está activado la app deja un icono en la barra de menús y no se cierra al
cerrar la ventana, para que la máquina siga en marcha. «Salir» apaga la máquina con orden. Puedes hacer que la app arranque
el servidor al abrirse y que se abra al iniciar sesión (Ajustes del Sistema → General → Ítems de inicio puede pedir tu
aprobación).

**Permisos**: la app lleva el permiso `com.apple.security.virtualization` (`Config/PersonalOSMac.entitlements`), que
se aplica en la firma ad hoc del CI. Sin él, Virtualization se niega a arrancar la máquina. macOS puede preguntar por el
acceso a la red local al hablar con la máquina.

**Probado solo en CI**: lo compila el CI, pero el arranque real de la máquina no se ha probado todavía; si algo falla, el
registro de la consola y `~/Library/Application Support/PersonalOS/vm/consola.log` dicen en qué paso.

## Emparejar con tu servidor

1. Abre la app y escribe la dirección de tu servidor (la misma del panel, p. ej. `https://jarvis.tu-red.ts.net`). Si
   tu servidor solo está en una red privada, el iPhone tiene que estar en ella (Tailscale, WireGuard, wifi de casa…).
2. En el panel: **Ajustes → Dispositivos → Emparejar una app**. Saldrá un código de 8 caracteres (vale 5 minutos).
3. En la app, «Con un código» y escríbelo. Alternativa: «Con mi cuenta» con tu usuario y contraseña.

La app guarda la dirección y su propio token en el llavero del sistema. Para quitarla: Áreas → engranaje → «Cerrar sesión»,
o revoca el dispositivo desde el panel (Ajustes → Dispositivos).

Para direcciones `http://` de la red local (`192.168.x.x`, `*.local`) la app permite conexiones locales sin HTTPS; fuera
de la red local exige HTTPS.

## Límites conocidos

- Sin APNs (cuenta gratuita): los avisos solo llegan mientras la app tiene conexión; si iOS la suspende, las verás al abrirla.
- Widgets: todavía no; ya existe el modelo del resumen (`GET /api/v1/resumen`) para añadirlos.
- Adjuntos y voz en el chat: aún no.
- La API que entiende la app es la `1` (`GET /api/v1/info`); si el servidor sube de versión, la app avisará.
