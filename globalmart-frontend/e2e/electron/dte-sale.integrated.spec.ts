import { randomUUID } from 'node:crypto';
import type { Page } from '@playwright/test';
import { api, expect, login, posDb, taxDb, test, tokenOf } from './integrated-fixture';

const gateway = 'http://localhost:8000/api';
const productoSeed = 'Naranja Valencia Malla 1kg';

async function abrirTurno(page: Page) {
  await login(page, 'cajero@demo.cl');
  await expect(page.getByRole('heading', { name: 'Apertura de Turno de Caja' })).toBeVisible();
  await page.getByLabel('Monto inicial de caja').fill('20000');
  await page.getByRole('button', { name: 'Abrir Turno', exact: true }).click();
  await expect(page.getByText('Carrito vacío', { exact: true })).toBeVisible();
}

async function cobrarEfectivo(page: Page, producto: string, montos?: { subtotal: number; impuestos: number; total: number }) {
  await page.getByPlaceholder('Escanea o busca un producto...').fill(producto);
  await page.getByText(producto, { exact: true }).click();
  const inicio = page.waitForResponse(response =>
    response.request().method() === 'POST' && response.url().endsWith('/api/ventas'));
  await page.getByRole('button', { name: 'INICIAR VENTA' }).click();
  const inicioResponse = await inicio;
  expect(inicioResponse.status()).toBe(201);
  const creada = await inicioResponse.json();
  if (montos) expect(creada).toMatchObject(montos);
  await page.getByRole('button', { name: 'COBRAR' }).click();
  await page.getByLabel('Monto recibido').fill('10000');

  const cobro = page.waitForResponse(response =>
    response.request().method() === 'POST' && /\/api\/ventas\/[^/]+\/cobrar$/.test(response.url()));
  await page.getByRole('button', { name: 'Confirmar efectivo' }).click();
  const response = await cobro;
  expect(response.status()).toBe(200);
  const { venta } = await response.json();
  expect(venta).toMatchObject({ id: creada.id, estado: 'COMPLETADA', ...montos });
  expect(venta.documento_id).toMatch(/^[0-9a-f-]{36}$/i);
  return venta as { id: string; turno_id: string; documento_id: string; total: number };
}

async function cerrarTurno(cajero: string, efectivo: number) {
  const cuadre = await api(`${gateway}/turnos/cuadre`, cajero, {
    method: 'POST', body: JSON.stringify({ monto_declarado: efectivo }),
  });
  expect(cuadre.status).toBe(200);
  expect((await api(`${gateway}/turnos/cerrar`, cajero, { method: 'POST' })).status).toBe(200);
}

