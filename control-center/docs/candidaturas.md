# Candidaturas con agente (fase 4)

El agente prepara el formulario de una candidatura; **el usuario lo revisa y lo aprueba en Carrera**; solo entonces se pulsa «Enviar». Nada sale sin esa aprobación, y lo que sale es exactamente lo aprobado.

## Datos (migración 0017)
- `career_documents`: CV y cartas en `archivos/Carrera/`, con huella SHA-256 (sin duplicados), idioma y texto extraído (`pdftotext`). Archivar no borra el archivo.
- `applicant_profile`: lo único que el agente puede escribir en un formulario (contacto, ciudad, enlaces, permiso de trabajo, disponibilidad, pretensión, idiomas y respuestas estándar) y la lista **«nunca rellenar»**. Lo básico de esa lista (DNI, cuentas, salud, creencias…) no se puede quitar.
- `application_runs`: una solicitud. Estados: `en_cola → [localizando →] preparando → verificando → listo_para_revisar → aprobada → enviada`, o `fallida` / `abortada` / `rechazada` / `caducada`, o `manual` (no es un fallo: solo se puede hacer a mano).
- Migración 0021 (CV a medida): `career_master_cv` (el CV maestro, una fila), `tailored_docs` (CV y carta adaptados a una candidatura) y `career_documents.application_id` (los PDF hechos a medida, que no salen en la lista general).

## Cola
Se pueden pedir varias solicitudes (una activa por candidatura). Una bomba en el bucle de eventos las prepara **de una en una**, en orden, y deja como mucho 4 esperando revisión (cada una tiene su ordenador encendido); al rechazar, caducar o enviar se libera hueco. Cualquier error deja la solicitud `fallida` con el motivo, el agente tiene tiempo máximo (20 + 5 min) y, al arrancar, las que se cortaron vuelven a la cola (a la segunda, fallida). La solicitud se guarda **antes** de avisar a la cola: el 26/11 una se quedó en `en_cola` para siempre porque la tarea de fondo la buscaba antes de que existiera.

## Ofertas de LinkedIn: localizar el formulario
Con un enlace de LinkedIn (`linkedin.com/jobs/view/<id>`) la solicitud pasa antes por `localizando` (`collectors/empleo.py`):
1. Lee la **ficha pública** de la oferta (sin cuenta). Si es «Solicitud sencilla» o está cerrada, `manual`: el ordenador aislado no puede entrar en LinkedIn.
2. Busca la misma oferta en el **tablero público** de la empresa (Greenhouse, Lever, Ashby, Workable, SmartRecruiters, Personio, Recruitee), probando su nombre corto y comparando títulos. Sin IA.
3. Si no está, el agente **`localizador`** (`agents/localizador.md`: búsqueda web, sin ordenador ni datos del perfil) propone el enlace con `candidatura.localizada`. Se rechazan los portales con cuenta (LinkedIn, InfoJobs, Indeed, Glassdoor…). Si no lo encuentra o la web pide crear cuenta (Workday, SuccessFactors…), `manual`.
4. El ordenador se crea solo con el dominio encontrado; el panel dice de dónde salió el formulario.

Pegar directamente una URL de InfoJobs, Indeed o similar se rechaza al pedirla.

## Radar (`collectors/ofertas.py`)
Alertas de LinkedIn en Gmail y tableros de empresas (sección «Tableros» de `Sistema/ofertas.md`). De las que prometen por el título lee la ficha pública (40 por pasada, una por segundo): descripción, modalidad, externa o «solo en LinkedIn» y cerrada. Puntúa también la descripción, no resta por la ciudad si es remota y quita las cerradas. En Carrera, cada oferta tiene **Solicitar** (`POST /me/career/offers/{id}/apply`), que crea la candidatura y pone la solicitud en la cola (con el CV maestro revisado, empieza por el CV y la carta a medida).

## CV y carta a medida (`modules/a_medida.py`)
- **CV maestro:** el agente `cv-maestro` lo saca del PDF (`carrera.cv_maestro`); el usuario lo revisa y lo guarda. Hasta entonces no se adapta nada.
- **Adaptación:** el agente `adaptador` (sin web ni herramientas, solo `carrera.adaptacion`) recibe el maestro y la descripción de la oferta (de la solicitud, del radar, de la ficha de LinkedIn o pegada) y devuelve un CV con el mismo esquema y una carta corta en el idioma de la oferta.
- **Verificador** (código): empresa, puesto, fechas, formación, idiomas y nivel, certificaciones, habilidades y cifras del CV y la carta tienen que salir del maestro; lo demás son avisos. Se puede editar (vuelve a verificar) y aprobar con avisos solo aceptándolos.
- **Aprobar:** PDF con Typst (`app/plantillas_cv/`, hace falta `typst` en el PC) guardados en `archivos/Carrera/` como documentos de la candidatura. «Preparar» los usa por defecto; la carta se adjunta (o se pega si el campo es de texto) y su huella entra en lo que se aprueba al enviar. Si venía del radar, la solicitud entra sola en la cola.

