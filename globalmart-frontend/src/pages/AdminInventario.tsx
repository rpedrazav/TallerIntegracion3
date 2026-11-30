import React, { useEffect, useRef, useState } from 'react';
import axios from 'axios';
import { catalogApi, CatalogProduct } from '../api/client';
import { buildServiceUrl } from '../config/api';
import { useAuth } from '../hooks/useAuth';
import { parseJwt } from '../utils/jwt';
import RecepcionMercaderiaForm from '../components/admin/RecepcionMercaderiaForm';

interface Sucursal { id: string; nombre: string; activa: boolean }
interface Stock { productoId: string; sucursalId: string; cantidadActual: number; stockMinimo: number }
interface Lote { id: string; productoId: string; sucursalId: string; cantidad: number; fechaVencimiento: string }

export default function AdminInventario() {
  const { token } = useAuth();
  const esAdmin = parseJwt(token)?.active_role?.toUpperCase() === 'ADMIN';
  const [productos, setProductos] = useState<CatalogProduct[]>([]);
  const [sucursales, setSucursales] = useState<Sucursal[]>([]);
  const [stock, setStock] = useState<Stock[]>([]);
  const [sucursalId, setSucursalId] = useState('');
  const [productoId, setProductoId] = useState('');
  const [cantidad, setCantidad] = useState('');
  const [minimo, setMinimo] = useState('');
  const [motivo, setMotivo] = useState('');
  const [error, setError] = useState('');
  const [success, setSuccess] = useState('');
  const [saving, setSaving] = useState(false);
  const [recibiendo, setRecibiendo] = useState(false);
  const [errorStock, setErrorStock] = useState(false);
  const [consultandoStock, setConsultandoStock] = useState(false);
  const consultaStock = useRef(0);
  const [lotes, setLotes] = useState<Lote[]>([]);
  const [dias, setDias] = useState('30');
  const [errorLotes, setErrorLotes] = useState('');
  const [consultandoLotes, setConsultandoLotes] = useState(false);
  const consultaLotes = useRef(0);
  const headers = { Authorization: `Bearer ${token}` };

  useEffect(() => {
    if (!token) return;
    let active = true;
    const cargarProductos = async () => {
      const first = await catalogApi.listProducts(1, 500);
      const all = [...first.data];
      for (let page = 2; all.length < first.totalCount; page++) {
        const next = await catalogApi.listProducts(page, 500);
        if (!next.data.length) break;
        all.push(...next.data);
      }
      return all;
    };
    Promise.all([
      cargarProductos(),
      axios.get<Sucursal[]>(buildServiceUrl('identity', '/sucursales'), { headers }),
    ]).then(([products, branches]) => {
      if (!active) return;
      setProductos(products);
      setSucursales(branches.data);
      setSucursalId(branches.data[0]?.id ?? '');
      setProductoId(products[0]?.id ?? '');
    }).catch(() => { if (active) setError('No se pudo cargar el catálogo o las sucursales.'); });
    return () => { active = false; };
  }, [token]);

  const cargarStock = async () => {
    if (!token || !sucursalId) return;
    const consulta = ++consultaStock.current;
    setConsultandoStock(true);
    setErrorStock(false);
    try {
      const response = await axios.get<Stock[]>(buildServiceUrl('inventory', '/stock'), { headers, params: { sucursal_id: sucursalId } });
      if (consulta === consultaStock.current) setStock(response.data);
    } catch {
      if (consulta === consultaStock.current) setErrorStock(true);
    } finally {
      if (consulta === consultaStock.current) setConsultandoStock(false);
    }
  };
  useEffect(() => { void cargarStock(); }, [sucursalId, token]);

  const cargarLotes = async () => {
    const consulta = ++consultaLotes.current;
    setLotes([]);
    setErrorLotes('');
    setConsultandoLotes(false);
    if (!token || !sucursalId) return;
    const porVencer = Number(dias);
    if (!dias.trim() || !Number.isInteger(porVencer) || porVencer < 0 || porVencer > 365) {
      setErrorLotes('Indica un número entero de días entre 0 y 365.');
      return;
    }
    setConsultandoLotes(true);
    try {
      const response = await axios.get<Lote[]>(buildServiceUrl('inventory', '/lotes'), {
        headers, params: { porVencer, sucursal_id: sucursalId },
      });
      if (consulta === consultaLotes.current) setLotes(response.data);
    } catch (error) {
      const status = axios.isAxiosError(error) ? error.response?.status : undefined;
      const mensajes: Record<number, string> = {
        400: 'Revisa la sucursal y el plazo: debe ser un entero entre 0 y 365 días.',
        401: 'Vuelve a iniciar sesión para consultar los lotes.',
        403: 'No tienes permisos para consultar los lotes.',
        404: 'La sucursal no está disponible para consultar sus lotes.',
        503: 'No se pudo validar la sucursal. Reintenta la consulta de lotes.',
      };
      if (consulta === consultaLotes.current) setErrorLotes(mensajes[status ?? 0] ?? 'No se pudo conectar para consultar los lotes. Reintenta.');
    } finally {
      if (consulta === consultaLotes.current) setConsultandoLotes(false);
    }
  };
  useEffect(() => {
    void cargarLotes();
    return () => { consultaLotes.current++; };
  }, [sucursalId, token, dias]);

  const refrescarInventario = async () => {
    await Promise.all([cargarStock(), cargarLotes()]);
  };

  const guardar = async (event: React.FormEvent) => {
    event.preventDefault();
    const cantidadActual = Number(cantidad);
    const stockMinimo = Number(minimo);
    if (!productoId || !sucursalId || !Number.isFinite(cantidadActual) || cantidadActual < 0 ||
      !Number.isFinite(stockMinimo) || stockMinimo < 0 || !motivo.trim()) {
      setError('Completa producto, sucursal, cantidades válidas y motivo.'); return;
    }
    setSaving(true); setError(''); setSuccess('');
    try {
      await axios.post(buildServiceUrl('inventory', '/stock/ajuste'), { productoId, sucursalId, cantidadActual, stockMinimo, motivo }, { headers });
      await cargarStock();
      setSuccess('Inventario actualizado.'); setMotivo('');
    } catch (e) { setError(axios.isAxiosError(e) ? e.response?.data?.message ?? 'No se pudo ajustar el inventario.' : 'No se pudo ajustar el inventario.'); }
    finally { setSaving(false); }
  };

  return <section>
    <h2>Inventario por sucursal</h2>
    <label>Sucursal <select disabled={recibiendo} value={sucursalId} onChange={e => setSucursalId(e.target.value)}>{sucursales.map(s => <option key={s.id} value={s.id}>{s.nombre}</option>)}</select></label>
    {error && <p role="alert">{error}</p>}{success && <p role="status">{success}</p>}
    {errorStock && <p role="alert">No se pudo consultar el inventario de la sucursal.{' '}
      <button type="button" disabled={consultandoStock || recibiendo} onClick={cargarStock}>Reintentar consulta de stock</button>
    </p>}
    <table style={{ width: '100%', margin: '1rem 0', borderCollapse: 'collapse', textAlign: 'left' }}><thead><tr style={{ borderBottom: '2px solid var(--color-line)' }}><th style={{ padding: '0.55rem 0.75rem' }}>Producto</th><th style={{ padding: '0.55rem 0.75rem' }}>Actual</th><th style={{ padding: '0.55rem 0.75rem' }}>Mínimo</th></tr></thead>
      <tbody>{stock.filter(s => s.sucursalId === sucursalId).map(s => <tr key={`${s.sucursalId}-${s.productoId}`} style={{ borderBottom: '1px solid var(--color-line)' }}><td style={{ padding: '0.55rem 0.75rem' }}>{productos.find(p => p.id === s.productoId)?.nombre ?? s.productoId}</td><td style={{ padding: '0.55rem 0.75rem' }}>{s.cantidadActual}</td><td style={{ padding: '0.55rem 0.75rem' }}>{s.stockMinimo}</td></tr>)}</tbody></table>
    {sucursalId && !consultandoStock && !errorStock && stock.filter(s => s.sucursalId === sucursalId).length === 0 && <p>No hay stock registrado en esta sucursal.</p>}
    <div style={{ display: 'flex', flexWrap: 'wrap', gap: '1rem', alignItems: 'flex-start' }}>
    <form aria-labelledby="ajuste-inventario-titulo" onSubmit={guardar} style={{ display: 'grid', gap: '0.75rem', flex: '1 1 360px', maxWidth: 520, background: 'var(--color-surface)', padding: '1rem', border: '1px solid var(--color-line)', borderRadius: 8 }}>
      <h3 id="ajuste-inventario-titulo">Registrar ajuste</h3>
      <label>Producto <select value={productoId} onChange={e => setProductoId(e.target.value)}>{productos.map(p => <option key={p.id} value={p.id}>{p.nombre}</option>)}</select></label>
      <label>Cantidad actual <input type="number" min="0" step="0.0001" value={cantidad} onChange={e => setCantidad(e.target.value)} required /></label>
      <label>Stock mínimo <input type="number" min="0" step="0.0001" value={minimo} onChange={e => setMinimo(e.target.value)} required /></label>
      <label>Motivo <input value={motivo} onChange={e => setMotivo(e.target.value)} maxLength={180} required /></label>
      <button type="submit" disabled={saving || recibiendo}>{saving ? 'Guardando…' : 'Guardar ajuste'}</button>
    </form>
    {esAdmin && token && <RecepcionMercaderiaForm
      productos={productos.filter(p => 'isActive' in p && p.isActive === true)}
      sucursales={sucursales.filter(s => s.activa)}
      sucursalId={sucursalId}
      onSucursalChange={setSucursalId}
      token={token}
      ajustePendiente={saving}
      onPendiente={setRecibiendo}
      onRegistrada={refrescarInventario}
    />}
    </div>
    <section aria-labelledby="lotes-titulo">
      <h3 id="lotes-titulo">Lotes por vencer</h3>
      <label>Vencen en los próximos días <input type="number" min="0" max="365" step="1" value={dias} disabled={recibiendo} onChange={e => setDias(e.target.value)} /></label>
      <p>Desde hoy, incluyendo el último día del plazo.</p>
      {consultandoLotes ? <p role="status">Consultando lotes…</p> : errorLotes ? <p role="alert">{errorLotes}{' '}
        <button type="button" disabled={recibiendo} onClick={cargarLotes}>Reintentar consulta de lotes</button>
      </p> : sucursalId && <>
        <table aria-label="Lotes por vencer" style={{ width: '100%', borderCollapse: 'collapse', textAlign: 'left', marginTop: '0.5rem' }}><thead><tr style={{ borderBottom: '2px solid var(--color-line)' }}><th style={{ padding: '0.55rem 0.75rem' }}>Producto</th><th style={{ padding: '0.55rem 0.75rem' }}>Cantidad</th><th style={{ padding: '0.55rem 0.75rem' }}>Vencimiento</th></tr></thead>
          <tbody>{lotes.filter(l => l.sucursalId === sucursalId).map(l => <tr key={l.id} style={{ borderBottom: '1px solid var(--color-line)' }}>
            <td style={{ padding: '0.55rem 0.75rem' }}>{productos.find(p => p.id === l.productoId)?.nombre ?? l.productoId}</td>
            <td style={{ padding: '0.55rem 0.75rem' }}>{l.cantidad}</td><td style={{ padding: '0.55rem 0.75rem' }}><time dateTime={l.fechaVencimiento}>{l.fechaVencimiento}</time></td>
          </tr>)}</tbody>
        </table>
        {lotes.length === 0 && <p>No hay lotes por vencer en este plazo.</p>}
      </>}
    </section>
  </section>;
}
