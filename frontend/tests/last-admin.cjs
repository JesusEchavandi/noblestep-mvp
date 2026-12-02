const assert = require('node:assert/strict');

// Only call against the disposable integration database, never manual/production.
exports.verificar = async function ({ api, token }) {
  const password = 'EnsayoAdministrador2026!';
  const call = (route, method = 'GET', body, access = token) => fetch(api + route, {
    method, headers: { Authorization: 'Bearer ' + access, 'Content-Type': 'application/json' },
    ...(body ? { body: JSON.stringify(body) } : {})
  });
  const ids = [];
  const credentials = new Map();
  for (let i = 0; i < 2; i++) {
    const name = `raceadmin${Date.now()}${i}`;
    const result = await call('/users', 'POST', { nombreUsuario: name, nombreCompleto: 'Administrador Ensayo', correo: name + '@example.invalid', contrasena: password, rol: 'Administrador' });
    assert.equal(result.status, 201);
    const user = await result.json(); ids.push(user.id); credentials.set(user.id, { nombreUsuario: name, contrasena: password });
  }
  const original = await (await call('/users')).json();
  const active = original.filter(u => u.activo && u.rol === 'Administrador');
  for (const user of active) if (!credentials.has(user.id)) credentials.set(user.id, { nombreUsuario: user.nombreUsuario, contrasena: process.env.NOBLESTEP_UI_PASSWORD || 'admin123' });
  async function loginUser(user) {
    for (let attempt = 0; attempt < 2; attempt++) {
      const response = await fetch(api + '/auth/login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(credentials.get(user.id)) });
      if (response.status !== 429) return response;
      console.log('Último administrador: esperando el límite real de login.');
      await new Promise(resolve => setTimeout(resolve, (Number(response.headers.get('retry-after') || 60) + 1) * 1000));
    }
    throw new Error('No se recuperó el presupuesto de login del ensayo.');
  }
  const sessions = new Map();
  for (const user of active) {
    const response = await loginUser(user); assert.equal(response.status, 200);
    sessions.set(user.id, (await response.json()).token);
  }
  const results = await Promise.all(active.map(u => call('/users/' + u.id + '/deactivate', 'POST', undefined, sessions.get(u.id))));
  assert.ok(results.every(r => [204,400,401].includes(r.status)), 'No debe aparecer 500 ni deadlock sin controlar.');
  let survivor;
  for (const user of active) {
    const response = await loginUser(user);
    if (response.status === 200) { survivor = { user, token: (await response.json()).token }; break; }
    assert.equal(response.status, 401);
  }
  assert.ok(survivor, 'Debe sobrevivir al menos un administrador autenticable.');
  const list = await (await call('/users', 'GET', undefined, survivor.token)).json();
  assert.equal(list.filter(u => u.activo && u.rol === 'Administrador').length, 1);
  assert.equal((await call('/users/' + survivor.user.id + '/deactivate', 'POST', undefined, survivor.token)).status, 400);
  const user = survivor.user;
  assert.equal((await call('/users/' + user.id, 'PUT', { ...user, activo: false }, survivor.token)).status, 400);
  assert.equal((await call('/users/' + user.id, 'PUT', { ...user, activo: true, rol: 'Vendedor' }, survivor.token)).status, 400);
  for (const previous of original.filter(u => u.activo))
    assert.equal((await call('/users/' + previous.id + '/activate', 'POST', undefined, survivor.token)).status, 204);
  console.log('MySQL: carrera de desactivación y último administrador por actualización/rol protegidos; usuarios originales reactivados.');
};
