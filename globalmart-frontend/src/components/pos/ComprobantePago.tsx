import React, { useEffect, useState } from 'react';
import { dteApi } from '../../api/client';
import type { DteResponse, VentaPendiente } from '../../api/client';
import { buildSafeReceiptData } from './receiptData';
import './ComprobantePago.css';

export interface ComprobantePagoProps {
  venta: VentaPendiente;
  reference?: string | null;
  change?: number | null;
  cashReceived?: number | null;
  onPrint?: () => void;
}

const money = (value: number) => `$ ${value.toLocaleString('es-CL')}`;

export default function ComprobantePago({
  venta,
  reference,
  change,
  cashReceived,
  onPrint,
}: ComprobantePagoProps) {
  const documentoId = venta.documento_id;
  const ventaId = venta.id;
  const [intento, setIntento] = useState(0);
  const [consulta, setConsulta] = useState<{ clave: string; dte: DteResponse | null }>();
  const clave = `${ventaId}:${documentoId}:${intento}`;

  useEffect(() => {
    if (!documentoId) return;
    const controller = new AbortController();
    dteApi.getById(documentoId, controller.signal).then(dte => {
      if (!controller.signal.aborted) {
        setConsulta({ clave, dte: dte.id === documentoId && dte.ventaId === ventaId ? dte : null });
      }
    }).catch(() => {
      if (!controller.signal.aborted) setConsulta({ clave, dte: null });
    });
    return () => controller.abort();
  }, [clave, documentoId, ventaId]);

  if (documentoId && consulta?.clave !== clave) return <p role="status">Consultando boleta electrónica…</p>;
  const dte = documentoId ? consulta?.dte ?? undefined : undefined;
  if (documentoId && !dte) {
    return (
      <div>
        <p role="alert">No se pudo consultar la boleta electrónica. El cobro sigue confirmado.</p>
        <button type="button" onClick={() => setIntento(actual => actual + 1)}>Reintentar consulta</button>
      </div>
    );
  }
  const receipt = buildSafeReceiptData(venta, { reference, change, cashReceived, dte });

  const handlePrint = () => {
    if (onPrint) {
      onPrint();
    } else if (typeof window !== 'undefined' && typeof window.print === 'function') {
      window.print();
    }
  };

  const fechaVenta = receipt.fechaIso
    ? new Date(receipt.fechaIso).toLocaleString('es-CL')
    : new Date().toLocaleString('es-CL');

  return (
    <div className="comprobante-wrapper" aria-label="Comprobante de pago seguro">
      <div className="comprobante-ticket">
        {/* Rótulo destacado como simulado (S2-108) */}
        <div className="comprobante-ticket__header">
          <p className="comprobante-ticket__title">{dte ? 'Boleta electrónica' : 'GLOBALMART OS'}</p>
          <div className="comprobante-ticket__simulated-badge" role="status">
            {receipt.rotuloSimulado}
          </div>
          {dte ? (
            <div>
              {dte.emisor ? (
                <>
                  <p>{dte.emisor.razonSocial}</p>
                  {dte.emisor.rut && <p>RUT {dte.emisor.rut}</p>}
                  {dte.emisor.giro && <p>{dte.emisor.giro}</p>}
                  {dte.emisor.direccion && <p>{dte.emisor.direccion}</p>}
                </>
              ) : <p>Emisor histórico no disponible</p>}
              <p role="status">Estado SII: {dte.estado}</p>
            </div>
          ) : (
            <div className="comprobante-ticket__dte-notice">
              <div>{receipt.avisoNoTributario}</div>
              <div>No hay boleta electrónica disponible.</div>
            </div>
          )}
        </div>

        {/* Metadatos autoritativos de la venta (GET /ventas/{id}) */}
        <div className="comprobante-ticket__meta">
          <div className="comprobante-ticket__row">
            <span>Venta:</span>
            <strong>#{receipt.ventaCodigoCorto}</strong>
          </div>
          <div className="comprobante-ticket__row">
            <span>Fecha:</span>
            <span>{fechaVenta}</span>
          </div>
          <div className="comprobante-ticket__row">
            <span>Estado MS-5:</span>
            <strong>{receipt.estado}</strong>
          </div>
        </div>

        {/* Detalle de ítems de la venta */}
        {dte && !dte.detalleDisponible && <p>Detalle histórico no disponible</p>}
        {receipt.items.length > 0 && (
          <table className="comprobante-ticket__items-table" aria-label="Detalle de productos">
            <thead>
              <tr>
                <th>Ítem</th>
                <th style={{ textAlign: 'center' }}>Cant</th>
                {dte && <><th>Precio unit.</th><th>Neto</th><th>IVA</th></>}
                <th style={{ textAlign: 'right' }}>Total</th>
              </tr>
            </thead>
            <tbody>
              {receipt.items.map((item) => (
                <tr key={item.id}>
                  <td>
                    {item.nombre}
                    {item.pesoKg != null && (
                      <span style={{ fontSize: '0.7rem', display: 'block', color: 'var(--color-ink-soft)' }}>
                        ({item.pesoKg.toFixed(3)} kg)
                      </span>
                    )}
                  </td>
                  <td style={{ textAlign: 'center' }}>
                    {item.pesoKg != null
                      ? `${item.pesoKg.toFixed(3)} kg`
                      : `${item.cantidad.toLocaleString('es-CL')}${item.unidad ? ` ${item.unidad}` : ''}`}
                  </td>
                  {dte && <><td>{money(item.precioUnitario)}</td><td>{money(item.subtotal)}</td><td>{item.iva != null && money(item.iva)}</td></>}
                  <td style={{ textAlign: 'right' }}>{money(item.total ?? item.subtotal)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}

        {/* Montos autoritativos de MS-5 */}
        <div className="comprobante-ticket__totals">
          <div className="comprobante-ticket__row">
            <span>{dte ? 'Neto:' : 'Subtotal (MS-5):'}</span>
            <span>{money(receipt.subtotal)}</span>
          </div>
          <div className="comprobante-ticket__row">
            <span>{dte ? 'IVA:' : 'Impuestos (MS-5):'}</span>
            <span>{money(receipt.impuestos)}</span>
          </div>
          <div className="comprobante-ticket__row comprobante-ticket__total-final">
            <span>TOTAL:</span>
            <strong>{money(receipt.total)}</strong>
          </div>
        </div>

        {/* Información de pago seguro sin datos sensibles (S2-108) */}
        <div className="comprobante-ticket__payment-info">
          <div className="comprobante-ticket__row">
            <span>Método de pago:</span>
            <strong>{receipt.metodoPago}</strong>
          </div>

          {receipt.esTarjeta ? (
            <>
              {receipt.referenciaOpaca && (
                <div className="comprobante-ticket__row">
                  <span>Referencia opaca:</span>
                  <code>{receipt.referenciaOpaca}</code>
                </div>
              )}
              <div className="comprobante-ticket__row" style={{ fontSize: '0.75rem', color: 'var(--color-ink-soft)' }}>
                <span>Seguridad:</span>
                <span>Sin datos sensibles almacenados (PCI-DSS)</span>
              </div>
            </>
          ) : (
            <>
              {receipt.montoRecibido != null && (
                <div className="comprobante-ticket__row">
                  <span>Monto recibido:</span>
                  <span>{money(receipt.montoRecibido)}</span>
                </div>
              )}
              {receipt.vuelto != null && (
                <div className="comprobante-ticket__row">
                  <span>Vuelto MS-5:</span>
                  <span>{money(receipt.vuelto)}</span>
                </div>
              )}
            </>
          )}

          {/* Sin inventar folio DTE (S2-108) */}
          <div className="comprobante-ticket__row" style={{ fontSize: '0.75rem', color: 'var(--color-ink-soft)' }}>
            <span>Folio DTE:</span>
            <span>{receipt.folioDte}</span>
          </div>
        </div>

        {!dte && <div className="comprobante-ticket__footer">
          <p style={{ margin: 0 }}>Montos coincidentes con MS-5 · Sin captura de datos sensibles</p>
        </div>}
      </div>

      <div className="comprobante-ticket__actions">
        <button
          type="button"
          className="comprobante-ticket__print-btn"
          onClick={handlePrint}
          aria-label="Imprimir comprobante"
        >
          Imprimir comprobante
        </button>
      </div>
    </div>
  );
}
