# Cambios

Todas las versiones de Personal OS. Se sigue [versionado semántico](https://semver.org/lang/es/): mientras la versión
sea 0.x, una versión menor (0.**2**.0) puede traer cambios que pidan hacer algo al actualizar; siempre se explican en
«Al actualizar». La versión actual está en el archivo `VERSION`.

## [Sin publicar]

### Novedades

- **App de iPhone.** Cliente nativo (SwiftUI) de tu propio servidor: Inicio, Jarvis, Bandeja (aprobar o rechazar),
  Agenda y tus áreas (el panel dentro de la app, sin volver a entrar). Se empareja con un código del panel, recibe los
  avisos en directo mientras está abierta y abre la pantalla de cada aviso. Se compila en GitHub Actions y se instala
  con tu Apple ID gratuito y SideStore: `control-center/apps/ios/LEEME.md`.
- **App de Windows.** Cliente nativo (WinUI 3, sin instalador: se descomprime y se abre `PersonalOS.exe`) de tu propio
  servidor: Inicio, Jarvis (respuesta en directo, encargos y menciones con `@`), Bandeja (aprobar o rechazar), Agenda y
  tus áreas (el panel dentro de la app, ya con sesión). Avisos como notificaciones de Windows mientras está abierta. Va
  sin firmar (SmartScreen: «Más información → Ejecutar de todas formas»). Se compila en GitHub Actions para x64 y
  ARM64: `control-center/apps/windows/LEEME.md`.
- **Servidor en el Mac.** La app de Mac (Apple Silicon) puede ejecutar tu propio servidor de Personal OS dentro de una
  máquina virtual Ubuntu 26.04 (Virtualization.framework, sin Docker Desktop): lo descarga, lo instala y lo gestiona
  (arrancar, parar, actualizar, copia de seguridad, desinstalar), y se queda en la barra de menús. Ver
  `control-center/apps/ios/LEEME.md`.
- **Panel rediseñado («Calma»).** Colores y tipografía nuevos, claro y oscuro. Navegación por la barra de abajo en el
  móvil (Inicio, Agenda, Jarvis, Bandeja, Áreas) y lateral en el ordenador, con tus áreas y Conocimiento. En el
  ordenador el chat se puede acoplar a un lado de la página (pantalla dividida). Inicio es una portada de periódico
  con edición de mañana y de noche, hecha con tus datos reales. La Bandeja pasa a ser un triaje: primero lo que
  espera tu decisión, con qué pasa si apruebas o rechazas y unos segundos para deshacer; luego los avisos y las
  solicitudes. La Agenda abre en el día, con línea de tiempo y huecos libres. Todas las áreas comparten cabecera.
  No se pierde ninguna función.
- **Preparado para las apps nativas.** Las apps de iPhone, Mac y Windows (en camino) entran con tu usuario y
  contraseña o con un código de emparejamiento que sacas en Ajustes → Tú y tu cuenta → Dispositivos. Ahí ves también
  todas tus sesiones abiertas (apps y navegadores) y puedes cerrar cualquiera. La API está documentada en
  `control-center/docs/openapi.json`.
- **Chat único (de prueba, se activa en Ajustes).** Un solo chat con tu asistente, que pasa a orquestar: los
  asistentes de cada apartado (Agenda, Educación, Finanzas…) trabajan para él. Le encarga a cada uno lo suyo, ves
  cada encargo con su estado y lo que ha hecho, y con el «+» o escribiendo «@» mencionas a un asistente para que se
  lo pase. Cada asistente sigue viendo solo su apartado. Las conversaciones antiguas de cada apartado quedan para leer.
- **Avisos para las apps.** Cada aviso llega al momento a las apps abiertas, y en Ajustes → Avisos puedes hacer que,
  en un iPhone con el panel instalado desde Safari, tocar el aviso abra la app nativa en la misma pantalla. Nuevo
  resumen ligero (`/api/v1/resumen`) para los widgets: próximos eventos, tareas, entregas y lo que espera tu decisión.

### Cambios

- **Telegram se retira:** los avisos llegan a la Bandeja del panel y a las apps (Web Push en el iPhone). Desaparecen el
  módulo «Avisos por Telegram», sus campos en Ajustes → Conexiones, el endpoint `/v1/notify/telegram` del Host Agent,
  el interruptor «Respuesta también por Telegram» del chat y la importación de CSV de Hevy desde la bandeja del bot.
  `bin/telegram-send.sh` pasa a ser `bin/avisar.sh`, que solo deja el aviso en la carpeta de avisos del panel.

- **Node 26.** El panel se compila y se prueba con Node 26 (LTS); el mínimo pasa de 20 (ya sin soporte) a 22. La
  imagen de los motores usa `node:26` y la integración continua usa las versiones de las acciones de GitHub que ya no
  dependen de Node 20.

### Al actualizar
### Al actualizar

- La base se actualiza sola (migraciones 0024 a 0026). Hace falta Node 22 o más en el PC (recomendado 26): `node -v`.
- La imagen de los motores se reconstruye (`node:26`).
- `TELEGRAM_BOT_TOKEN` y `TELEGRAM_CHAT_ID` en `.env` ya no se usan y se pueden borrar.

## [0.1.5] — 2026-12-10

### Novedades

- **Gmail y Google Calendar por los servidores MCP de Google.** Google exige a los agentes de IA usar sus servidores
  MCP en vez de la API desde el 1/2/2027, y Personal OS ya lo hace: leer correo, borradores, la agenda y los eventos
  de Jarvis van por ahí. El correo usa el endpoint de Google que ni siquiera tiene enviar. Los eventos de Jarvis se
  apuntan en `secrets/gcal-propios.json` (el MCP no guarda la marca dentro del evento). Si Google pide tu confirmación
  para borrar un evento, Jarvis te avisa y lo borras tú. Guía: `docs/google-mcp.md`.
- **Compras: tu lista de cosas por comprar.** Nuevo apartado con carpetas y subcarpetas a tu gusto (Airsoft; Ropa →
  Gym, Outfit verano; Muebles…). Cada cosa lleva enlace, foto, precio, cantidad, talla, tienda, prioridad y estado
  (pendiente, comprado, descartado). Pegas el enlace y se rellena lo que publique la tienda (muchas grandes no lo
  dejan; entonces, a mano). La foto también puedes subirla tú (del ordenador, de la cámara del móvil o pegándola
  con Ctrl+V); las grandes se reducen antes de subirlas. Cada carpeta suma lo pendiente suyo y de sus subcarpetas. Se mueve arrastrando y, al
  comprar algo, puedes apuntarlo en Estilo de vida por la garantía. Tiene su asistente, y Jarvis puede apuntar cosas
  («apúntame unas botas en Airsoft»), pero te pregunta antes de crear una carpeta nueva.
- **«Hazla a mano» ya viene preparada.** Cuando una solicitud no se puede automatizar (captcha, «Solicitud sencilla»
  de LinkedIn, oferta que no se encuentra…), Jarvis encarga igualmente el CV y la carta a medida y unas respuestas a
  las preguntas típicas de esa oferta (las comprueba el mismo verificador). En la solicitud tienes el enlace al
  formulario, los documentos para descargar, tus datos y las respuestas con un botón de copiar, y «Ya la he enviado»
  para pasar la candidatura a aplicada con su seguimiento.
- **Solicitudes en webs de empleo que piden cuenta (Workday, SuccessFactors, Taleo…).** Si lo activas en Carrera →
  Perfil para solicitudes, Jarvis crea la cuenta con tu email y una contraseña que genera y guarda el Host Agent (el
  agente nunca la ve), confirma el correo de verificación leyendo tu Gmail (solo recibe el enlace o el código de ese
  portal) y avanza por las páginas del formulario. Solo puede pulsar botones que avanzan o entran (Siguiente, Crear
  cuenta…): el envío sigue siendo tuyo al aprobar, y en la revisión ves también lo que se guardó en las páginas
  anteriores. Las cuentas y sus contraseñas están en Carrera → Cuentas en portales de empleo. Si hay captcha, pasa a
  «Hazla a mano» con todo preparado.
- **CV maestro a partir de varios CV.** En Carrera eliges qué CV usar (todos marcados por defecto) y Jarvis los
  junta: un mismo puesto queda una sola vez con todos sus logros, sin repetidos. Si dos CV no coinciden (fechas,
  cargo…), gana el más reciente y verás la lista de conflictos para revisarla. Al volver a sacarlo, lo que ya
  corregiste a mano en el maestro se conserva (casilla «Conservar lo que ya tengo»).
- **Solicitar ofertas vistas en LinkedIn.** Pega el enlace de la oferta (o usa el del radar): Jarvis lee su ficha
  pública y busca el formulario en la web de empleo de la empresa (Greenhouse, Lever, Ashby, Workable, SmartRecruiters,
  Personio, Recruitee y, si no está ahí, con búsqueda web). El ordenador aislado solo podrá abrir ese dominio. Si la
  oferta es de «Solicitud sencilla», está cerrada o la web pide crear una cuenta, verás «Hazla a mano» con el motivo.
- **Radar de ofertas más fino.** Lee la ficha pública de las ofertas que prometen: descarta las cerradas, sabe si son en
  remoto (y no les resta por la ciudad), puntúa también por la descripción y marca las que solo se pueden solicitar en
  LinkedIn. Nuevo botón **Solicitar** en cada oferta de Carrera.
- **Tableros de empresas en el radar.** Añade en `Sistema/ofertas.md` una sección «Tableros» (`- greenhouse: anthropic`)
  y el radar seguirá directamente las ofertas de esas empresas, con el enlace al formulario.

- **CV y carta a medida para cada oferta.** En Carrera → CV maestro, sácalo de tu PDF, revísalo y guárdalo: es la única
  fuente. Después, cada candidatura (y «Solicitar» en el radar) prepara un CV adaptado a la oferta y una carta en su
  idioma; un verificador marca en rojo lo que no salga de tu CV maestro (empresas, fechas, cifras, habilidades…). Los
  revisas, los editas y, al aprobarlos, se generan en PDF y se adjuntan a la solicitud.

### Al actualizar

- **Google (Gmail y Calendar):** en Google Cloud Console activa las API **Gmail MCP** y **Google Calendar MCP** y
  marca tu cliente OAuth como **«Use this client for an AI-powered agent»** (`docs/google-mcp.md`). Después, una vez,
  `python3 collectors/gcal.py migrar-marcas` para que Jarvis siga reconociendo los eventos que ya había creado.
  Y aprueba en Google que lea tu correo y escriba en tu calendario: `python3 collectors/gmcp.py aprobar` (y
  `--cuenta secundaria` si la tienes) y `python3 collectors/gmcp.py aprobar --calendario`, eligiendo «Always allow
  this tool». Borrar eventos pedirá tu confirmación en Google cada vez: Jarvis te avisa y lo borras tú.
- Compras viene activo en instalaciones nuevas. Si ya habías elegido tus módulos, actívalo en Ajustes → Módulos.
- Para los PDF a medida hace falta **Typst** en el PC (`sudo pacman -S typst` en Arch, o el paquete de tu distribución).
- Las cuentas en portales de empleo están **desactivadas** hasta que marques la casilla en Carrera → Perfil para
  solicitudes (el email del perfil tiene que ser el de tu Gmail conectado, para leer la verificación).
- Si quieres seguir tableros de empresas, añade a tu `Jarvis/Sistema/ofertas.md` la sección `## Tableros (ats: nombre
  corto de la empresa)` (está en la plantilla). Sin ella, el radar funciona como antes.

### Arreglos

- **El panel se quedaba colgado al pulsar «Sacarlo de mi CV»** (y, con mala suerte, cuando dos acciones se
  auditaban a la vez). La auditoría ya solo bloquea al guardar, nunca a mitad de una petición.
- **Las solicitudes de empleo ya no se quedan «en cola» para siempre.** La preparación arrancaba antes de que la
  solicitud estuviera guardada y moría sin avisar; como solo se admitía una a la vez, bloqueaba todas las demás.
  Ahora hay una **cola**: pide varias y se preparan de una en una (verás su puesto en la cola). Las que se cortan al
  reiniciar se reintentan solas.


## [0.1.4] — 2026-11-26

### Novedades

- **Tu asistente da soporte del Personal OS.** En Inicio, pregúntale cómo usar o configurar algo («¿cómo conecto
  OpenCode?»): busca en la documentación de uso (lecturas `help.search` y `help.read`, solo guías para el usuario) y
  responde con los pasos y la guía de la que salen, en lugar de improvisar.
- **OpenCode como motor propio, no solo OpenRouter.** En Ajustes → Motor de IA, el motor «OpenCode» acepta la clave de
  opencode.ai: modelos `opencode-go/…` (suscripción OpenCode Go) y `opencode/…` (OpenCode Zen, por uso). La clave de
  OpenRouter sigue valiendo para `openrouter/…` y ahora es opcional. Cada turno recibe solo la clave del servicio de
  su modelo; cada clave se puede quitar por separado. La suscripción Go no cuenta para el límite de gasto mensual.
- **Guía de motores de IA reescrita** (`docs/motores-de-ia.md`): paso a paso por motor, qué modelos poner, el límite de
  gasto y una tabla de errores frecuentes.

### Al actualizar

- Si usabas OpenRouter, nada que hacer: tu clave y tus modelos `openrouter/…` siguen igual. Los modelos de OpenCode
  deben llevar prefijo (`opencode/`, `opencode-go/` u `openrouter/`); uno sin prefijo da un error que lo explica.

## [0.1.3] — 2026-11-26

### Novedades

- **Consumo de los motores en la barra lateral.** Debajo de «Tiempo real», un anillo por motor (Claude, Flash, Opus,
  Codex) con el porcentaje gastado de su límite más lleno; ámbar desde el 85 %, atenuado si el dato tiene más de un día.
  Al pasar el ratón enseña cada periodo y cuándo se reinicia; al pulsarlo lleva a Ajustes → Sistema. Solo salen los
  motores con lectura.

## [0.1.2] — 2026-11-26

### Novedades

- **Editar y borrar tareas.** En Tareas, cada tarea pendiente tiene un lápiz para cambiar su texto, su fecha (o
  quitarla) y su área en la propia fila, y una papelera que pide confirmación antes de borrar. Jarvis y el asistente de
  Agenda también pueden hacerlo cuando se lo pides (`task.edit` y `task.delete`), y se puede deshacer.

### Arreglos

- **Tareas repetidas:** con dos tareas del mismo texto (por ejemplo, una hecha y otra nueva igual), la copia
  `Tareas.md` se rehacía en cada sincronización y saltaba sin parar el aviso «Tareas.md es una copia de la base de datos».

## [0.1.1] — 2026-11-26

### Novedades

- **Constructor.** Un asistente nuevo del chat que personaliza el propio panel: le pides un apartado nuevo, otro
  aspecto o un ajuste de un agente y lo hace él, sin que toques código ni la terminal. Trabaja en una copia del panel,
  en tu PC y encerrado (no ve tus datos reales, tu vault real ni tus secretos), y te lo enseña en una **vista previa**
  en `/vista-previa/`, con una copia de tus datos. Si te gusta, **Aplicar cambios**; si no, le pides ajustes o lo
  descartas. Solo puede haber una personalización abierta a la vez. Viene activo en las instalaciones nuevas (Ajustes →
  Módulos para apagarlo).
- **Aplicar sin quedarte tirado.** Antes de cada cambio se hace una copia de seguridad (base de datos, vault y
  configuración). El panel se compila aparte, se reinicia y se comprueba que responde; si no, vuelve solo al código, a
  la web y a la base de antes. Mientras tanto, el panel enseña «Aplicando cambios…» y, al volver, cómo ha ido. El
  Constructor sigue trabajando aunque el panel se reinicie a mitad.
- **Ajustes → Versiones.** Busca y aplica versiones nuevas de Personal OS conservando tus personalizaciones (si chocan,
  el Constructor las junta en una vista previa), deshaz cualquier personalización y vuelve a una copia de seguridad
  (también la vault, sin borrar la actual). Todo sin terminal.
- `bin/pos actualizar` usa el mismo mecanismo: copia de seguridad completa y vuelta atrás si el panel no arranca.

### Al actualizar

- Esta vez, desde la terminal: `git pull && bin/pos actualizar` (a partir de aquí, las siguientes ya se pueden hacer
  desde Ajustes → Versiones).
- El Constructor necesita **bubblewrap** (`bwrap`): `sudo pacman -S bubblewrap`, `sudo apt install bubblewrap` o el
  equivalente de tu distribución. `bin/pos comprobar` dice si falta.
- Si ya tenías módulos elegidos, el Constructor llega apagado: actívalo en Ajustes → Módulos.

## [0.1.0] — 2026-11-26

Primera versión numerada. Hasta ahora el repositorio se publicaba sin versiones: esta recoge todo lo anterior y lo
nuevo de estos días.

### Novedades

- **Máquinas locales (VirtualBox).** En Ajustes → Ordenadores puedes conectar tus propias máquinas virtuales, por
  ejemplo la que pide una asignatura con su propio software. Un asistente de cuatro pasos crea una clave solo para esa
  máquina y una redirección de puerto que solo se alcanza desde tu PC, te da los comandos para pegar dentro de la
  máquina (la contraseña de la máquina nunca pasa por el panel), prueba la conexión y te deja elegir qué agentes la
  usan y con qué notas. Desde el panel también la enciendes, la reanudas, la apagas y ves su pantalla.
- **Herramientas `vm_*` para los agentes** con la capacidad «ordenador»: comandos, archivos, copiar desde la vault o tus
  entregables y hacia tus entregables, capturas, ratón y teclado, y leer webs con el navegador de la máquina y la sesión
  que hayas abierto en él. Todo queda en la auditoría.
- **Tutor:** nuevo modo para trabajar en esas máquinas (crear, probar y sacar los resultados a `/entregables`).

### Arreglos

- **Navegador del campus:** la herramienta con la que el agente lo lee no arrancaba en imágenes construidas con versiones
  recientes de Playwright (faltaba `libatomic1`).
- **Host Agent y VirtualBox:** con su `/tmp` aislado no veía las máquinas del usuario (las daba por apagadas) y `ssh`
  rechazaba la configuración del sistema.

### Al actualizar

- `bin/pos actualizar` regenera los servicios: el Host Agent pasa a compartir solo la carpeta `/tmp/.vbox-<usuario>-ipc`.
- Si usas el navegador del campus, reconstruye su imagen
  (`docker build --target canvas -t <instancia>-vc:canvas control-center/virtual-computers/images`) y vuelve a crear
  ese ordenador desde el panel. Tendrás que iniciar sesión en el campus otra vez.

### Ya incluido de antes

- Inicio con tu asistente (check-in de mañana y noche, avisos y resumen del día) y un asistente por apartado.
- Módulos que activas y desactivas: Agenda, Correo, Educación, Entrenamiento, Salud, Finanzas, Carrera, Objetivos,
  Estilo de vida, Conocimiento, Proyectos, Ayudante, Vídeos, Ordenadores virtuales, Voz y avisos por Telegram.
- Finanzas conectadas a tu banco en solo lectura (Enable Banking), con asistente en el panel.
- Motores de IA a elegir: Claude Code, Codex, OpenRouter (con OpenCode) y Antigravity.
- Onboarding guiado por apartado; el de Educación puede leer tu campus en un navegador aislado.
- Ordenadores virtuales aislados (contenedores endurecidos) para ti y para los agentes.
