# Guía de uso

## Cómo está ordenado el panel

El menú de la izquierda tiene tres bloques y, abajo, Ajustes:

- **Hoy:** Inicio, Bandeja, Agenda y Tareas. Lo que miras cada día.
- **Tus áreas:** un apartado por módulo activo (Educación, Entrenamiento, Salud, Finanzas, Carrera, Objetivos, Estilo
  de vida, Proyectos). Lo desactivado no aparece.
- **Conocimiento:** tu vault de Obsidian y «Qué sé de ti».
- **Ajustes:** todo lo que se configura o se conecta, en un solo sitio (ver más abajo).

Abajo de cada pantalla flota la **barra del chat**, con el asistente del apartado en el que estás, que solo ve el
contenido de ese apartado. El de Inicio es tu asistente general: se llama Jarvis salvo que le pongas otro nombre en
Ajustes → Tú y tu cuenta. Al escribir (o con la flecha, o `Ctrl+J`) se despliega la ventana del chat:
- Cada asistente tiene varias **conversaciones**, cada una con su contexto, como en ChatGPT. A la izquierda está su
  historial, con buscador; se pueden renombrar o quitar del historial. Arriba se cambia de asistente.
- Mientras trabaja, ves lo que hace en una línea («Leyendo enunciado.md…»). Al terminar queda plegado como «Ha mirado
  3 cosas · 12 s»: tócalo para ver cada paso. Si pliegas el chat mientras trabaja, la barra te lo sigue contando.
- `Esc` lo pliega. La conversación sigue donde la dejaste.

Telegram queda para los avisos. Su sesión y las sesiones independientes están en Ajustes → Avanzado → Conversaciones.

`Ctrl+K` (o la lupa) busca apartados, secciones de Ajustes y notas de tu vault.

## Lo que conviene saber primero

- **Nada importante se hace sin ti.** Los agentes piden acciones. Las de poco impacto (marcar una tarea, registrar un
  entreno) se hacen solas y se pueden deshacer. Las que salen fuera (crear un evento, un borrador de correo) o cambian
  la configuración esperan tu aprobación en la **Bandeja** (la campana de arriba cuenta cuántas hay y te llega un
  aviso) o en la propia tarjeta. Enviar correos o dinero no existe.
- **Tus datos de verdad viven en la base** del panel. Algunas notas de la vault son copias que el sistema rehace (tareas,
  registro del gym, diario, tabla de candidaturas). Lo demás de la vault son tus documentos.
- **Si falta algo por configurar, Inicio te lo dice** («Te falta por configurar»), con un enlace directo a cada sitio.
- **Pregúntale a tu asistente cómo se usa algo** («¿cómo conecto OpenCode?», «¿qué hace el Constructor?»). En Inicio
  consulta esta documentación antes de responder y te dice de qué guía saca los pasos.

## Hoy

**Inicio.** Resumen del día, check-in de mañana (ánimo, energía, sueño) y de noche («Guardar y cerrar el día» pide a
la rutina que escriba tu diario). Tu asistente responde a cualquier cosa y puede delegar en los demás apartados.

**Bandeja.** Todo lo que espera tu respuesta, en tres pestañas: **Por decidir** (acciones de los agentes y propuestas de
skills o subagentes), **Avisos** (lo que el sistema te ha notificado) y **Solicitudes** (lo que tu asistente no puede
resolver solo y necesita que hagas en el PC).

**Agenda y Tareas.** Calendario unificado (Google, entregas, tareas con fecha, sesiones de gym, seguimientos de
candidaturas, vencimientos) y tu lista de tareas. Las tareas se crean aquí, por tu asistente o en el cierre del día.

## Tus áreas

**Educación.** Asignaturas, entregas, plan de estudio con bloques según tu disponibilidad, cronómetro, repaso espaciado
(tarjetas) y simulacros. El **tutor** tiene un ordenador virtual con tu campus: inicias sesión tú una vez
(Ajustes → Ordenadores → Campus → Escritorio; también llegas desde Ajustes → Conexiones) y él lee anuncios, entregas y
materiales. **Solo lee**: nunca entrega ni publica nada. Lo que te prepara aparece en Educación → Archivos.

**Entrenamiento.** Registra entrenos (o importa el CSV de Hevy en Historial), mira progreso, récords, volumen por
músculo y la recomendación de pesos para hoy. El Coach propone cambios de rutina que tú aceptas o rechazas. Si estás
enfermo o de viaje, marca un periodo sin entrenar en Recuperación y la vuelta será prudente.

**Salud, Objetivos y Estilo de vida.** Medidas, objetivos con hitos y hábitos, viajes, compras, suscripciones y garantías.

**Finanzas.** Contabilidad de partida doble: importa el extracto del banco (CSV; Revolut tiene importador propio) o
la foto de un ticket. Lo que no se pueda clasificar queda pendiente y no cuenta hasta que lo revises. Presupuesto
mensual por categoría.

