import React from 'react';
import { Outlet, Link, useNavigate } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';
import { useTenantStore } from '../store/useTenantStore';
import { canAccessAdmin } from '../utils/adminAccess';
import logoHorizontal from '../../assets/logo-horizontal.png';

export default function AppLayout() {
  const { logout, token, loading } = useAuth();
  const { esAdmin, tenantNombre, setToken } = useTenantStore();
  const navigate = useNavigate();

  React.useEffect(() => {
    if (!loading) setToken(token);
  }, [loading, setToken, token]);

  const handleLogout = async () => {
    await logout();
    localStorage.removeItem('token');
    useTenantStore.getState().clear();
    navigate('/login', { replace: true });
  };

  return (
    <div style={{ backgroundColor: 'var(--color-bg)', color: 'var(--color-ink)', fontFamily: 'var(--font-sans)', minHeight: '100vh', display: 'flex', flexDirection: 'column' }}>
      <nav style={{ 
        display: 'flex', 
        justifyContent: 'space-between', 
        alignItems: 'center', 
        padding: '1rem 2rem', 
        backgroundColor: 'var(--color-primary)', /* Primario (guía de estilo) */
        color: 'var(--color-on-primary)',
        boxShadow: '0 4px 6px -1px rgba(0, 0, 0, 0.1)'
      }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: '2rem' }}>
          <Link to="/pos" style={{ display: 'inline-flex', alignItems: 'center', textDecoration: 'none' }} aria-label="GLOBALMART">
            <img
              src={logoHorizontal}
              alt="GLOBALMART"
              style={{ height: '38px', width: 'auto', borderRadius: '6px', display: 'block' }}
            />
          </Link>
          <div style={{ display: 'flex', gap: '1.5rem' }}>
            <Link to="/pos" style={{ color: 'var(--color-on-primary)', textDecoration: 'none', fontWeight: 500, opacity: 0.9, transition: 'opacity 0.2s' }} onMouseOver={(e) => e.currentTarget.style.opacity = '1'} onMouseOut={(e) => e.currentTarget.style.opacity = '0.9'}>Punto de Venta</Link>
            <Link to="/abrir-turno" style={{ color: 'var(--color-on-primary)', textDecoration: 'none', fontWeight: 500, opacity: 0.9, transition: 'opacity 0.2s' }} onMouseOver={(e) => e.currentTarget.style.opacity = '1'} onMouseOut={(e) => e.currentTarget.style.opacity = '0.9'}>Abrir Turno</Link>
            <Link to="/cerrar-turno" style={{ color: 'var(--color-on-primary)', textDecoration: 'none', fontWeight: 500, opacity: 0.9, transition: 'opacity 0.2s' }} onMouseOver={(e) => e.currentTarget.style.opacity = '1'} onMouseOut={(e) => e.currentTarget.style.opacity = '0.9'}>Cerrar Turno</Link>
            <Link to="/ventas-turno" style={{ color: 'var(--color-on-primary)', textDecoration: 'none', fontWeight: 500, opacity: 0.9, transition: 'opacity 0.2s' }} onMouseOver={(e) => e.currentTarget.style.opacity = '1'} onMouseOut={(e) => e.currentTarget.style.opacity = '0.9'}>Ventas del turno</Link>
            {canAccessAdmin(esAdmin) && (
              <Link to="/admin" style={{ color: 'var(--color-on-primary)', textDecoration: 'none', fontWeight: 500, opacity: 0.9, transition: 'opacity 0.2s' }}>Volver a administración</Link>
            )}
          </div>
        </div>
        <div style={{ display: 'flex', alignItems: 'center', gap: '1rem' }}>
          {tenantNombre && <span style={{ fontWeight: 700 }}>{tenantNombre}</span>}
          <span style={{ fontWeight: 500 }}>{esAdmin ? 'Administrador' : 'Caja'}</span>
          <button 
            onClick={handleLogout}
            style={{
              backgroundColor: 'var(--color-surface)',
              color: 'var(--color-primary)',
              border: 'none',
              padding: '0.5rem 1rem',
              borderRadius: '9999px',
              fontWeight: 600,
              cursor: 'pointer',
              transition: 'transform 0.1s, boxShadow 0.1s',
              boxShadow: '0 1px 3px rgba(0,0,0,0.1)'
            }}
            onMouseOver={(e) => { e.currentTarget.style.transform = 'scale(1.05)'; e.currentTarget.style.boxShadow = '0 4px 6px rgba(0,0,0,0.15)' }}
            onMouseOut={(e) => { e.currentTarget.style.transform = 'scale(1)'; e.currentTarget.style.boxShadow = '0 1px 3px rgba(0,0,0,0.1)' }}
          >
            Cerrar sesión
          </button>
        </div>
      </nav>
      <main style={{ padding: '2rem', flex: 1 }}>
        <Outlet />
      </main>
    </div>
  );
}
