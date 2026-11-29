import { test, expect, login } from './integrated-fixture';

test('@integrado el cobro en efectivo genera y vincula la boleta DTE', async ({ app: page }) => {
  await login(page, 'cajero@demo.cl');
  await expect(page.getByRole('heading', { name: 'Apertura de Turno de Caja' })).toBeVisible();
  await page.getByLabel('Monto inicial de caja').fill('20000');
  await page.getByRole('button', { name: 'Abrir Turno', exact: true }).click();
  await expect(page.getByText('Carrito vacío', { exact: true })).toBeVisible();

  const producto = 'Naranja Valencia Malla 1kg';
  await page.getByPlaceholder('Escanea o busca un producto...').fill(producto);
  await page.getByText(producto, { exact: true }).click();
  await page.getByRole('button', { name: 'INICIAR VENTA' }).click();
  await page.getByRole('button', { name: 'COBRAR' }).click();
  await page.getByLabel('Monto recibido').fill('10000');

  const cobro = page.waitForResponse(response =>
    response.request().method() === 'POST' && /\/api\/ventas\/[^/]+\/cobrar$/.test(response.url()));
  await page.getByRole('button', { name: 'Confirmar efectivo' }).click();
  const response = await cobro;
  expect(response.status()).toBe(200);
  const { venta } = await response.json();
  expect(venta.estado).toBe('COMPLETADA');
  expect(venta.documento_id).toMatch(/^[0-9a-f-]{36}$/i);
  const receipt = page.getByLabel('Comprobante de pago seguro');
  await expect(receipt).toContainText('Estado SII: ACEPTADO');
  await expect(receipt).toContainText('Minimarket Demo');
  await expect(receipt).toContainText(producto);
  await expect(receipt.getByText('SII SIMULADO', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Cerrar cobro' }).click();
  await page.getByRole('link', { name: 'Ventas del turno' }).click();
  await page.getByRole('button', { name: 'Reimprimir boleta' }).click();
  await expect(receipt).toContainText('Estado SII: ACEPTADO');
  await expect(receipt).toContainText(producto);
});