test('@integrado el cobro en efectivo genera y vincula la boleta DTE', async ({ app: page }) => {
  await abrirTurno(page);
  const venta = await cobrarEfectivo(page, productoSeed);
  const receipt = page.getByLabel('Comprobante de pago seguro');
  await expect(receipt).toContainText('Estado SII: ACEPTADO');
  await expect(receipt).toContainText('Minimarket Demo');
  await expect(receipt).toContainText(productoSeed);
  await expect(receipt.getByText('SII SIMULADO', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Cerrar cobro' }).click();
  await page.getByRole('link', { name: 'Ventas del turno' }).click();
  await page.getByRole('button', { name: 'Reimprimir boleta' }).click();
  await expect(receipt).toContainText('Estado SII: ACEPTADO');
  await expect(receipt).toContainText(productoSeed);
  await cerrarTurno(await tokenOf('cajero@demo.cl'), venta.total);
});

test('@integrado un DTE PENDIENTE conserva un solo pago y permite otra venta en el mismo turno', async ({ app: page }) => {
  test.setTimeout(60000);
  const admin = await tokenOf('admin@demo.cl');
  const cajero = await tokenOf('cajero@demo.cl');
  const sucursal = await api(`${gateway}/sucursales`, admin);
  expect(sucursal.status).toBe(200);
  const sucursalDemo = sucursal.body.find((item: { nombre: string; activa: boolean }) =>
    item.nombre === 'Sucursal Demo' && item.activa);
  expect(sucursalDemo).toBeTruthy();
  const producto = `Boleta pendiente QA ${randomUUID().slice(0, 8)}`;
  const alta = await api(`${gateway}/products`, admin, {
    method: 'POST', body: JSON.stringify({
      nombre: producto, uomBaseId: 'cccccccc-0000-0000-0000-000000000001',
      precioBase: 653, esPesoVariable: false, isActive: true,
    }),
  });
  expect(alta.status, JSON.stringify(alta.body)).toBe(201);
  const vencimiento = new Date();
  vencimiento.setUTCDate(vencimiento.getUTCDate() + 30);
  const recepcion = await api(`${gateway}/recepciones`, admin, {
    method: 'POST', body: JSON.stringify({
      productoId: alta.body.id, sucursalId: sucursalDemo.id, cantidad: 5,
      fechaVencimiento: vencimiento.toISOString().slice(0, 10),
    }),
  });
  expect(recepcion.status, JSON.stringify(recepcion.body)).toBe(201);

  const cobros: string[] = [];
  page.on('request', request => {
    const ventaId = new URL(request.url()).pathname.match(/^\/api\/ventas\/([^/]+)\/cobrar$/)?.[1];
    if (request.method() === 'POST' && ventaId) cobros.push(ventaId);
  });
  await abrirTurno(page);
  const primera = await cobrarEfectivo(page, producto, { subtotal: 653, impuestos: 124, total: 777 });
  const receipt = page.getByLabel('Comprobante de pago seguro');
  await expect(receipt).toContainText('Estado SII: PENDIENTE');
  const dte = await api(`${gateway}/dte/${primera.documento_id}`, cajero);
  expect(dte.status).toBe(200);
  expect(dte.body).toMatchObject({
    id: primera.documento_id, ventaId: primera.id, subtotal: 653, iva: 124, total: 777, estado: 'PENDIENTE',
  });
  expect(dte.body.folio).toBeGreaterThan(0);
  expect(dte.body.trackId).toMatch(/^SIM-SII-[0-9A-F]+$/);
  const sii = await api(`http://localhost:5050/sii/boletas/${dte.body.trackId}`);
  expect(sii.status).toBe(200);
  expect(sii.body).toMatchObject({ estado: 'PENDIENTE', trackId: dte.body.trackId, codigo: 'REVISION_DEMO_PENDIENTE' });

  await page.getByRole('button', { name: 'Cerrar cobro' }).click();
  await expect(page.getByText('Carrito vacío', { exact: true })).toBeVisible();
  const segunda = await cobrarEfectivo(page, productoSeed);
  expect(segunda.id).not.toBe(primera.id);
  expect(segunda.turno_id).toBe(primera.turno_id);
  await expect(receipt).toContainText('Estado SII: ACEPTADO');
  await page.getByRole('button', { name: 'Cerrar cobro' }).click();
  expect(cobros).toEqual([primera.id, segunda.id]);

  expect(posDb(`SELECT count(*) FROM "Ventas" WHERE "TurnoId" = '${primera.turno_id}'`)).toBe('2');
  expect(posDb(`SELECT "DocumentoId" FROM "Ventas" WHERE "Id" = '${primera.id}'`)).toBe(primera.documento_id);
  expect(posDb(`SELECT count(*) FROM "Pagos" WHERE "VentaId" = '${primera.id}'`)).toBe('1');
  expect(taxDb(`SELECT count(*) FROM "DocumentosTributarios" WHERE "VentaId" = '${primera.id}'`)).toBe('1');
  expect(taxDb(`SELECT "Numero", "Estado", "MontoTotal", "CodigoAutorizacion"
    FROM "DocumentosTributarios" WHERE "Id" = '${primera.documento_id}'`))
    .toBe(`${dte.body.folio}|PENDIENTE|777.00|${dte.body.trackId}`);
  console.log(`S3-110 QA: primera=${primera.id} DTE=${primera.documento_id} folio=${dte.body.folio} trackId=${dte.body.trackId}; segunda=${segunda.id}; turno=${primera.turno_id}; pagos primera=1; DTE primera=1`);
  await cerrarTurno(cajero, primera.total + segunda.total);
});
