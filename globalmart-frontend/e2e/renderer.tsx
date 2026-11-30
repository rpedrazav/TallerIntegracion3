import React from 'react';
import { createRoot } from 'react-dom/client';
import { HashRouter } from 'react-router-dom';
import Pos from '../src/pages/Pos';
import Admin from '../src/pages/Admin';
import TenantConfig from '../src/components/admin/TenantConfig';
import App from '../src/App';
import { useTenantStore } from '../src/store/useTenantStore';
import '../src/index.css';

// Renderer real; el puente de sesión se inyecta desde Playwright.
const tenantConfigToken = [
  btoa(JSON.stringify({ alg: 'none', typ: 'JWT' })),
  btoa(JSON.stringify({ tenant_id: 'tenant-a', active_role: 'ADMIN', roles: ['ADMIN'] })),
  '',
].join('.');

const component = new URLSearchParams(window.location.search).get('component');

// Sin AdminRoute, el harness deja el token en el store como lo haría la ruta.
if (component === 'tenant-config') useTenantStore.getState().setToken(tenantConfigToken);
if (component === 'admin') void window.api.getToken().then(t => useTenantStore.getState().setToken(t));

createRoot(document.getElementById('root')!).render(
  component === 'app' ? <App /> : component === 'tenant-config' ? <TenantConfig /> : component === 'admin' ? <HashRouter><Admin /></HashRouter> : <HashRouter><Pos /></HashRouter>
);
