const assert = require('node:assert/strict');
const { tokenFromPage, refreshFromPage } = require('./session-test-helpers.cjs');

exports.verificar = async ({ browser, shop, adminPage, api }) => {
  const origin = new URL(adminPage.url()).origin;
  const context = await browser.newContext();
  const page = await context.newPage();
  try {
    await page.goto(origin + '/login');
    const credentials = { nombreUsuario: 'vendedor1', contrasena: 'admin123' };
    const missingCsrf = await context.request.post(api + '/auth/login', {
      headers: { Origin: origin, 'X-NobleStep-Browser': '1' }, data: credentials
    });
    assert.equal(missingCsrf.status(), 403);
    const csrfResponse = await context.request.get(api + '/auth/session/csrf', { headers: { Origin: origin } });
    assert.equal(csrfResponse.status(), 200);
    const csrf = (await csrfResponse.json()).token;
    const headers = { Origin: origin, 'X-NobleStep-Browser': '1', 'X-NobleStep-CSRF': csrf };
    const login = await context.request.post(api + '/auth/login', { headers, data: credentials });
    assert.equal(login.status(), 200);
    const session = await login.json();
    assert.equal(session.tokenRefresco, '');
    assert.ok(new Date(session.expiracionTokenRefresco) - Date.now() <= 8 * 3600 * 1000);
    const cookie = (await context.cookies()).find(c => c.name === 'ns-dev-staff');
    assert.ok(cookie?.httpOnly);
    assert.equal(cookie.path, '/');
    assert.equal(new URL(api).hostname, cookie.domain);
    const evil = await context.request.post(api + '/auth/refresh', { headers: { ...headers, Origin: 'https://evil.example' }, data: {} });
    assert.equal(evil.status(), 403);
    const invalid = await context.request.post(api + '/auth/refresh', { headers: { ...headers, 'X-NobleStep-CSRF': 'invalid' }, data: {} });
    assert.equal(invalid.status(), 403);
    const missing = await context.request.post(api + '/auth/refresh', { headers: { Origin: origin, 'X-NobleStep-Browser': '1' }, data: {} });
    assert.equal(missing.status(), 403);
    await page.goto(origin + '/sales');
    await page.waitForURL('**/sales');
    const secondTab = await context.newPage();
    await Promise.all([page.reload(), secondTab.goto(origin + '/sales')]);
    await page.waitForURL('**/sales');
    await secondTab.waitForURL('**/sales');
    const secondToken = await tokenFromPage(secondTab, api, '/sales');
    assert.equal((await fetch(api + '/sales', { headers: { Authorization: 'Bearer ' + secondToken } })).status, 200);
    await secondTab.close();
    const access = await tokenFromPage(page, api, '/sales');
    const stored = await page.evaluate(() => Object.keys(sessionStorage).concat(Object.keys(localStorage))
      .filter(k => ['currentUser','ecommerce_token','ecommerce_refresh_token','ecommerce_customer'].includes(k)));
    assert.deepEqual(stored, []);
    assert.ok(!(await page.evaluate(() => document.cookie)).includes('ns-dev-staff'));
    const refresh = await refreshFromPage(page, false);
    // No Authorization: logout must work even when the access token is already expired.
    const logout = await context.request.post(api + '/auth/session/logout', { headers, data: {} });
    assert.equal(logout.status(), 200);
    assert.ok(!(await context.cookies()).some(c => c.name === 'ns-dev-staff'));
    assert.equal((await fetch(api + '/sales', { headers: { Authorization: 'Bearer ' + access } })).status, 401);
    assert.equal((await fetch(api + '/auth/refresh', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ tokenRefresco: refresh }) })).status, 401);
    await page.reload();
    await page.waitForURL('**/login');
    console.log('Sesiones: HttpOnly, acceso en memoria, recarga, CSRF ausente/inválido, origen ajeno y logout sin JWT y renovación simultánea en dos pestañas verificados.');
  } finally { await context.close(); }
};
