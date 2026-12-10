# Compras

Sección del panel (`/compras/`) para apuntar lo que quieres comprar. Se mueve arrastrando: una cosa o una
carpeta encima de otra carpeta del árbol. No son compras hechas (esas, con su garantía,
van en Estilo de vida): es tu lista de deseos ordenada.

## Carpetas

- **Árbol libre:** cualquier carpeta puede tener subcarpetas y cosas. Por ejemplo `Airsoft`, `Ropa → Gym`,
  `Ropa → Outfit verano`, `Muebles → Salón`. Hasta 6 niveles.
- Cada carpeta tiene nombre, icono (emoji) y color. Dos carpetas hermanas no pueden llamarse igual (sí en sitios
  distintos: `Ropa → Verano` y `Muebles → Verano`).
- **Mover:** una carpeta se puede llevar a otra (con todo lo que tiene) o a la raíz; no dentro de sí misma.
- **Borrar:** si está vacía se borra sin más. Si tiene cosas o subcarpetas, hay que elegir: moverlas a otra carpeta o
  borrarlo todo.

## Cosas

- Nombre, enlace, tienda (sale sola del enlace si no la pones), precio por unidad y moneda, cantidad, talla o variante,
  prioridad (`alta`, `normal`, `baja`) y nota.
- **Estados:** `pendiente`, `comprado` (pone la fecha de hoy; puedes apuntar lo que pagaste de verdad) y `descartado`.
  Volver a pendiente quita la fecha y lo pagado.

## Rellenar desde un enlace

Al pegar el enlace de un producto (o con «Rellenar») el panel pide a la tienda su página y saca lo que publica para
buscadores y redes: datos `Product` en JSON-LD, Open Graph (`og:title`, `og:image`, `product:price:amount`) o
`itemprop="price"`. Solo rellena lo que está vacío. La imagen se descarga y se guarda en
`data/control-center/compras/` (nombre = huella del archivo), y el panel la sirve desde `/api/v1/me/compras/imagen/…`:
el navegador nunca carga imágenes de fuera.

Muchas tiendas grandes (Amazon, Decathlon, Zalando…) no dejan leer la página a programas o la montan con JavaScript:
entonces lo dice y se rellena a mano. Con tiendas Shopify y similares suele salir todo.

**Seguridad:** solo `http(s)` a los puertos 80 y 443, sin usuario ni contraseña en el enlace, y solo a direcciones
públicas: nada de `localhost`, la red de casa, la de Docker ni las de metadatos. Cada redirección (hasta 4) se vuelve
a comprobar. Tiempo máximo 8 s, páginas de hasta 6 MB (de más se lee el principio) e imágenes de hasta 4 MB
(JPEG, PNG, WebP o GIF). Las cookies solo duran esa lectura. Lo que llega de la tienda son datos, nunca órdenes.

## Foto subida a mano

En la ficha de una cosa, «Subir foto» (o pulsar el hueco de la foto) abre el selector de archivos; en el móvil ofrece
también la cámara. También vale pegar una imagen (Ctrl+V) en cualquier parte del formulario. Las fotos de más de
1,5 MB (salvo GIF) se reducen en el navegador a 1600 px de lado, en JPEG, antes de subirlas.

`POST /api/v1/me/compras/imagen` (admin, con CSRF) recibe la imagen tal cual en el cuerpo, hasta 4 MB (si no, 413).
El tipo se decide por los primeros bytes del archivo (JPEG, PNG, WebP o GIF), nunca por lo que diga el navegador:
cualquier otra cosa, SVG o HTML incluidos, se rechaza con 422. Se guarda igual que la imagen de un enlace (mismo
`compras_enlace.store_image`: nombre = huella sha256, escritura atómica) y responde `{"imagen": "<nombre>"}`. No se
pone en ninguna cosa por sí sola: el formulario la manda en `imagen` al guardar, como la del enlace.

## Comprado

Al marcar algo como comprado aparece un aviso con «Poner lo que pagué» y, si tienes Estilo de vida activo,
«Apuntar en Estilo de vida (garantía)», que crea allí una compra con la fecha, la tienda y el importe.

## Con tu asistente

- **Lectura** `compras.list`: carpetas con sus totales y las cosas pendientes; con `carpeta` («Ropa / Gym») o
  `carpeta_id`, las de esa carpeta y sus subcarpetas; con `estado`, filtra.
- **Acciones** (nivel 1, se pueden deshacer): `compras.add` (`carpeta` como ruta o `carpeta_id`, `nombre`, y
  `enlace`, `precio`, `moneda`, `cantidad`, `variante`, `prioridad`, `nota`; con enlace rellena lo que falte),
  `compras.update` (`id` y lo que cambie, `carpeta` para moverla) y `compras.folder.create`.
- Si la carpeta no existe, `compras.add` falla y pide preguntarte antes; solo con tu sí repite con
  `crear_carpeta: true`. Deshacer un alta borra también las carpetas que creó, si se quedaron vacías.
- Los agentes no borran: si algo ya no lo quieres, lo pasan a descartado.
- Tiene su propio asistente en el apartado (abajo, «Pregunta a Compras…») y el asistente general también puede usarlo
  desde cualquier sitio.

## Totales

Cada carpeta suma lo **pendiente** suyo y de todas sus subcarpetas (precio × cantidad), por moneda. También dice
cuántas cosas pendientes no tienen precio, para que sepas que el total se queda corto.

Tablas `shop_folders` y `shop_items` (migración `0023`), módulos `backend/app/modules/compras.py` y
`compras_enlace.py`, API en `/api/v1/me/compras`, página `apps/web/src/app/(panel)/compras/`. Pruebas:
`backend/tests/test_compras.py` y `apps/web/e2e/compras.spec.ts` (con `CC_E2E_COMPRAS_MUTA=1`, solo contra un backend
de prueba sin carpetas, y `--workers=1`).
