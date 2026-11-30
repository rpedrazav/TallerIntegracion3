import React, { useEffect, useRef, useState } from 'react';
import { isAxiosError } from 'axios';
import { dteApi, type LibroBoletasResponse } from '../api/client';
import { useTenantStore } from '../store/useTenantStore';

const clp = new Intl.NumberFormat('es-CL', { style: 'currency', currency: 'CLP' });
const fechaIso = /^\d{4}-\d{2}-\d{2}$/;

export default function AdminBoletas() {
  const autorizado = useTenantStore(state => state.esAdmin && !state.esSuperAdmin);
  const hoy = new Date().toISOString().slice(0, 10);
  const [desde, setDesde] = useState(hoy);
  const [hasta, setHasta] = useState(hoy);
  const [libro, setLibro] = useState<LibroBoletasResponse | null>(null);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState('');
  const [permitirReintento, setPermitirReintento] = useState(false);
  const solicitud = useRef<AbortController | null>(null);

  useEffect(() => () => solicitud.current?.abort(), [autorizado]);

  async function consultar() {
    if (!autorizado || solicitud.current) return;
    setError('');
    setLibro(null);
    setPermitirReintento(false);
    if (!fechaIso.test(desde) || !fechaIso.test(hasta) || desde > hasta || hasta === '9999-12-31') {
      setError('Indica un rango válido. La fecha desde debe ser anterior o igual a hasta.');
      return;
    }
    const controller = new AbortController();
    solicitud.current = controller;
    setCargando(true);
    try {
      const resultado = await dteApi.listarBoletas(desde, hasta, controller.signal);
      if (!controller.signal.aborted) setLibro(resultado);
    } catch (e) {
      if (controller.signal.aborted) return;
      const respuesta = isAxiosError<{ error?: string }>(e) ? e.response : undefined;
      const status = respuesta?.status;
      const mensaje = respuesta?.data?.error;
      if (status === 401) setError('Vuelve a iniciar sesión para consultar las boletas.');
      else if (status === 403) setError('Solo un ADMIN activo puede consultar las boletas.');
      else {
        setError(mensaje ?? (e instanceof Error && !isAxiosError(e)
          ? e.message : 'No se pudieron consultar las boletas. Reintenta la consulta.'));
        setPermitirReintento(status !== 400);
      }
    } finally {
      solicitud.current = null;
      if (!controller.signal.aborted) setCargando(false);
    }
  }

  if (!autorizado) return <section role="alert"><h2>Acceso denegado</h2><p>Solo un ADMIN activo puede consultar las boletas.</p></section>;
  const fecha = libro ? new Intl.DateTimeFormat('es-CL', {
    dateStyle: 'short', timeStyle: 'short', timeZone: libro.zonaHoraria,
  }) : null;

  return (
    <section>
      <h2>Libro de boletas</h2>
      <form onSubmit={event => { event.preventDefault(); void consultar(); }}>
        <fieldset disabled={cargando} style={{ border: 0, padding: 0, display: 'flex', gap: '1rem', flexWrap: 'wrap', alignItems: 'flex-end' }}>
          <label>Desde <input type="date" required value={desde} onChange={event => setDesde(event.target.value)} /></label>
          <label>Hasta <input type="date" required value={hasta} onChange={event => setHasta(event.target.value)} /></label>
          <button type="submit" style={{ padding: '0.5rem 1rem', borderRadius: 6, border: 0, background: 'var(--color-primary)', color: 'var(--color-on-primary)', fontWeight: 600, cursor: 'pointer' }}>Consultar</button>
        </fieldset>
      </form>
      {cargando && <p role="status">Consultando boletas…</p>}
      {error && (
        <p role="alert" style={{ color: 'var(--color-danger-text)' }}>{error}{' '}
          {permitirReintento && <button type="button" onClick={() => void consultar()}>Reintentar consulta</button>}
        </p>
      )}
      {libro && libro.items.length === 0 && <p>No hay boletas en el rango seleccionado.</p>}
      {libro && libro.items.length > 0 && (
        <>
          <p>Zona horaria: {libro.zonaHoraria}</p>
          <table aria-label="Boletas electrónicas" style={{ width: '100%', borderCollapse: 'collapse', textAlign: 'left', marginTop: '0.75rem' }}>
            <thead><tr style={{ borderBottom: '2px solid var(--color-line)' }}><th scope="col" style={{ padding: '0.6rem 0.75rem' }}>Folio</th><th scope="col" style={{ padding: '0.6rem 0.75rem' }}>Fecha</th><th scope="col" style={{ padding: '0.6rem 0.75rem' }}>Total</th><th scope="col" style={{ padding: '0.6rem 0.75rem' }}>Estado SII</th></tr></thead>
            <tbody>{libro.items.map(boleta => (
              <tr key={boleta.id} style={{ borderBottom: '1px solid var(--color-line)' }}>
                <td style={{ padding: '0.6rem 0.75rem' }}>{boleta.folio}</td><td style={{ padding: '0.6rem 0.75rem' }}>{fecha?.format(new Date(boleta.creadoEn))}</td>
                <td style={{ padding: '0.6rem 0.75rem' }}>{clp.format(boleta.total)}</td><td style={{ padding: '0.6rem 0.75rem' }}>{boleta.estado}</td>
              </tr>
            ))}</tbody>
          </table>
        </>
      )}
    </section>
  );
}
