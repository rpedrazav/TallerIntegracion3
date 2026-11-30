import React from 'react';
import { Link } from 'react-router-dom';
import { useTenantStore } from '../store/useTenantStore';

export default function AdminDashboard() {
  const esSuperAdmin = useTenantStore(state => state.esSuperAdmin);
  const sections = [
    ['/admin/usuarios', 'Usuarios', 'Crear, editar y desactivar cuentas del minimarket.'],
    ['/admin/roles', 'Roles', 'Asignar funciones a usuarios activos.'],
    ['/admin/inventario', 'Inventario', 'Consultar existencias por producto y sucursal.'],
    ['/admin/sucursales', 'Sucursales', 'Crear y consultar sucursales del minimarket.'],
    ['/admin/productos', 'Productos', 'Mantener el catálogo y precios.'],
    ...(esSuperAdmin ? [] : [['/admin/boletas', 'Boletas', 'Consultar boletas electrónicas por fecha.']]),
    ['/admin/configuracion', 'Configuración del minimarket', 'Gestionar datos regionales y fiscales.'],
    ['/ventas-turno', 'Ventas del turno', 'Consultar y anular ventas de turnos abiertos.'],
  ];
  return <section>
    <h2>Administración del minimarket</h2>
    <p>Selecciona un área para gestionar tu tienda.</p>
    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(230px, 1fr))', gap: '1rem' }}>
      {sections.map(([to, name, description]) => <Link key={to} to={to} style={{ display: 'block', padding: '1.25rem', border: '1px solid var(--color-line)', borderRadius: 12, background: 'var(--color-surface)', color: 'var(--color-ink)', textDecoration: 'none' }}>
        <strong>{name}</strong><p>{description}</p>
      </Link>)}
    </div>
  </section>;
}
