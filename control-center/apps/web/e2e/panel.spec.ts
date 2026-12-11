import { expect, test, type Page } from "@playwright/test";

const USER = process.env.CC_E2E_USER ?? "prueba";
const PASS = process.env.CC_E2E_PASS ?? "prueba-prueba-123";
const SHOTS = process.env.CC_E2E_SHOTS;
// Datos y servicios sembrados de la instancia de pruebas completa (Host Agent con timers, sesión «Prueba técnica», agentes importados…)
const DATOS = process.env.CC_E2E_DATOS === "1";

async function shot(page: Page, name: string, project: string) {
  if (SHOTS) await page.screenshot({ path: `${SHOTS}/${project}-${name}.png`, fullPage: true });
}

async function login(page: Page) {
  await page.goto("/login/");
  await page.getByLabel("Usuario").fill(USER);
  await page.getByLabel("Contraseña").fill(PASS);
  await page.getByRole("button", { name: "Entrar" }).click();
  await expect(page.locator(".portada h1")).toBeVisible(); // Inicio (la portada)
}

test("sin sesión redirige al login", async ({ page }) => {
  await page.goto("/ajustes/monitor/");
  await expect(page).toHaveURL(/\/login\/$/);
});

test("contraseña incorrecta", async ({ page }) => {
  await page.goto("/login/");
  await page.getByLabel("Usuario").fill(USER);
  await page.getByLabel("Contraseña").fill("mala-mala-mala");
  await page.getByRole("button", { name: "Entrar" }).click();
  await expect(page.getByText("Usuario o contraseña incorrectos")).toBeVisible();
});

test("recorrido del panel con datos reales", async ({ page }, info) => {
  const errors: string[] = [];
  page.on("pageerror", (e) => errors.push(e.message));
  await login(page);
  await expect(page.locator(".portada h1")).toBeVisible();
  await page.goto("/ajustes/sistema/");
  await expect(page.getByText("Host Agent").first()).toBeVisible();
  await page.waitForTimeout(2500);
  await shot(page, "dashboard", info.project.name);

  await page.goto("/ajustes/monitor/");
  await expect(page.getByText("Servicios y timers de Jarvis")).toBeVisible();
  if (DATOS) await expect(page.getByText("jarvis-collect.timer")).toBeVisible();
  await page.waitForTimeout(6000);
  await shot(page, "monitor", info.project.name);

  await page.goto("/conversaciones/");
  await expect(page.getByLabel("Mensaje para Jarvis")).toBeVisible();
  await page.waitForTimeout(1500);
  await shot(page, "chat", info.project.name);

  await page.goto("/entrenamiento/");
  await expect(page.getByText("Series por músculo (7 días)")).toBeVisible();
  await shot(page, "gym", info.project.name);
  if (DATOS) {
    await page.goto("/entrenamiento/?e=press-de-banca-inclinado-mancuerna");
    await expect(page.getByText("Carga por sesión (kg)")).toBeVisible();
    await shot(page, "gym-ejercicio", info.project.name);
  }

  await page.goto("/conocimiento/?p=Jarvis%2FTareas.md");
  // Tareas.md es ahora una copia de la base de datos del panel: solo lectura (solo acepta marcar casillas)
  await expect(page.getByText("Solo lectura")).toBeVisible();
  await expect(page.getByRole("button", { name: "Editar" })).toHaveCount(0);
  await shot(page, "memory", info.project.name);
  if (DATOS) {
    await page.goto("/conocimiento/?p=Jarvis%2FPanel.md");
    await expect(page.getByText("Solo lectura")).toBeVisible();
  }

  await page.goto("/agenda/");
  await expect(page.getByRole("heading", { name: "Línea de tiempo" })).toBeVisible({ timeout: 20_000 });
  await shot(page, "agenda", info.project.name);

  await page.goto("/tareas/");
  await expect(page.getByText(/Pendientes \(\d+\)/)).toBeVisible();
  await shot(page, "tasks", info.project.name);
  await page.goto("/bandeja/");
  for (const [tab, text] of [["Por decidir", "Nada espera tu decisión|En cola|Por decidir"], ["Avisos", "Marcar todo como leído|Todavía no hay avisos|Sin leer|Leídos"], ["Solicitudes", "No hay solicitudes|Resuelta"]]) {
    const pestana = page.getByRole("tab", { name: new RegExp(`^${tab}`) });
    await pestana.click();
    await expect(pestana).toHaveAttribute("aria-selected", "true");
    // el panel de detalle se oculta en móvil, así que basta con que el texto esté en la página
    await expect(page.getByText(new RegExp(text)).first()).toBeAttached({ timeout: 20_000 });
  }
  await shot(page, "bandeja", info.project.name);
  await page.goto("/ajustes/colas/");
  await expect(page.getByText("Programador (código en las repos)").first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByRole("heading", { name: "Colas y temporizadores" })).toBeVisible();
  if (DATOS) await expect(page.getByText("Temporizadores").first()).toBeVisible(); // necesita el Host Agent
  if (DATOS) { // necesita el módulo Proyectos activo y un repo de prueba
    await page.goto("/proyectos/");
    await expect(page.getByText("MiRepo")).toBeVisible({ timeout: 30_000 });
    await page.getByText("MiRepo").click();
    await expect(page.getByText("Encargos del programador")).toBeVisible();
    await shot(page, "proyecto", info.project.name);
  }

  await page.goto("/ajustes/auditoria/");
  await expect(page.getByText("auth.login").first()).toBeVisible();
  await shot(page, "settings", info.project.name);
  expect(errors).toEqual([]);
});

