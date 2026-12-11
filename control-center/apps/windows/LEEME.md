# Personal OS para Windows

App nativa (WinUI 3 con el Windows App SDK, C# sobre .NET 10) que se conecta a **tu propio servidor** de Personal OS por su
API y su WebSocket. No hay servidores intermedios: la app solo habla con la dirección que le pongas. Además puede
instalar y manejar un servidor propio en este mismo equipo (ver «Modo servidor»).

## Qué hace

- **Inicio**: la portada («Periódico») con lo importante del día.
- **Jarvis**: el chat único. Respuesta en directo mientras se escribe, pasos («Ha mirado 3 cosas»), encargos a los
  asistentes de cada apartado y menciones con `@` (o el botón «+»). Intro envía; Mayús+Intro, salto de línea.
- **Bandeja**: decisiones pendientes (aprobar o rechazar) y avisos del sistema.
- **Agenda**: eventos de hoy y de la semana, y tus tareas (crear y marcar como hechas).
- **Áreas**: los apartados activos de tu instancia, que abren su pantalla del panel dentro de la app (WebView2), ya con
  sesión gracias a un enlace de un solo uso.
- **Ajustes**: servidor, cuenta, avisos, tus dispositivos y cerrar sesión.
- Avisos como notificaciones de Windows mientras la app está abierta (también minimizada).
- Colores «Calma», claro y oscuro (siguen al modo de Windows al arrancar la app), con fondo Mica en Windows 11.

## Descargar e instalar

No hay instalador ni hace falta instalar nada más (el Windows App SDK va dentro; WebView2 ya viene con Windows 10/11).

1. En GitHub: **Actions → Windows →** la última ejecución verde **→ Artifacts**. Descarga **PersonalOS-windows-x64**
   (PC normal) o **PersonalOS-windows-arm64** (Windows en ARM, p. ej. Snapdragon). Cada uno es un zip que contiene otro zip.
2. Descomprímelo (dos veces) en una carpeta tuya, p. ej. `C:\Users\tú\PersonalOS`. No la pongas en una carpeta protegida.
3. Abre `PersonalOS.exe`. Como no va firmado, Windows SmartScreen avisará: pulsa **Más información → Ejecutar de todas
   formas**. Si el zip viene marcado como descargado de internet, también sirve clic derecho en el zip →
   Propiedades → «Desbloquear» antes de descomprimir.
4. Para tenerlo a mano, haz un acceso directo de `PersonalOS.exe` en el escritorio o fíjalo a la barra de tareas.

Requiere Windows 10 versión 1809 (17763) o posterior.

## Emparejar con tu servidor

1. Abre la app y escribe la dirección de tu servidor, la misma del panel. Si lo tienes con Tailscale será algo como
   `https://<máquina>.<tailnet>.ts.net:8444`. Si tu servidor solo está en una red privada, este ordenador tiene que estar
   en ella (Tailscale, WireGuard, wifi de casa…).
2. En el panel: **Ajustes → Tú y tu cuenta → Dispositivos → Emparejar una app**. Saldrá un código de 8 caracteres (vale
   5 minutos).
3. En la app, «Con un código» y escríbelo. Alternativa: «Con mi cuenta» con tu usuario y contraseña.

La dirección y el nombre de usuario se guardan en `%LOCALAPPDATA%\PersonalOS`; el **token** va en el Almacén de
credenciales de Windows (cifrado con tu cuenta de Windows), nunca en un archivo de texto. Para quitarlo: Ajustes →
«Cerrar sesión en este equipo», o revoca el dispositivo desde el panel (Ajustes → Tú y tu cuenta → Dispositivos).

## Modo servidor

El servidor de Personal OS solo corre en Linux, así que en Windows va dentro de **WSL2**, en una distro propia llamada
`PersonalOS` (no toca tus otras distros). Todo se hace desde la pantalla **Servidor** (también desde la pantalla de
conectar: «No tengo servidor: instalar uno en este PC»):

1. **WSL**: si falta, «Instalar WSL» ejecuta `wsl --install --no-distribution` con permisos de administrador (Windows
   pedirá confirmación). Hay que **reiniciar Windows** y volver a la pantalla. Hace falta virtualización activada y
   Windows 10 (2004 o posterior) u 11.
2. **Sistema**: descarga la imagen oficial de **Ubuntu 26.04 LTS para WSL** (la que lista el catálogo de Microsoft,
   `DistributionInfo.json`, con comprobación SHA-256), la importa con `wsl --import PersonalOS %LOCALAPPDATA%\PersonalOS\wsl\PersonalOS`,
   crea el usuario `pos` (sudo sin contraseña) y activa systemd en `/etc/wsl.conf`.
3. **Personal OS**: descarga `bin/pos-invitado` de la última versión publicada (o la que pongas en «Avanzado») y lo
   ejecuta dentro de la distro: paquetes, Docker, Node, Python y `bin/pos instalar`. Ves los pasos y el registro en vivo;
   si falla, «Reintentar» (lo ya hecho se salta). Tarda 15–30 min la primera vez; ~10 GB de disco, mejor 8 GB de memoria.
4. **Encendido**: WSL apaga las distros inactivas, así que la app lanza un proceso oculto (`wsl -d PersonalOS -- sleep
   infinity`) que la mantiene viva; sigue aunque cierres la app y se detiene con «Parar». «Arrancar el servidor al iniciar
   sesión en Windows» añade una entrada en `HKCU\...\Run` que abre la app minimizada con `--servidor`.
5. **Gestión**: estado (distro y respuesta de `http://127.0.0.1:<puerto>/api/v1/health`), Arrancar, Parar, Actualizar
   (vuelve a ejecutar `pos-invitado`, que llama a `bin/pos actualizar`), Ver registros (`journalctl --user -u pos-cc-backend`),
   Copia de seguridad (`wsl --export` a `Documentos\PersonalOS-copias`, parando el servidor un momento) y Desinstalar
   (escribes `PersonalOS` para confirmar; `wsl --unregister` borra todo, datos incluidos).
6. **Conectar**: «Usar este servidor» empareja la app con `http://127.0.0.1:<puerto>`. La primera vez entra con `admin`/`admin`
   y la app te pide una contraseña nueva (el servidor la exige).

Para usarlo desde el móvil: instala Tailscale en el PC y en el móvil (misma cuenta) y ejecuta `tailscale serve --bg <puerto>`;
te da una dirección `https://…ts.net` para la app del móvil. El servidor, por sí mismo, solo escucha en este PC.

Código: la lógica sin interfaz está en `PersonalOS.Core/Servidor/` (probada en Linux con `ServidorTests.cs`, con un lanzador de
procesos falso; ojo: la salida de `wsl.exe` es UTF-16, la de dentro de la distro UTF-8) y la pantalla en `Views/ServidorPage.cs`.

## Cómo se compila

Se compila en GitHub Actions (`.github/workflows/windows.yml`) en un Windows de GitHub; WinUI solo compila en Windows.
Cada cambio en `control-center/apps/windows/` ejecuta:

1. `dotnet test` sobre `PersonalOS.Core.Tests` (decodificación de la API, direcciones, enlaces, menciones…).
2. `dotnet publish` de `PersonalOS.App` en Release, autocontenido y sin MSIX (`WindowsPackageType=None`,
   `WindowsAppSDKSelfContained=true`) para `win-x64` y `win-arm64`.
3. Un zip por arquitectura como artefacto (`PersonalOS-windows-x64`, `PersonalOS-windows-arm64`). Si falla, se sube el
   registro de compilación como `build-log-windows`.

También se puede lanzar a mano desde Actions → Windows → Run workflow.

Estructura:

- `PersonalOS.Core/`: biblioteca .NET sin interfaz (modelos, cliente REST, WebSocket con reanudación `?after=`, enlaces,
  lógica del chat). Es el espejo de `PersonalOSKit` del iPhone y compila y se prueba también en Linux
  (`dotnet test PersonalOS.Core.Tests`). Aquí podrá vivir también el código de gestión del servidor.
- `PersonalOS.Core.Tests/`: pruebas xUnit.
- `PersonalOS.App/`: la app WinUI 3 (`Services/` estado y almacén de sesión, `Ui/` paleta y piezas, `Views/` pantallas).
  Para añadir una pantalla (p. ej. «Servidor»): una clase en `Views/`, una línea en `MainWindow.xaml.cs` y su entrada en
  `MainWindow.xaml`.

## Límites conocidos

- Sin firmar: SmartScreen avisa en cada descarga nueva.
- Los avisos de Windows solo salen mientras la app está abierta; no hay icono en la bandeja del sistema (el arranque con Windows solo existe para el servidor propio). Pulsar un aviso abre la pantalla correspondiente.
- El enlace `personalos://…` no está registrado en Windows (una app sin empaquetar tendría que escribir en el registro);
  funciona dentro de la app (avisos, portada). Se puede añadir más adelante.
- El tema (claro/oscuro) se lee al arrancar; si cambias el modo de Windows, reinicia la app.
- Los mensajes de Jarvis se pintan con negritas, cursiva y código en línea, no con Markdown completo (listas, tablas).
