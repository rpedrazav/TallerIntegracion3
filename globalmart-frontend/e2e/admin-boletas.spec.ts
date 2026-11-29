import { expect, test, type Page } from '@playwright/test';

function token(rol: string, roles: string[]) {
  const payload = Buffer.from(JSON.stringify({ tenant_id: 'tenant-demo', active_role: rol, roles })).toString('base64url');
  return `eyJhbGciOiJub25lIn0.${payload}.`;
}

async function sesion(page: Page, jwt: string | null) {
  await page.addInitScript(valor => {
    Object.defineProperty(window, 'api', { value: { getToken: async () => valor, logout: async () => undefined } });
  }, jwt);
}

test('ADMIN abre el libro, aplica el rango y ve fecha local, total CLP y estados SII', async ({ page }) => {
  const jwt = token('ADMIN', ['ADMIN']);
  await sesion(page, jwt);
  let llamadas = 0;
  await page.route('**/api/dte?*', async route => {
    llamadas++;
    const url = new URL(route.request().url());
    expect(url.searchParams.get('desde')).toBe('2026-09-05');
    expect(url.searchParams.get('hasta')).toBe('2026-09-06');
    expect(route.request().headers().authorization).toBe(`Bearer ${jwt}`);
    await route.fulfill({ json: { zonaHoraria: 'America/Santiago', items: [
      { id: '1', folio: 9, creadoEn: '2026-09-07T02:50:00Z', total: 1234, estado: 'ACEPTADO' },
      { id: '2', folio: 8, creadoEn: '2026-09-06T04:00:00Z', total: 777, estado: 'PENDIENTE' },
      { id: '3', folio: 7, creadoEn: '2026-09-05T23:00:00Z', total: 666, estado: 'RECHAZADO' },
    ] } });
  });
  await page.goto('/?component=app#/admin');
  await page.locator('aside').getByRole('link', { name: 'Boletas', exact: true }).click();
  await expect(page).toHaveURL(/#\/admin\/boletas$/);
  await page.getByLabel('Desde').fill('2026-09-07');
  await page.getByLabel('Hasta').fill('2026-09-06');
  await page.getByRole('button', { name: 'Consultar', exact: true }).click();
  await expect(page.getByRole('alert')).toContainText('rango válido');
  expect(llamadas).toBe(0);
  await page.getByLabel('Desde').fill('2026-09-05');
  await page.getByRole('button', { name: 'Consultar', exact: true }).click();
  const tabla = page.getByRole('table', { name: 'Boletas electrónicas' });
  await expect(tabla.getByRole('columnheader')).toHaveText(['Folio', 'Fecha', 'Total', 'Estado SII']);
  const preferida = tabla.getByRole('row').nth(1);
  await expect(preferida.getByRole('cell').nth(0)).toHaveText('9');
  await expect(preferida.getByRole('cell').nth(1)).toContainText('06-09-26');
  await expect(preferida.getByRole('cell').nth(2)).toHaveText(/\$\s*1\.234/);
  for (const estado of ['ACEPTADO', 'PENDIENTE', 'RECHAZADO']) await expect(tabla.getByText(estado, { exact: true })).toBeVisible();
  expect(llamadas).toBe(1);
});

test('mantiene las fechas al reintentar una consulta fallida y muestra lista vacía', async ({ page }) => {
  await sesion(page, token('ADMIN', ['ADMIN']));
  let consultas = 0;
  let responder!: () => void;
  const espera = new Promise<void>(resolve => { responder = resolve; });
  await page.route('**/api/dte?*', async route => {
    expect(new URL(route.request().url()).search).toBe('?desde=2026-11-01&hasta=2026-11-29');
    if (++consultas === 1) {
      await espera;
      return route.fulfill({ status: 503, json: { error: 'No se pudo confirmar la zona horaria del tenant.' } });
    }
    return route.fulfill({ json: { zonaHoraria: 'America/Santiago', items: [] } });
  });
  await page.goto('/?component=app#/admin/boletas');
  await page.getByLabel('Desde').fill('2026-11-01');
  await page.getByLabel('Hasta').fill('2026-11-29');
  await page.getByRole('button', { name: 'Consultar', exact: true }).click();
  try {
    await expect(page.getByRole('status')).toContainText('Consultando boletas');
    await expect(page.getByLabel('Desde')).toBeDisabled();
  } finally {
    responder();
  }
  await expect(page.getByRole('alert')).toContainText('zona horaria');
  await page.getByRole('button', { name: 'Reintentar consulta' }).click();
  await expect(page.getByText('No hay boletas en el rango seleccionado.')).toBeVisible();
  await expect(page.getByLabel('Desde')).toHaveValue('2026-11-01');
  await expect(page.getByLabel('Hasta')).toHaveValue('2026-11-29');
  expect(consultas).toBe(2);
});

for (const rol of ['CAJERO', 'SUPER_ADMIN']) {
  test(`${rol} activo con ADMIN asignado no abre el libro por URL directa`, async ({ page }) => {
    await sesion(page, token(rol, ['ADMIN', rol]));
    await page.goto('/?component=app#/admin/boletas');
    await expect(page.getByRole('alert')).toContainText('Acceso denegado');
    await expect(page.getByRole('link', { name: 'Boletas', exact: true })).toHaveCount(0);
    await expect(page.getByLabel('Desde')).toHaveCount(0);
  });
}
