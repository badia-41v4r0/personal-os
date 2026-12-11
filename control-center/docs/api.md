# API (v1)

Todo bajo `/api/v1`, con sesión salvo `/health`, `/info` y los logins. Esquema completo: `/api/v1/openapi.json` (con
sesión) y, en el repo, `control-center/docs/openapi.json` (de ahí salen los clientes de las apps; lo reescribe
`python -m app.cli openapi` y una prueba avisa si se queda atrás).

- **Navegador:** cookie de sesión. Las peticiones con efecto llevan `X-CSRF-Token` y `Origin` permitido.
- **Apps nativas (iPhone, Mac, Windows):** `Authorization: Bearer <token>`, sin CSRF ni Origin. El token sale de
  `POST /auth/app/login` (usuario, contraseña, `device_name`, `platform`: `ios`, `macos` o `windows`) o de
  `POST /auth/app/canjear` con un código de un solo uso que da `POST /auth/app/codigo` (caduca a los 5 minutos; 5
  canjes fallidos seguidos anulan los pendientes). La sesión caduca tras 90 días sin uso (`CC_APP_SESSION_DAYS`); cada
  uso la alarga. Un token de app no vale como cookie ni al revés, y cambiar la contraseña cierra todas las sesiones.
  El WebSocket de eventos acepta el mismo Bearer. `GET /info` (pública) dice si la dirección es un Personal OS y qué
  versión de la API habla (`api`: sube solo con cambios que rompan a las apps).

| Área | Endpoints |
|---|---|
| Salud y acceso | `GET /health` · `GET /info` · `POST /auth/login` · `POST /auth/logout` · `GET /auth/me` · `GET /audit` |
| Chat único (encargos) | `GET /subagentes` · `GET /conversaciones/{id}/encargos` · `GET /conversaciones/{id}/encargos/{encargo}` · interruptor en `PUT /instancia/config/chat` |
| Apps y dispositivos | `POST /auth/app/login` · `POST /auth/app/codigo` · `POST /auth/app/canjear` · `GET /auth/dispositivos` · `DELETE /auth/dispositivos/{id}` |
| Eventos | `GET /events?after=N` · `GET /events/cursor` · `GET /events/recent` · `WS /ws?after=N` (efímeros con id 0) |
| Sesión principal | `GET /sessions/main/transcripts` · `GET /sessions/main/messages` · `POST /sessions/main/messages` · `POST /sessions/main/interrupt` · `GET /sessions/main/state` |
| Sesiones | `GET/POST /sessions` · `GET/PATCH /sessions/{id}` · `GET/POST /sessions/{id}/messages` · `POST /sessions/{id}/interrupt` |
| Agentes | `GET/POST /agents` · `POST /agents/validate` · `GET/PATCH/DELETE /agents/{id}` · `POST /agents/{id}/activate|deactivate|duplicate|restore|sessions` · `GET /agents/{id}/versions|export|sessions` · `GET /agents/runs` |
| Ordenadores | `GET/POST /virtual-computers` · `GET/DELETE /virtual-computers/{id}` · `POST /virtual-computers/{id}/start|stop|restart` · `GET …/logs|files|download|screenshot` · `WS …/tty` · `WS …/vnc` |
| Sistema | `GET /system/metrics|services|containers` · `GET /system/metrics/history?range=` · `GET /system/logs/unit/{u}` · `GET /system/logs/container/{c}` · `GET /alerts` · `POST /alerts/{id}/resolve` |
| Memory | `GET /memory/tree|file|raw|search|recent|resolve|backlinks|rules` · `PUT /memory/file` |
| Productividad | `GET /agenda` · `GET /tasks` · `POST /tasks/done` (`texto`, `hecho`: Tareas.md + casilla del Panel) |
| Gym | Gym 2.0: ~45 rutas (overview, workouts, exercises, progress, records, muscles, recovery, plans, routines, recommendations, coach, reports, import). Lista completa en `docs/gym.md` |
| Orquestador de un proyecto | `GET /orq/status` (lo mismo que `orq-top`, con el cupo más reciente) · `POST /orq/action` (`pause`, `resume`, `drain`, `cap-override-on|off`, `retry|skip|done` + `task`, `answer` + `task` + `text`) |
