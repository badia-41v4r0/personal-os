# Radar de ofertas: reglas

Lo usa `collectors/ofertas.py` cada mañana para puntuar las alertas de LinkedIn que llegan a Gmail y las ofertas de los tableros de empresas que pongas abajo. Edítalo cuando quieras: una palabra o frase por línea, en minúsculas. Se busca dentro del título (o del lugar). De las que prometen por el título se lee también la descripción y la modalidad (remoto, híbrido).

## Puestos objetivo (+4)

## Puestos cercanos (+2)
Si la descripción menciona un puesto objetivo, +1 más.

## Descartar (aunque coincida lo de arriba)

## Extra IA (+1, solo a los puestos cercanos)

## Lugar bueno (+1)

## Lugar neutro (0)

Las ofertas en remoto cuentan como lugar bueno. Cualquier otro lugar (otra ciudad, presencial) resta 2. Se muestran las ofertas con 2 puntos o más.

## Tableros (ats: nombre corto de la empresa)
Empresas cuyas ofertas quieres seguir directamente (además de las alertas de LinkedIn). Sirven Greenhouse, Lever, Ashby, Workable, SmartRecruiters, Personio y Recruitee; el nombre corto es el de la dirección de su página de empleo (p. ej. `job-boards.greenhouse.io/anthropic` → `- greenhouse: anthropic`). Estas ofertas traen el enlace directo al formulario.

## Reclutadores (remitentes o palabras del asunto)
Correos de las últimas 48 h en Gmail que no son alertas automáticas.
