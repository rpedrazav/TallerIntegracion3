import { randomUUID } from 'node:crypto';
import { api, expect, login, test, tokenOf } from './integrated-fixture';

test('@integrado ADMIN consulta en Electron la boleta persistida vía Kong', async ({ app: page }) => {
  const gateway = 'http://localhost:8000/api';
  const admin = await tokenOf('admin@demo.cl');
  const cajero = await tokenOf('cajero@demo.cl');
  const ventaId = randomUUID();
  const post = await api(`${gateway}/dte`, admin, {
    method: 'POST', body: JSON.stringify({ venta_id: ventaId, items: [{ nombre: 'QA S3-111', precio: 1000, cantidad: 1 }] }),
  });
  expect(post.status).toBe(201);
  expect(post.body.estado).toBe('ACEPTADO');
  const detalle = await api(`${gateway}/dte/${post.body.id}`, cajero);
  expect(detalle.status).toBe(200);
  expect(detalle.body.ventaId).toBe(ventaId);
  const dia = new Intl.DateTimeFormat('sv-SE', { timeZone: 'America/Santiago', dateStyle: 'short' }).format(new Date(post.body.creadoEn));
  const lista = `${gateway}/dte?desde=${dia}&hasta=${dia}`;
  expect((await api(lista)).status).toBe(401);
  expect((await api(lista, cajero)).status).toBe(403);

  await login(page, 'admin@demo.cl');
  await page.locator('aside').getByRole('link', { name: 'Boletas', exact: true }).click();
  await page.getByLabel('Desde').fill(dia);
  await page.getByLabel('Hasta').fill(dia);
  const consulta = page.waitForResponse(response => response.url() === lista);
  await page.getByRole('button', { name: 'Consultar', exact: true }).click();
  expect((await consulta).status()).toBe(200);
  const fila = page.getByRole('table', { name: 'Boletas electrónicas' }).getByRole('row')
    .filter({ has: page.getByRole('cell', { name: String(post.body.folio), exact: true }) });
  await expect(fila).toContainText('ACEPTADO');
  await expect(fila).toContainText(/\$\s*1\.190/);
});