test("conversación independiente: crear y ver historial", async ({ page }, info) => {
  await login(page);
  await page.goto("/conversaciones/");
  await page.getByRole("button", { name: "Nueva conversación" }).filter({ visible: true }).first().click();
  await page.getByLabel("Nombre").fill(`E2E ${info.project.name}`);
  await page.getByRole("button", { name: "Crear" }).click();
  await expect(page.getByText("Escribe el primer mensaje")).toBeVisible();
  await expect(page.getByText("Conversación independiente").first()).toBeVisible();
  if (info.project.name === "escritorio") await page.getByRole("button", { name: "Archivar" }).click(); // la columna derecha solo se ve en escritorio
  if (!DATOS) return; // el resto usa la sesión sembrada «Prueba técnica»
  if (info.project.name === "movil") await page.getByLabel("Conversación", { exact: true }).selectOption({ label: "Prueba técnica" });
  else await page.getByRole("button", { name: /Prueba técnica/ }).click();
  await expect(page.getByText("prueba ok").or(page.getByText("hecho")).first()).toBeVisible();
  await shot(page, "sesion-independiente", info.project.name);
});

test("agentes: importados del repo y crear un borrador con vista previa", async ({ page }, info) => {
  test.skip(info.project.name !== "escritorio", "solo en escritorio");
  await login(page);
  await page.goto("/ajustes/agentes/");
  if (DATOS) await expect(page.getByText("entrenador", { exact: true })).toBeVisible();
  await expect(page.getByText("tutor", { exact: true })).toBeVisible();
  await shot(page, "agentes", info.project.name);
  await page.getByRole("button", { name: "Nuevo agente" }).click();
  await page.getByLabel("Nombre").fill("e2e-borrador");
  await page.getByLabel(/Descripción/).fill("Agente de prueba creado por los tests E2E del panel");
  await page.getByLabel("Instrucciones principales").fill("Resume lo que te pasen en tres puntos.");
  await expect(page.getByText("name: e2e-borrador")).toBeVisible();
  await shot(page, "agente-nuevo", info.project.name);
  await page.getByRole("button", { name: "Guardar borrador" }).click();
  await expect(page.getByText("Borrador").first()).toBeVisible();
  if (DATOS) {
    await page.goto("/ajustes/agentes/?a=entrenador");
    await page.getByRole("tab", { name: "Versiones" }).click();
    await expect(page.getByText("Importado de agent/.claude/agents")).toBeVisible();
  }
});

test("ordenador virtual: crear, terminal, escritorio y eliminar", async ({ page }, info) => {
  test.skip(info.project.name !== "escritorio" || !process.env.CC_E2E_VM, "solo en escritorio y con CC_E2E_VM (módulo Ordenadores activo y Docker)");
  test.setTimeout(120_000);
  await login(page);
  await page.goto("/ajustes/ordenadores/");
  await page.getByRole("button", { name: "Nuevo ordenador" }).click();
  await page.getByLabel("Nombre").fill("E2E escritorio");
  await page.getByLabel("Perfil").selectOption("desktop");
  await page.getByRole("button", { name: "Crear" }).click();
  await expect(page.getByText("Desktop · Efímero · sin internet")).toBeVisible({ timeout: 60_000 });
  // Escritorio (noVNC dibuja en un canvas)
  await expect(page.getByLabel("Escritorio remoto").locator("canvas")).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText("Conectando con el escritorio…")).toBeHidden({ timeout: 20_000 });
  await page.waitForTimeout(2000);
  await shot(page, "vc-escritorio", info.project.name);
  // Terminal
  await page.getByRole("tab", { name: "Terminal" }).click();
  await page.getByLabel("Terminal", { exact: true }).click();
  await page.keyboard.type("echo E2E-$(whoami)-$((6*7))\n");
  await expect(page.getByLabel("Terminal", { exact: true })).toContainText("E2E-vc-42", { timeout: 15_000 });
  await shot(page, "vc-terminal", info.project.name);
  // Eliminar (confirma el diálogo del navegador)
  page.once("dialog", (d) => d.accept());
  await page.getByRole("button", { name: "Eliminar" }).click();
  await expect(page.getByRole("heading", { name: "Ordenadores virtuales" })).toBeVisible({ timeout: 30_000 });
});
