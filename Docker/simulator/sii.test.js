const { test, before, after } = require('node:test');
const assert = require('node:assert/strict');
const { spawn } = require('node:child_process');
const { randomUUID } = require('node:crypto');
const net = require('node:net');

let child, base;
before(async () => {
  const listener = net.createServer();
  await new Promise(resolve => listener.listen(0, '127.0.0.1', resolve));
  const port = listener.address().port;
  await new Promise(resolve => listener.close(resolve));
  base = `http://127.0.0.1:${port}`;
  child = spawn(process.execPath, [require.resolve('./server')], {
    env: { ...process.env, PORT: String(port), HOST: '127.0.0.1' }, stdio: 'ignore'
  });
  for (let i = 0; i < 100; i++) {
    try { await fetch(`${base}/health`); return; } catch { await new Promise(resolve => setTimeout(resolve, 30)); }
  }
  throw new Error('Simulator not ready');
});
after(() => child?.kill());

const request = total => ({
  documentoId: randomUUID(), tenantId: randomUUID(), ventaId: randomUUID(), tipoDte: 39, folio: 1,
  montoNeto: total - 1, iva: 1, total, xml: '<DTE tipo="39" />'
});
const post = body => fetch(`${base}/sii/boletas`, {
  method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body)
});

test('produce estados deterministas y permite consultarlos', async () => {
  for (const [total, estado] of [[1190, 'ACEPTADO'], [666, 'RECHAZADO'], [777, 'PENDIENTE']]) {
    const response = await post(request(total));
    assert.equal(response.status, 200);
    const result = await response.json();
    assert.equal(result.estado, estado);
    assert.match(result.trackId, /^SIM-SII-[A-F0-9]{16}$/);
    assert.deepEqual(await (await fetch(`${base}/sii/boletas/${result.trackId}`)).json(), result);
  }
});

test('documentoId es idempotente y rechaza contenido diferente', async () => {
  const body = request(1190);
  const first = await (await post(body)).json();
  assert.deepEqual(await (await post(body)).json(), first);
  assert.equal((await post({ ...body, total: 1200, montoNeto: 1199 })).status, 409);
});

test('rechaza payload inválido y trackId desconocido', async () => {
  assert.equal((await post({ ...request(1190), tipoDte: 33 })).status, 400);
  assert.equal((await post({ ...request(1190), campoAjeno: true })).status, 400);
  assert.equal((await fetch(`${base}/sii/boletas/SIM-SII-INEXISTENTE`)).status, 404);
});