## Flujo
1. **Carrera → Preparar solicitud** con la URL (https) y el CV (o **Solicitar** desde el radar).
2. El backend crea un ordenador **`aplicaciones`** (`jarvis-vc:aplicaciones`): sin red propia, sale por un proxy con **solo** el dominio de la URL (el de la empresa o el del ATS) y unos CDN. La lista va en `allow.json`, en el volumen del proxy, que el ordenador no monta.
3. Lanza al agente **`solicitud`** (`control-center/agents/solicitud.md`) en una conversación propia. Solo puede leer la página (`vc_open_url`, `vc_page_text`, captura, scroll) y **rellenar por referencia** (`vc_form_fields`, `vc_form_fill`, `vc_form_attach`). No tiene terminal, ratón, teclado ni envío: la pasarela del Host Agent lo rechaza (`vms.APLICACIONES_OPS`). Solo adjunta el CV de esa solicitud, por su huella.
4. Termina con `candidatura.preparada` (o `candidatura.abortar` si hay captcha, inicio de sesión, SSO o un campo inesperado).
5. El backend **lee el formulario del navegador** (no se fía de lo que diga el agente) y lo descarta si hay bloqueos, si el botón no existe, si el formulario está en otro dominio o si un campo de «nunca rellenar» tiene valor. Si todo está bien, guarda la captura y crea la acción **`candidatura.aplicar`** (nivel 3 fijo, `actions.FIXED_LEVEL`: no se puede bajar desde el panel). El *payload* lleva todos los valores, el botón, el dominio, la huella del CV y la de la captura, así que la huella de la aprobación cubre exactamente lo que se envía. Llega un aviso push.
6. **Revisión en Carrera:** campos y valores, botón, CV, URL y captura. «Aprobar y enviar» o «Rechazar».
7. Al aprobar, el Host Agent (`POST /v1/vc/{id}/form/submit`, solo para el backend) **vuelve a leer el formulario y solo pulsa el botón si todos los valores siguen igual**. Si no, no envía nada y la solicitud queda fallida. Si se envía: candidatura a `aplicado`, follow-up a +7 días, evento en memoria y tabla de `Trabajo.md` rehecha. El ordenador se elimina al terminar (o caduca a las 26 h).

## Probado
- Pruebas de backend: `test_candidaturas.py` (cola, recuperación, localizar), `test_empleo.py`, `test_radar.py` y `test_a_medida.py` (verificador y PDF reales con Typst), y 4 del Host Agent.
- **Navegador real** (contenedor aislado de `jarvis-vc:aplicaciones`, sin red, con un formulario local): lee los campos, no deja rellenar un botón, adjunta el CV, deja sin marcar los términos, **no envía** si un valor ha cambiado o el botón no existe, no sale nada antes de aprobar y, con el envío aprobado, llegan todos los datos y el CV.
- Proxy: sin lista, solo el campus (Canvas sigue igual); con lista, solo esos dominios y sin aceptar imitaciones (`evilgreenhouse.io`, `greenhouse.io.evil.com`).

## Límites y riesgos aceptados
- Dominios compartidos de ATS: permitir `greenhouse.io` permite también otras ofertas alojadas allí.
- El proxy hace TLS-MITM: ve el CV y los datos del formulario (se queda en el PC).
- Sin cuentas en portales: si piden iniciar sesión (LinkedIn «Solicitud sencilla» incluida), pasa a manual. Las grandes empresas suelen usar Workday o SuccessFactors, que piden crear cuenta: esas también acaban en manual.
- La ficha pública de LinkedIn es una página sin API oficial: si cambia su HTML, el radar y la localización siguen funcionando con lo que traiga el correo, pero sin descripción ni modalidad (las pruebas fijan el formato actual).
- No hay modo de solo lectura (el usuario lo quitó en Canvas el 02/11): el control es que el agente no tiene con qué pulsar «Enviar» y que el envío exige la huella aprobada.
- Las herramientas de desarrollo de Chromium no se pueden quitar por política: cortan el control por CDP. El agente no tiene teclado para abrirlas.
- Un turno de solicitud usa la web, pero sus únicas capacidades (`candidatura.preparada` y `candidatura.abortar`) no envían nada a terceros, así que no hace falta marcarlo como contaminado.
