import { expect, test } from "@playwright/test";

const USER = process.env.CC_E2E_USER ?? "prueba";
const PASS = process.env.CC_E2E_PASS ?? "prueba-prueba-123";

// Solo en el proyecto «movil» (iPhone 13): la barra inferior (Inicio · Agenda · Jarvis · Bandeja · Áreas) y la pantalla Áreas.
test("móvil: barra inferior, Áreas y Ajustes", async ({ page }, info) => {
  test.skip(info.project.name !== "movil", "solo móvil");
  await page.goto("/login/");
  await page.getByLabel("Usuario").fill(USER);
  await page.getByLabel("Contraseña").fill(PASS);
  await page.getByRole("button", { name: "Entrar" }).click();
  await expect(page.locator(".portada h1")).toBeVisible(); // Inicio (la portada)

  const barra = page.getByRole("navigation", { name: "Accesos rápidos" });
  for (const n of ["Inicio", "Agenda", "Bandeja", "Áreas"]) await expect(barra.getByRole("link", { name: new RegExp(`^${n}`) })).toBeVisible();
  await expect(barra.getByRole("link", { name: "Más" })).toHaveCount(0);

  // Jarvis (botón central) abre el chat y Esc lo pliega
  await barra.getByRole("button", { name: /^Abrir el chat con / }).click();
  await expect(page.getByRole("dialog", { name: /^Chat con / })).toBeVisible();
  await page.keyboard.press("Escape");
  await expect(page.getByRole("dialog")).toHaveCount(0);

  // Bandeja y Agenda desde la barra
  await barra.getByRole("link", { name: /^Bandeja/ }).click();
  await expect(page).toHaveURL(/\/bandeja\/$/);
  await expect(page.getByRole("tablist", { name: "Bandeja" })).toBeVisible();
  await barra.getByRole("link", { name: /^Agenda/ }).click();
  await expect(page).toHaveURL(/\/agenda\/$/);
  await expect(page.getByRole("tablist", { name: "Vista" })).toBeVisible();

  // Áreas: índice de apartados y ajustes
  await barra.getByRole("link", { name: "Áreas" }).click();
  await expect(page).toHaveURL(/\/areas\/$/);
  await expect(page.getByRole("heading", { name: "Áreas", level: 1 })).toBeVisible();
  await expect(page.getByRole("link", { name: /Entrenamiento/ }).first()).toBeVisible();
  await page.getByRole("link", { name: /Motor de IA/ }).click();
  await expect(page).toHaveURL(/\/ajustes\/motor\/$/);
  expect(await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)).toBeLessThanOrEqual(0);
});