*Descarga automática del banco (opcional).* Con [Enable Banking](https://enablebanking.com) (open banking europeo, gratis
para tus propias cuentas, solo lectura) los movimientos llegan solos cada día a las 3:00. Vale cualquier banco que Enable
Banking tenga en tu país. Se configura en **Finanzas → Importar y ajustes → Banco**, con un asistente:
1. **Crea la aplicación** en Enable Banking, de tipo *Production*. El asistente te da ya rellenos los valores de tu panel
   (redirect URL, privacidad, condiciones y descripción) para copiarlos.
2. **Sube la clave** `.pem` que genera el navegador y pega el Application ID. La clave la guarda el Host Agent en
   `secrets/` con permisos 600; no vuelve a salir.
3. **Comprueba**: el panel pregunta a Enable Banking y te dice si falta algo (activarla con «Activate by linking
   accounts», que sea Production, que la redirect URL coincida).
4. **Elige tu país y tu banco.**
5. **Conecta**: das permiso en tu banco (hasta 180 días; el panel avisa una semana antes de que caduque). Si tu panel no
   va por https y el banco te devuelve a una página que no carga, pega esa dirección en el asistente.

Cada cuenta en euros tiene su cuenta en Finanzas. Lo que ya entró por extracto no se duplica (se reconoce por importe y
fecha), y los comercios se reconocen con el nombre que ya conocía. Las cuentas en otras divisas siguen por CSV.

**Carrera.** Candidaturas, ofertas del radar (lee las alertas de empleo de tu correo y los tableros de las empresas que
elijas, y las puntúa con tus reglas) y solicitudes con agente: busca el formulario en la web de la empresa, lo rellena
en un navegador aislado y **tú apruebas el envío** viendo exactamente lo que se mandará. Puedes pedir varias: se
preparan en cola. Con tu **CV maestro** revisado, cada oferta tiene su CV y su carta a medida, que apruebas antes; un
verificador marca en rojo todo lo que no salga de tu CV maestro. Detalles en `control-center/docs/candidaturas.md`.

**Proyectos.** Tus repos de GitHub: commits, PRs e issues. El programador trabaja en una copia, solo en la rama
`staging`, sin red salvo los registros de paquetes, y nunca hace push: lo sube tu PC y abre un PR.

## Conocimiento

Explora, busca y edita tu vault de Obsidian. La pestaña **Qué sé de ti** enseña la memoria: lo que los agentes deducen
nace como propuesta y lo confirmas tú.

## Ajustes

| Sección | Qué hay |
|---|---|
| Tú y tu cuenta | Usuario y contraseña del panel, cómo te llama tu asistente y cómo se llama |
| Motor de IA | Claude, Codex, OpenCode (Go, Zen u OpenRouter) o Antigravity, con su token o clave (ver [motores-de-ia.md](motores-de-ia.md)) |
| Módulos | Activar y desactivar apartados, y «Configurar con su asistente» |
| Conexiones | Google, GitHub, campus, Hevy, Telegram y los avisos en el móvil: estado de cada una y cómo conectarla |
| Automatizaciones | Horario de las rutinas (briefing, cierre, revisión semanal, recopilación) |
| Autonomía | Pausar todos los agentes y comprobar la auditoría |
| Versiones | Actualizar Personal OS, deshacer personalizaciones del Constructor y restaurar copias de seguridad |
| Avanzado | Agentes, Conversaciones, Ordenadores virtuales, Sistema, Monitor, Colas y temporizadores, Auditoría |

## Personalizar el panel (Constructor)

En el chat, elige **Constructor** y cuéntale qué quieres cambiar o añadir («un apartado para mis plantas», «el Inicio
con otro orden»…). Prepara una copia de tu panel (la primera vez tarda unos minutos), hace el cambio y te enseña dónde
verlo en la **vista previa** (botón «Ver vista previa», o `/vista-previa/`). La vista previa usa una copia de tus datos:
lo que hagas en ella no se guarda. Pídele ajustes las veces que quieras y, cuando te guste, pulsa **Aplicar cambios**
(en el chat o en la franja amarilla de la vista previa): se hace una copia de seguridad, se aplica y el panel se
reinicia; si algo falla, vuelve solo a como estaba. **Descartar** tira la copia sin tocar tu panel.

Solo puede haber una personalización abierta a la vez. Lo aplicado se puede deshacer en Ajustes → Versiones.

## Onboarding de cada apartado

La primera vez que abres un apartado aparece «Primera vez en…». Con **Configurar con el asistente** se abre un chat que
te pregunta lo necesario y te deja una propuesta para aprobar. **Ahora no** la quita; puedes volver a lanzarlo desde
Ajustes → Módulos → «Configurar con su asistente», o desde «Te falta por configurar» en Inicio.

## Telegram (opcional)

Solo de salida: copia las alertas críticas a un bot tuyo. Activa el módulo «Avisos por Telegram» y pon el token del bot
y tu chat id en Ajustes → Conexiones. Lo que le escribas al bot no lo lee nadie.

## Direcciones antiguas

Si tenías guardadas direcciones de antes (`/gym/`, `/tasks/`, `/settings/`…), siguen funcionando: llevan a su sitio
nuevo.
