const crypto = require('crypto');

const documents = new Map();
const byTrackId = new Map();
const uuid = /^(?!0{8}-0{4}-0{4}-0{4}-0{12}$)[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const fields = ['documentoId', 'tenantId', 'ventaId', 'tipoDte', 'folio', 'montoNeto', 'iva', 'total', 'xml'];

module.exports = function handleSii(req, res, url, sendJson) {
  const route = url.pathname.match(/^\/sii\/boletas(?:\/([^/]+))?$/);
  if (!route) return false;
  const fail = (status, error) => sendJson(res, status, { error });

  if (req.method === 'GET' && route[1]) {
    const response = byTrackId.get(decodeURIComponent(route[1]));
    if (response) sendJson(res, 200, response);
    else fail(404, 'DTE_NO_ENCONTRADO');
    return true;
  }
  if (req.method !== 'POST' || route[1]) {
    fail(405, 'METHOD_NOT_ALLOWED');
    return true;
  }

  let raw = '';
  req.on('data', chunk => { raw += chunk; if (raw.length > 1e6) req.destroy(); });
  req.on('end', () => {
    let body;
    try { body = JSON.parse(raw); } catch { return fail(400, 'JSON_INVALIDO'); }
    if (!body || Array.isArray(body) || typeof body !== 'object'
      || Object.keys(body).some(key => !fields.includes(key))) return fail(400, 'CUERPO_INVALIDO');

    const { documentoId, tenantId, ventaId, tipoDte, folio, montoNeto, iva, total, xml } = body;
    if (![documentoId, tenantId, ventaId].every(value => typeof value === 'string' && uuid.test(value))
      || tipoDte !== 39 || !Number.isInteger(folio) || folio <= 0
      || ![montoNeto, iva, total].every(value => typeof value === 'number' && Number.isFinite(value) && value >= 0)
      || total <= 0 || Math.abs(montoNeto + iva - total) > 0.001
      || typeof xml !== 'string' || !xml.trim()) return fail(400, 'VALIDACION_DTE');

    const key = documentoId.toLowerCase();
    const fingerprint = JSON.stringify([tenantId.toLowerCase(), ventaId.toLowerCase(), tipoDte, folio, montoNeto, iva, total, xml]);
    const existing = documents.get(key);
    if (existing) {
      if (existing.fingerprint !== fingerprint) return fail(409, 'DOCUMENTO_ID_REUTILIZADO');
      return sendJson(res, 200, existing.response);
    }

    const trackId = `SIM-SII-${crypto.createHash('sha256').update(key).digest('hex').slice(0, 16).toUpperCase()}`;
    const [estado, codigo, glosa] = total === 666
      ? ['RECHAZADO', 'MONTO_DEMO_RECHAZADO', 'Boleta rechazada por regla de demostración.']
      : total === 777
        ? ['PENDIENTE', 'REVISION_DEMO_PENDIENTE', 'Boleta pendiente por regla de demostración.']
        : ['ACEPTADO', 'DTE_ACEPTADO', 'Boleta aceptada por el SII simulado.'];
    const response = { trackId, estado, codigo, glosa, recibidoEn: new Date().toISOString() };
    documents.set(key, { fingerprint, response });
    byTrackId.set(trackId, response);
    console.log(JSON.stringify({ event: 'sii_simulator.boleta', documentoId, tenantId, ventaId, trackId, estado }));
    return sendJson(res, 200, response);
  });
  return true;
};
