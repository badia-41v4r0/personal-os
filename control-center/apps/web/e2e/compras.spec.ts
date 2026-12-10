import { expect, test, type Page } from "@playwright/test";

// Compras: carpetas en árbol, añadir desde un enlace, foto subida a mano, totales, comprado y borrar. Cambia datos: solo con
// CC_E2E_COMPRAS_MUTA=1, contra un backend de PRUEBA sin carpetas de Compras, y con --workers=1. La lectura del
// enlace y la imagen se simulan en el navegador (no sale a internet).
const USER = process.env.CC_E2E_USER ?? "prueba";
const PASS = process.env.CC_E2E_PASS ?? "prueba-prueba-123";
const MUTA = process.env.CC_E2E_COMPRAS_MUTA === "1";
const SHOTS = process.env.CC_E2E_SHOTS;
const PNG = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAIAAAADCAYAAAC56t6BAAAAEklEQVR4nGNgYGD4z8DAwMAAAAQAAWb5Q2sAAAAASUVORK5CYII=", "base64");
const IMG = "0123456789abcdef0123456789abcdef.png";

async function login(page: Page) {
  await page.goto("/login/");
  await page.getByLabel("Usuario").fill(USER);
  await page.getByLabel("Contraseña").fill(PASS);
  await page.getByRole("button", { name: "Entrar" }).click();
  await expect(page).not.toHaveURL(/\/login\/?$/);
}

const movil = (page: Page) => (page.viewportSize()?.width ?? 1440) < 1024;
async function arbol(page: Page) {
  if (movil(page)) {
    const b = page.getByRole("button", { expanded: false }).filter({ has: page.locator("svg.lucide-folder") });
    if (await b.count()) await b.first().click();
  }
  return page.getByRole("navigation", { name: "Carpetas" });
}

