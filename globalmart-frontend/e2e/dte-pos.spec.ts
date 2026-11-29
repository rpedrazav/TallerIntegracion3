import { expect, test } from '@playwright/test';

const id = 'f51ed116-fa0c-4f16-9446-6675f37f4f12';
const turnoId = '22222222-2222-2222-2222-222222222222';
const ventaId = '11111111-1111-1111-1111-111111111111';
const venta = {
  id: ventaId, turno_id: turnoId, documento_id: id, subtotal: 2400, impuestos: 456, total: 2856,
  metodo_pago: 'EFECTIVO', estado: 'COMPLETADA', created_at: '2026-11-29T20:00:00Z',
  items: [{ id: 'item', producto_id: 'producto', nombre_producto: 'Ítem de MS-5', cantidad: 1, precio_unitario: 2400, subtotal: 2400 }],
};
const dte = {
  id, ventaId, folio: 42, estado: 'ACEPTADO', trackId: 'SIM-SII-FIXTURE',
  subtotal: 1875, iva: 356, total: 2231, creadoEn: '2026-11-29T20:00:00Z',
  emisor: { rut: '76.123.456-0', razonSocial: 'Minimarket Demo', giro: 'Abarrotes', direccion: 'Av. Providencia 1234' },
  detalleDisponible: true,
  items: [{ nombre: 'Manzana', cantidad: 1.25, unidad: 'kg', precioUnitario: 1500, subtotal: 1875, iva: 356, total: 2231 }],
};

test.beforeEach(async ({ page }) => {
  await page.addInitScript(() => {
    window.api = { ping: async () => 'pong', getToken: async () => 'test-token', setToken: async () => undefined, logout: async () => undefined };
  });
  await page.route('**/api/turnos/activo', route => route.fulfill({ json: { id: turnoId } }));
});

test('muestra el DTE aceptado después del cobro y reimprime el documento persistido', async ({ page }) => {
  const pendiente = { ...venta, estado: 'PENDIENTE', documento_id: null };
  let cobrada = false;
  let lecturas = 0;
  await page.route('**/ventas/turno/**', route => route.fulfill({ json: [cobrada ? venta : pendiente] }));
  await page.route(`**/ventas/${ventaId}`, route => route.fulfill({ json: pendiente }));
  await page.route(`**/ventas/${ventaId}/cobrar`, route => {
    cobrada = true;
    return route.fulfill({ json: { venta, montoRecibido: 5000, vuelto: 2144 } });
  });
  await page.route(`**/api/dte/${id}`, route => {
    expect(route.request().method()).toBe('GET');
    expect(route.request().headers().authorization).toBe('Bearer test-token');
    lecturas++;
    return route.fulfill({ json: dte });
  });
  await page.addInitScript(() => {
    window.print = () => { document.documentElement.dataset.impreso = 'true'; };
  });

  await page.goto('/');
  await page.getByRole('button', { name: 'COBRAR' }).click();
  await page.getByLabel('Monto recibido').fill('5000');
  await page.getByRole('button', { name: 'Confirmar efectivo' }).click();
  const receipt = page.getByLabel('Comprobante de pago seguro');
  await expect(receipt).toContainText('Estado SII: ACEPTADO');
  for (const text of ['42', '76.123.456-0', 'Minimarket Demo', 'Abarrotes', 'Av. Providencia 1234',
    'Manzana', '1,25 kg', '$ 1.875', '$ 356', '$ 2.231']) {
    await expect(receipt).toContainText(text);
  }
  await expect(receipt).not.toContainText('Ítem de MS-5');
  await page.getByRole('button', { name: 'Cerrar cobro' }).click();
  await page.goto('/?component=app#/ventas-turno');
  await page.getByRole('button', { name: 'Reimprimir boleta' }).click();
  await expect(receipt).toContainText('Estado SII: ACEPTADO');
  expect(lecturas).toBe(2);
  await page.emulateMedia({ media: 'print' });
  await expect(receipt.getByText('SII SIMULADO', { exact: true })).toBeVisible();
  await page.emulateMedia({ media: 'screen' });
  await receipt.getByRole('button', { name: 'Imprimir comprobante' }).click();
  await expect(page.locator('html')).toHaveAttribute('data-impreso', 'true');
});

test('un error de consulta permite reintentar y mostrar un DTE histórico pendiente sin inventar ítems', async ({ page }) => {
  let lecturas = 0;
  await page.route('**/ventas/turno/**', route => route.fulfill({ json: [venta] }));
  await page.route(`**/api/dte/${id}`, route => ++lecturas === 1
    ? route.fulfill({ status: 404, json: { error: 'Documento tributario no encontrado.' } })
    : route.fulfill({ json: { ...dte, estado: 'PENDIENTE', trackId: null, detalleDisponible: false, items: null } }));
  await page.goto('/?component=app#/ventas-turno');
  await page.getByRole('button', { name: 'Reimprimir boleta' }).click();
  await expect(page.getByRole('alert')).toContainText('El cobro sigue confirmado');
  await page.getByRole('button', { name: 'Reintentar consulta' }).click();
  const receipt = page.getByLabel('Comprobante de pago seguro');
  await expect(receipt).toContainText('Estado SII: PENDIENTE');
  await expect(receipt).toContainText('Detalle histórico no disponible');
  await expect(receipt).not.toContainText('Ítem de MS-5');
  await expect(receipt).not.toContainText('Manzana');
  expect(lecturas).toBe(2);
});
