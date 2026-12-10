# Google: Gmail y Calendar por MCP

Desde el 1 de febrero de 2027 Google exige que los agentes de IA lleguen a Gmail, Calendar y el resto de Workspace por
sus **servidores MCP** (o su CLI), no llamando directamente a la API REST
([anuncio](https://workspaceupdates.googleblog.com/2026/11/mcp-servers-cli-standardized-usage-tiers-now-available.html),
[condiciones](https://developers.google.com/workspace/tools-safety)). Personal OS ya los usa: `collectors/gmcp.py` es
el cliente y `correo.py` y `gcal.py` hablan con Google solo a través de él.

## Qué tienes que hacer en Google Cloud Console (una vez)

En el proyecto donde creaste el cliente OAuth de Personal OS (`secrets/gcal-client.json`):

1. **Activa las dos API MCP** (además de Gmail API y Google Calendar API, que ya tenías): en *APIs y servicios →
   Biblioteca*, busca y activa **Gmail MCP API** (`gmailmcp.googleapis.com`) y **Google Calendar MCP API**
   (`calendarmcp.googleapis.com`). Con `gcloud`:

   ```bash
   gcloud services enable gmailmcp.googleapis.com calendarmcp.googleapis.com --project=TU_PROYECTO
   ```

2. **Marca el cliente como de agente:** en *Google Auth Platform → Clientes*, abre tu cliente y marca **«Use this
   client for an AI-powered agent»**. Sin esa casilla Google rechaza las llamadas al MCP.

No hace falta volver a autorizar: se usa el mismo permiso (Gmail de lectura y borradores, eventos del calendario).

3. **Aprueba una vez que Personal OS lea tu correo y escriba en tu calendario.** Google trata leer correos de
   remitentes externos y crear o mover eventos como cosas que debes aprobar tú. En el PC, en una terminal:

   ```bash
   python3 collectors/gmcp.py aprobar                      # correo de tu cuenta principal
   python3 collectors/gmcp.py aprobar --cuenta secundaria  # si tienes una segunda cuenta de correo
   python3 collectors/gmcp.py aprobar --calendario         # crea un evento de prueba mañana, lo mueve y lo borra
   ```

   Te enseña la pregunta de Google tal cual. Elige **«Always allow this tool»** para que Jarvis lea sin volver a
   preguntar (*Allow once* solo vale para esa lectura). Jarvis y los procesos automáticos nunca responden esas
   preguntas: si Google vuelve a preguntar algo, te avisan de que ejecutes `aprobar`. Las cuentas de un centro u
   organización (p. ej. la universidad) pueden no necesitarlo. Crear borradores no pide aprobación.

## Límites que pone el propio Google

- **Correo:** se usa el endpoint `…/mcp/v1self`, que no tiene enviar, responder ni reenviar. Jarvis solo lee y crea
  borradores, como siempre.
- **Calendario:** el MCP no guarda propiedades privadas en el evento, así que los eventos que crea Jarvis se apuntan en
  `secrets/gcal-propios.json`; solo esos se pueden mover o borrar. Al actualizar desde una versión anterior, pasa los
  que ya tenías con `python3 collectors/gcal.py migrar-marcas` (una vez).
- **Borrar eventos** pide tu confirmación cada vez (Google no deja aprobarlo para siempre). Jarvis te avisa y no
  borra nada: lo borras tú en Google Calendar. Lo mismo al deshacer un evento recién creado.
- **Borradores:** el MCP puede crearlos pero no borrarlos; los que no quieras, bórralos tú en Gmail.
- **Cuota gratuita:** 5.000 peticiones al día por proyecto y producto, de sobra para una persona.

## Si algo falla

- *«respondió 403 … AI-powered agent»* o *«API has not been used»*: falta el paso 1 o el 2.
- *«Google pide que apruebes una vez…»*: falta el paso 3 (o elegiste *Allow once*).
- *«El permiso de Google ha caducado»*: renuévalo en Ajustes → Conexiones, como siempre.
