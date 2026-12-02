const assert = require('node:assert/strict');
const { tokenFromPage } = require('./session-test-helpers.cjs');

exports.verificar = async ({ adminPage, api, ownerToken, evidence }) => {
  const adminToken = await tokenFromPage(adminPage, api, '/admin/ecommerce-orders');
  const headers = token => ({ Authorization: 'Bearer ' + token, 'Content-Type': 'application/json' });
  const request = (route, method, data, token = adminToken) => fetch(api + route, {
    method, headers: headers(token), ...(data === undefined ? {} : { body: JSON.stringify(data) })
  });
  const zone = (await (await fetch(api + '/shipping/zones')).json()).zonas[0];
  const product = await (await request('/products/3', 'GET')).json();
  const items = [{ productoId: 3, varianteId: product.variantes.find(v => v.activo && v.stock > 0).id, cantidad: 1 }];
  const quoteResponse = await request('/checkout/quote', 'POST', { zonaId: zone.id, items }, ownerToken);
  assert.equal(quoteResponse.status, 200);
  const quote = await quoteResponse.json();
  const form = new FormData();
  form.append('pedido', JSON.stringify({ nombreCompletoCliente: 'Cliente Reembolso', correoCliente: 'refund@example.invalid',
    telefonoCliente: '999999999', direccionCliente: 'Calle Ensayo', ciudadCliente: zone.ciudad, distritoCliente: zone.distrito,
    envioZonaId: zone.id, cotizacionId: quote.cotizacionId, totalCotizado: quote.total, metodoPago: 'transfer', tipoComprobante: 'Boleta', items }));
  form.append('archivo', new Blob([evidence], { type: 'image/png' }), 'pago.png');
  const created = await fetch(api + '/ecommerce/orders/with-evidence', {
    method: 'POST', headers: { Authorization: 'Bearer ' + ownerToken, 'Idempotency-Key': crypto.randomUUID() }, body: form
  });
  assert.equal(created.status, 200, 'Pedido adicional de reembolso');
  const order = await created.json();
  const prefix = '/admin/ecommerce-orders/' + order.id;
  assert.equal((await request(prefix + '/payments/verify', 'POST', { referencia: 'SMOKE-REFUND-COBRO', importe: order.total })).status, 204);
  assert.equal((await request(prefix + '/status', 'PUT', { estadoPedido: 'Cancelado' })).status, 200);
  await adminPage.reload();
  const row = adminPage.locator('tbody tr').filter({ hasText: order.numeroPedido });
  await row.getByRole('button', { name: 'Registrar reembolso' }).click();
  const dialog = adminPage.getByRole('dialog', { name: 'Registrar reembolso' });
  await dialog.getByLabel('Referencia de la operación').fill('SMOKE-REFUND-RETURN');
  await dialog.getByLabel(/Comprobante del reembolso/).setInputFiles({ name: 'reembolso.png', mimeType: 'image/png', buffer: evidence });
  const url = api + prefix + '/payments/refund-with-evidence';
  await adminPage.route(url, route => route.request().method() === 'POST'
    ? route.fulfill({ status: 503, headers: { 'Access-Control-Allow-Origin': new URL(adminPage.url()).origin,
      'Access-Control-Allow-Credentials': 'true' }, json: { message: 'Ensayo de almacenamiento indisponible' } }) : route.continue());
  assert.equal(await dialog.locator('form').evaluate(form => form.checkValidity()), true, 'Formulario válido antes del ensayo 503');
  const failed = adminPage.waitForResponse(response => response.url() === url && response.request().method() === 'POST', { timeout: 15000 });
  await dialog.getByRole('button', { name: 'Registrar reembolso', exact: true }).click();
  assert.equal((await failed).status(), 503);
  await dialog.getByRole('alert').waitFor();
  assert.equal(await dialog.getByRole('alert').textContent(), 'Ensayo de almacenamiento indisponible');
  assert.equal(await dialog.getByLabel('Referencia de la operación').inputValue(), 'SMOKE-REFUND-RETURN');
  await adminPage.unroute(url);
  const saved = adminPage.waitForResponse(response => response.url() === url && response.request().method() === 'POST');
  await dialog.getByRole('button', { name: 'Registrar reembolso', exact: true }).click();
  assert.equal((await saved).status(), 204);
  await row.getByText('Reembolsado', { exact: true }).waitFor();
  assert.equal((await request(prefix + '/payments/refund/evidence', 'GET')).status, 200);
  assert.equal((await fetch(api + prefix + '/payments/refund/evidence')).status, 401);
  assert.equal((await request(prefix + '/payments/refund/evidence', 'GET', undefined, ownerToken)).status, 403);
  const repeat = new FormData(); repeat.append('referencia', 'SMOKE-REFUND-RETURN'); repeat.append('importe', String(order.total));
  repeat.append('archivo', new Blob([evidence], { type: 'image/png' }), 'reembolso.png');
  assert.equal((await fetch(url, { method: 'POST', headers: { Authorization: 'Bearer ' + adminToken }, body: repeat })).status, 409);
  console.log('Chrome/MySQL: cancelación pagada, reembolso con evidencia, recuperación tras 503, descarga privada y rechazo de duplicado.');
};