test("compras: carpetas, añadir desde enlace, totales, comprado y borrar", async ({ page }) => {
  test.skip(!MUTA, "Cambia datos: solo con CC_E2E_COMPRAS_MUTA=1 contra un backend de prueba");
  const errors: string[] = [];
  page.on("pageerror", (e) => errors.push(e.message));
  let pedido: unknown = null;
  await page.route("**/api/v1/me/compras/enlace", async (r) => {
    pedido = r.request().postDataJSON();
    await r.fulfill({ json: { enlace: "https://tienda.example/mallas", nombre: "Mallas cortas", precio: 24.99, moneda: "EUR", tienda: "Tienda Ejemplo", imagen: "" } });
  });
  await page.route(`**/api/v1/me/compras/imagen/${IMG}`, (r) => r.fulfill({ contentType: "image/png", body: PNG }));

  await login(page);
  await page.goto("/compras/");
  await expect(page.getByRole("heading", { name: "Compras" })).toBeAttached();

  // Primera carpeta y una subcarpeta
  await page.getByRole("button", { name: "Crear la primera carpeta" }).click();
  await page.getByLabel("Nombre").fill("Ropa");
  await page.getByRole("button", { name: "Icono 👕" }).click();
  await page.getByRole("button", { name: "Azul" }).click();
  await page.getByRole("button", { name: "Crear carpeta" }).click();
  await expect(page.getByRole("button", { name: "Subcarpeta" })).toBeVisible();
  await page.getByRole("button", { name: "Subcarpeta" }).click();
  await page.getByLabel("Nombre").fill("Gym");
  await page.getByRole("button", { name: "Crear carpeta" }).click();
  await expect(page.getByText("Nada pendiente aquí.")).toBeVisible();
  if (!movil(page)) await expect(page.getByRole("navigation", { name: "Carpetas" }).getByRole("button", { name: /^Gym/ })).toBeVisible();

  // Añadir desde un enlace (simulado): rellena nombre, precio y tienda
  await page.getByRole("button", { name: "Añadir" }).click();
  const dlg = page.getByRole("dialog");
  await dlg.getByPlaceholder("https://…").fill("https://tienda.example/mallas");
  await dlg.getByRole("button", { name: "Rellenar" }).click();
  await expect(dlg.getByLabel("Qué es")).toHaveValue("Mallas cortas");
  expect(pedido).toEqual({ enlace: "https://tienda.example/mallas" });
  await expect(dlg.getByLabel("Precio (unidad)")).toHaveValue("24.99");
  await expect(dlg.getByText(/La tienda no da la imagen/)).toBeVisible();
  await expect(dlg.getByLabel("Carpeta")).toHaveValue(/\d+/);
  await dlg.getByLabel("Cantidad").fill("2");
  await dlg.getByLabel("Talla, color o modelo").fill("M");
  await dlg.getByLabel("Prioridad").selectOption("alta");
  await dlg.getByRole("button", { name: "Añadir", exact: true }).click();
  await expect(dlg).toBeHidden();

  const cosas = page.getByRole("list", { name: "Cosas" });
  await expect(cosas.getByText("Mallas cortas")).toBeVisible();
  await expect(cosas.getByText("La quiero ya")).toBeVisible();
  await expect(page.getByText(/49,98\s€/).filter({ visible: true }).first()).toBeVisible();

  // Otra sin precio en la carpeta de arriba: el total de Ropa suma la subcarpeta y avisa de la que no tiene precio
  const nav = await arbol(page);
  await nav.getByRole("button", { name: /^Ropa/ }).click();
  await page.getByRole("button", { name: "Añadir" }).click();
  await dlg.getByLabel("Qué es").fill("Camisa de lino");
  await dlg.getByRole("button", { name: "Añadir", exact: true }).click();
  await expect(dlg).toBeHidden();
  await expect(page.getByText(/1 sin precio/)).toBeVisible();
  await expect(cosas.getByText("Ropa / Gym")).toBeVisible();
  if (SHOTS) await page.screenshot({ path: `${SHOTS}/compras-${movil(page) ? "movil" : "escritorio"}.png`, fullPage: true });

  // Comprado: aviso con «Apuntar en Estilo de vida» y pestaña Comprado
  await page.getByRole("button", { name: "Marcar Mallas cortas como comprado" }).click();
  await expect(page.getByRole("status").filter({ hasText: "pasa a Comprado" })).toBeVisible();
  await expect(page.getByRole("button", { name: /Apuntar en Estilo de vida/ })).toBeVisible();
  await page.getByRole("button", { name: /^Comprado/ }).click();
  await expect(cosas.getByText("Mallas cortas")).toBeVisible();
  await page.getByRole("button", { name: "Volver a pendiente Mallas cortas" }).click();
  await expect(cosas).toBeHidden();

  // Abrir la ficha, cambiar el precio
  await page.getByRole("button", { name: /^Pendiente/ }).click();
  await page.getByRole("button", { name: "Abrir Camisa de lino" }).click();
  await dlg.getByLabel("Precio (unidad)").fill("39,95");
  // Foto subida a mano (va al backend de prueba de verdad: comprueba el contenido y la guarda)
  await dlg.getByTestId("compras-foto").setInputFiles({ name: "camisa.png", mimeType: "image/png", buffer: PNG });
  await expect(dlg.getByRole("button", { name: "Cambiar foto" })).toBeVisible();
  await expect(dlg.locator('img[src*="/api/v1/me/compras/imagen/"]')).toBeVisible();
  await dlg.getByRole("button", { name: "Guardar" }).click();
  await expect(dlg).toBeHidden();
  await expect(cosas.locator('img[src*="/api/v1/me/compras/imagen/"]').first()).toBeVisible();
  await expect(page.getByText(/89,93\s€/).filter({ visible: true }).first()).toBeVisible();

  // Borrar la carpeta con lo que tiene: pide qué hacer y vuelve al principio
  const nav2 = await arbol(page);
  await nav2.getByRole("button", { name: "Editar carpeta Ropa" }).click();
  await dlg.getByRole("button", { name: "Borrar" }).click();
  await expect(dlg.getByText(/Tiene 1 cosa y 1 subcarpeta/)).toBeVisible();
  await dlg.getByRole("button", { name: "Borrar la carpeta con todo lo que tiene" }).click();
  await expect(page.getByRole("button", { name: "Crear la primera carpeta" })).toBeVisible();

  expect(errors).toEqual([]);
});
