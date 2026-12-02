const { tokenFromPage, refreshFromPage, loginUi } = require('./session-test-helpers.cjs');
const assert = require('node:assert/strict');
const { mkdir } = require('node:fs/promises');
const path = require('node:path');

// Invoked by checkout-reload only inside the disposable MySQL/browser rehearsal.
exports.verificar = async function ({ browser, shop, adminPage, api, inbox, order, ownerToken }) {
  const page = await browser.newPage({ viewport: { width: 390, height: 844 } });
  const email = `estados-${Date.now()}@example.invalid`;
  const password = '  FraseSegura2026  ';
  const request = (route, method, body, token) => fetch(api + route, {
    method, headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: 'Bearer ' + token } : {}) },
    ...(body !== undefined ? { body: JSON.stringify(body) } : {})
  });
  async function revisar(pagina, nombre) {
    if (process.env.NOBLESTEP_SMOKE_A11Y !== '1') return;
    const folder = path.resolve(__dirname, '../.angular/review-states');
    await mkdir(folder, { recursive: true });
    await pagina.addScriptTag({ path: require.resolve('axe-core/axe.min.js') });
    const findings = await pagina.evaluate(async () => (await axe.run(document, { runOnly: { type: 'tag', values: ['wcag2a','wcag2aa','wcag21a','wcag21aa'] } })).violations.filter(v => ['critical','serious'].includes(v.impact)).map(v => ({ id: v.id, nodes: v.nodes.map(n => ({ target: n.target, html: n.html })) })));
    const overflow = await pagina.evaluate(() => {
      const account = document.querySelector('.account-container');
      return account && account.scrollWidth > account.clientWidth + 1;
    });
    assert.ok(!overflow, 'Desbordamiento dentro de la cuenta: ' + nombre);
    await pagina.screenshot({ path: path.join(folder, nombre + '.png') });
    assert.deepEqual(findings, [], 'Accesibilidad del estado ' + nombre);
  }
  async function waitEmail(after) {
    for (let i = 0; i < 80; i++) {
      const message = inbox.slice(after).findLast(m => m.to.includes(email) && /resetToken=|[?&]token=/.test(m.html));
      if (message) {
        const link = message.html.match(/href=['"]([^'"]+(?:resetToken|token)=[^'"]+)['"]/)?.[1]?.replaceAll('&amp;', '&');
        if (link) return new URL(link);
      }
      await page.waitForTimeout(200);
    }
    throw new Error('No llegó el correo de recuperación al buzón aislado.');
  }
  try {
    assert.equal((await request('/ecommerce/auth/register', 'POST', { correo: email, contrasena: 'weak', nombreCompleto: 'Cliente Estados' })).status, 400);
    const registration = await request('/ecommerce/auth/register', 'POST', { correo: email, contrasena: password, nombreCompleto: 'Cliente Estados', telefono: '999999999' });
    assert.equal(registration.status, 200);
    const customer = await registration.json();
    await page.goto(shop + '/login?returnUrl=%2Faccount');
    await page.locator('#email').fill(email);
    await page.locator('#password').fill(password);
    await loginUi(page, api + '/ecommerce/auth/login');
    await page.waitForURL('**/account');
    let activeRefresh = await refreshFromPage(page, true);
    await page.locator('.account-nav button').filter({ hasText: 'Mi Perfil' }).click();
    await page.getByRole('button', { name: 'Editar Perfil', exact: true }).click();
    await page.getByLabel('Nombre Completo', { exact: true }).fill('Borrador Cancelado');
    await page.getByRole('button', { name: 'Cancelar', exact: true }).click();
    await page.getByRole('button', { name: 'Editar Perfil', exact: true }).click();
    assert.equal(await page.getByLabel('Nombre Completo', { exact: true }).inputValue(), 'Cliente Estados');
    await page.getByLabel('Nombre Completo', { exact: true }).fill('Cliente Actualizado');
    const profileUrl = api + '/ecommerce/auth/profile';
    await page.route(profileUrl, route => route.request().method() === 'PUT'
      ? route.fulfill({ status: 503, json: { message: 'Ensayo de dependencia caída' } }) : route.continue());
    await page.getByRole('button', { name: 'Guardar Cambios', exact: true }).click();
    await page.getByRole('alert').getByText(/No se pudo guardar el perfil/).waitFor();
    assert.equal(await page.getByLabel('Nombre Completo', { exact: true }).inputValue(), 'Cliente Actualizado');
    await revisar(page, 'perfil-error-recuperable');
    await page.unroute(profileUrl);
    await page.getByLabel('Teléfono', { exact: true }).fill('');
    const saved = page.waitForResponse(r => r.url() === profileUrl && r.request().method() === 'PUT');
    await page.getByRole('button', { name: 'Guardar Cambios', exact: true }).click();
    assert.equal((await saved).status(), 200);
    const profile = await (await request('/ecommerce/auth/profile', 'GET', undefined, customer.token)).json();
    assert.equal(profile.nombreCompleto, 'Cliente Actualizado');
    assert.equal(profile.telefono, null);
    const rotations = await Promise.all([0,1].map(() => request('/ecommerce/auth/refresh-token', 'POST', { tokenRefresco: activeRefresh })));
    assert.deepEqual(rotations.map(r => r.status).sort(), [200,401]);
    const winner = await rotations.find(r => r.status === 200).json();
    assert.equal((await request('/ecommerce/auth/profile', 'GET', undefined, winner.token)).status, 401,
      'Reutilizar el token consumido debe revocar también el JWT sucesor.');
    assert.equal((await request('/ecommerce/auth/refresh-token', 'POST', { tokenRefresco: winner.tokenRefresco })).status, 401);
    assert.equal((await request('/ecommerce/auth/profile', 'GET', undefined, customer.token)).status, 200,
      'Otra familia de la misma cuenta debe seguir activa.');
    activeRefresh = customer.tokenRefresco; // This separate family is still active until password reset.

    console.log('Estados: contraseña con espacios preservada; perfil cancela, conserva el borrador tras 503 y permite reintentar.');

    const adminToken = await tokenFromPage(adminPage, api, '/admin/ecommerce-orders');
    const sellerResponse = await request('/auth/login', 'POST', { nombreUsuario: 'vendedor1', contrasena: 'admin123' });
    assert.equal(sellerResponse.status, 200);
    const seller = await sellerResponse.json();

    const internal = ['/users', '/purchases', '/suppliers', '/reports/profit-loss', '/reports/inventory-valuation', '/dashboard/metrics', '/admin/ecommerce-orders', '/admin/shipping/zones'];
    for (const route of internal) {
      assert.equal((await request(route, 'GET')).status, 401, 'Anónimo ' + route);
      assert.equal((await request(route, 'GET', undefined, customer.token)).status, 403, 'Cliente ' + route);
      assert.equal((await request(route, 'GET', undefined, seller.token)).status, 403, 'Vendedor ' + route);
    }
    assert.equal((await request('/categories', 'GET', undefined, customer.token)).status, 403);
    assert.equal((await request('/products', 'GET', undefined, seller.token)).status, 200);
    assert.equal((await request('/sales/900', 'GET', undefined, seller.token)).status, 404);
    assert.equal((await request('/sales/900/receipt', 'GET', undefined, seller.token)).status, 404);
    const ownSaleResponse = await request('/sales', 'POST', { clienteId: 1, metodoPago: 'efectivo', montoRecibido: 100, detalles: [{ productoId: 2, cantidad: 1 }] }, seller.token);
    assert.equal(ownSaleResponse.status, 201);
    const ownSale = await ownSaleResponse.json();
    assert.equal((await request('/sales/' + ownSale.id, 'GET', undefined, seller.token)).status, 200);
    const sellerSales = await (await request('/sales', 'GET', undefined, seller.token)).json();
    assert.equal(sellerSales.total, 1);
    for (const [route, method] of [['/users','POST'], ['/products','POST'], ['/products/2','PUT'], ['/purchases','POST'], ['/products/2/variants','POST']]) {
      assert.equal((await request(route, method, {}, customer.token)).status, 403, 'Cliente ' + method + ' ' + route);
      assert.equal((await request(route, method, {}, seller.token)).status, 403, 'Vendedor ' + method + ' ' + route);
    }
    const sellerPage = await browser.newPage();
    const adminOrigin = new URL(adminPage.url()).origin;
    await sellerPage.goto(adminOrigin + '/login');
    await sellerPage.locator('#username').fill('vendedor1');
    await sellerPage.locator('#password').fill('admin123');
    await loginUi(sellerPage, api + '/auth/login');
    await sellerPage.waitForURL('**/sales');
    await sellerPage.goto(adminOrigin + '/purchases');
    await sellerPage.waitForURL('**/sales');
    assert.equal(await sellerPage.locator('a[routerLink="/purchases"]').count(), 0);
    await sellerPage.goto(adminOrigin + '/sales/new');
    await sellerPage.locator('.cs-tabs button').filter({ hasText: 'Nuevo cliente' }).click();
    await sellerPage.getByLabel('Nombre Completo *', { exact: true }).fill('Nombre Manual');
    await sellerPage.route(api + '/dni/12345678', route => route.fulfill({ status: 503, json: { message: 'Consulta temporalmente no disponible.' } }));
    await sellerPage.getByLabel('DNI para consulta').fill('12345678');
    await sellerPage.locator('.cs-dni-btn').click();
    await sellerPage.getByRole('alert').getByText('Consulta temporalmente no disponible.').waitFor();
    assert.equal(await sellerPage.getByLabel('Nombre Completo *', { exact: true }).inputValue(), 'Nombre Manual');
    assert.equal(await sellerPage.getByLabel('Nombre Completo *', { exact: true }).isEnabled(), true);
    await revisar(sellerPage, 'dni-error-datos-manuales');
    await sellerPage.close();
    console.log('Seguridad: permisos de anónimo, cliente y vendedor; ventas propias y ajenas comprobadas por HTTP.');

    const row = adminPage.locator('tbody tr').filter({ hasText: order.numeroPedido });
    await row.getByRole('button', { name: 'Ver Detalles', exact: true }).click();
    const orderDialog = adminPage.getByRole('dialog', { name: 'Detalle del pedido' });
    await orderDialog.getByText('Comprobantes emitidos externamente', { exact: true }).click();
    await orderDialog.getByLabel('Serie', { exact: true }).fill('FTEST');
    await orderDialog.getByLabel('Número', { exact: true }).fill(String(order.id));
    await orderDialog.getByLabel('Fecha de emisión', { exact: true }).fill(new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Lima', year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date()));
    const file = orderDialog.getByLabel('PDF', { exact: true });
    await file.setInputFiles({ name: 'incorrecto.txt', mimeType: 'text/plain', buffer: Buffer.from('invalid') });
    await orderDialog.locator('button[type=submit]').click();
    await orderDialog.getByRole('alert').getByText(/Selecciona un PDF/).waitFor();
    await file.setInputFiles({ name: 'documento.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.4\n1 0 obj<</Type/Catalog>>endobj\n%%EOF') });
    const documentsUrl = api + `/ecommerce/orders/${order.id}/fiscal-documents`;
    await adminPage.route(documentsUrl, route => route.request().method() === 'POST' ? route.fulfill({ status: 503, json: { message: 'Ensayo: archivo temporalmente no disponible' } }) : route.continue());
    await orderDialog.locator('button[type=submit]').click();
    await orderDialog.getByRole('alert').getByText(/Ensayo: archivo/).waitFor();
    assert.equal(await orderDialog.getByLabel('Serie', { exact: true }).inputValue(), 'FTEST');
    await revisar(adminPage, 'documento-error-recuperable');
    await adminPage.unroute(documentsUrl);
    const documentSaved = adminPage.waitForResponse(r => r.url() === documentsUrl && r.request().method() === 'POST');
    await orderDialog.locator('button[type=submit]').click();
    assert.equal((await documentSaved).status(), 200);
    await orderDialog.getByRole('status').getByText('Documento registrado correctamente.').waitFor();
    const docs = await (await request(`/ecommerce/orders/${order.id}/fiscal-documents`, 'GET', undefined, ownerToken)).json();
    assert.ok(docs.length > 0);
    const documentUrl = `/ecommerce/orders/${order.id}/fiscal-documents/${docs[0].id}`;
    assert.equal((await request(documentUrl, 'GET')).status, 401);
    assert.equal((await request(documentUrl, 'GET', undefined, customer.token)).status, 404);
    assert.equal((await request(documentUrl, 'GET', undefined, seller.token)).status, 404);
    const sellerRotations = await Promise.all([0,1].map(() => request('/auth/refresh', 'POST', { tokenRefresco: seller.tokenRefresco })));
    assert.deepEqual(sellerRotations.map(r => r.status).sort(), [200,401]);
    const sellerWinner = await sellerRotations.find(r => r.status === 200).json();
    assert.equal((await request('/products', 'GET', undefined, sellerWinner.token)).status, 401);
    assert.equal((await request('/auth/refresh', 'POST', { tokenRefresco: sellerWinner.tokenRefresco })).status, 401);
    const downloaded = await request(documentUrl, 'GET', undefined, ownerToken);
    assert.equal(downloaded.status, 200);
    assert.ok(downloaded.headers.get('content-disposition')?.includes('attachment'));
    console.log('Estados: PDF inválido rechazado, carga recuperada tras 503 y documento privado descargable por su titular.');

    const resetPage = await browser.newPage({ viewport: { width: 390, height: 844 } });
    const resetRequests = [];
    resetPage.on('request', r => { if (/forgot-password|reset-password/.test(r.url()) && r.method() === 'POST') resetRequests.push(new URL(r.url()).pathname); });
    await resetPage.goto(shop + '/login');
    await resetPage.getByRole('button', { name: '¿Olvidaste tu contraseña?', exact: true }).click();
    const dialog = resetPage.getByRole('dialog', { name: 'Recuperar contraseña' });
    await dialog.getByLabel('Correo electrónico').fill(email);
    const start = inbox.length;
    await dialog.getByRole('button', { name: 'Enviar enlace', exact: true }).click();
    await dialog.getByRole('status').waitFor();
    const link = await waitEmail(start);
    const token = link.searchParams.get('token') || link.searchParams.get('resetToken');
    await resetPage.goto(link.href);
    await resetPage.getByLabel('Nueva contraseña', { exact: true }).fill('NuevaFraseSegura2026');
    await resetPage.getByLabel('Confirmar nueva contraseña', { exact: true }).fill('NuevaFraseSegura2026');
    assert.equal(new URL(resetPage.url()).searchParams.has('token') || new URL(resetPage.url()).searchParams.has('resetToken'), false);
    await revisar(resetPage, 'recuperacion-nueva-contrasena');
    const resetResponse = resetPage.waitForResponse(r => r.url() === api + '/ecommerce/auth/reset-password');
    await resetPage.getByRole('button', { name: 'Cambiar contraseña', exact: true }).click();
    assert.equal((await resetResponse).status(), 200);
    assert.equal((await request('/ecommerce/auth/profile', 'GET', undefined, customer.token)).status, 401);
    assert.equal((await request('/ecommerce/auth/refresh-token', 'POST', { tokenRefresco: activeRefresh })).status, 401);
    assert.equal((await request('/ecommerce/auth/reset-password', 'POST', { token, nuevaContrasena: 'OtroIntentoSeguro2026' })).status, 400);
    const beforeRace = inbox.length;
    const raceRequest = await request('/ecommerce/auth/forgot-password', 'POST', { correo: email });
    if (raceRequest.status !== 200) throw new Error('Segunda solicitud de recuperación: HTTP ' + raceRequest.status + ', peticiones previas del navegador ' + JSON.stringify(resetRequests) + ', respuesta ' + await raceRequest.text());
    const raceLink = await waitEmail(beforeRace);
    const raceToken = raceLink.searchParams.get('token') || raceLink.searchParams.get('resetToken');
    const results = await Promise.all(['FraseConcurrenteUno2026', 'FraseConcurrenteDos2026'].map(nuevaContrasena => request('/ecommerce/auth/reset-password', 'POST', { token: raceToken, nuevaContrasena })));
    assert.deepEqual(results.map(r => r.status).sort(), [200, 400]);
    await resetPage.close();
    console.log('Seguridad: recuperación real por correo aislado, revocación de acceso/refresh, token de un uso y carrera de restablecimiento.');

  } finally { await page.close(); }
};
