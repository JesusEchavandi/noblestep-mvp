const { tokenFromPage } = require('./session-test-helpers.cjs');
const { createServer } = require('node:http');
const { readFile, stat, mkdir } = require('node:fs/promises');
const path = require('node:path');
const { chromium } = require(process.env.NOBLESTEP_PLAYWRIGHT || 'playwright');

const api = process.env.NOBLESTEP_SMOKE_API;
const inbox = [];
const evidence = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAAC0lEQVR4nGP4DwQACfsD/fteaysAAAAASUVORK5CYII=', 'base64');
const types = { '.html': 'text/html', '.css': 'text/css', '.js': 'text/javascript', '.svg': 'image/svg+xml', '.png': 'image/png', '.jpg': 'image/jpeg', '.woff2': 'font/woff2' };

async function reviewPage(page, name) {
  if (process.env.NOBLESTEP_SMOKE_A11Y !== '1') return;
  const directory = path.resolve(__dirname, '../.angular/review');
  await mkdir(directory, { recursive: true });
  await page.evaluate(() => document.fonts.ready);
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.screenshot({ path: path.join(directory, name + '.png'), fullPage: false });
  await page.addScriptTag({ path: require.resolve('axe-core/axe.min.js') });
  const violations = await page.evaluate(async () => {
    const report = await axe.run(document, { runOnly: { type: 'tag', values: ['wcag2a','wcag2aa','wcag21a','wcag21aa'] } });
    return report.violations.filter(item => ['serious','critical'].includes(item.impact)).map(item => ({ id: item.id, nodes: item.nodes.map(node => node.target) }));
  });
  if (violations.length) throw new Error(name + ': accesibilidad ' + JSON.stringify(violations));
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth + 1);
  if (overflow) throw new Error(name + ': la página tiene desbordamiento horizontal.');
  console.log('Accesibilidad y ancho verificados: ' + name);
}

async function serve(root, req, res) {
  const pathname = new URL(req.url, 'http://localhost').pathname;
  if (pathname === '/correo-de-ensayo' && req.method === 'POST') {
    if (req.headers.authorization !== 'Bearer noblestep-smoke-local') return res.writeHead(401).end();
    const chunks = [];
    for await (const chunk of req) chunks.push(chunk);
    inbox.push(JSON.parse(Buffer.concat(chunks).toString('utf8')));
    return res.writeHead(200, { 'Content-Type': 'application/json' }).end('{"id":"local"}');
  }
  const requested = path.resolve(root, '.' + pathname);
  if (requested !== root && !requested.startsWith(root + path.sep)) {
    res.writeHead(404).end();
    return;
  }
  const metadata = await stat(requested).catch(() => null);
  const file = metadata?.isFile() ? requested : path.join(root, 'index.html');
  const extension = path.extname(file);
  const bytes = await readFile(file);
  res.setHeader('Content-Type', types[extension] || 'application/octet-stream');
  res.end(extension === '.js' ? bytes.toString('utf8')
    .replaceAll('http://localhost:5000/api', api).replaceAll('http://127.0.0.1:5000/api', api) : bytes);
}

async function openApp(browser, build, viewport) {
  const root = path.resolve(__dirname, `../.angular/smoke/${build}/browser`);
  const server = createServer((req, res) => serve(root, req, res).catch(() => res.writeHead(500).end()));
  const port = build === 'ecommerce' ? Number(process.env.NOBLESTEP_SMOKE_SHOP_PORT ?? 0) : 0;
  await new Promise((resolve, reject) => {
    server.once('error', reject);
    server.listen(port, '127.0.0.1', resolve);
  });
  const origin = 'http://127.0.0.1:' + server.address().port;
  try {
    const page = await browser.newPage({ viewport });
    await page.route('**/*', route => {
      const target = new URL(route.request().url()).origin;
      return target === origin || target === new URL(api).origin ? route.continue() : route.abort();
    });
    return { page, origin, server };
  } catch (error) {
    server.close();
    throw error;
  }
}

async function submit(page, route, method, action, expected = 200) {
  const [response] = await Promise.all([
    page.waitForResponse(result => result.url() === api + route && result.request().method() === method,
      { timeout: 15000 }),
    action()
  ]);
  if (response.status() !== expected)
    throw new Error(`${method} ${route}: HTTP ${response.status()} (${await response.text()})`);
  return response;
}

async function completeContact(page, method, authenticated) {
  await page.getByRole('button', { name: '1. Contacto', exact: true }).click();
  await page.getByPlaceholder('Juan P\u00e9rez Garc\u00eda').fill('Cliente Navegador');
  await page.locator('.form-card').filter({ has: page.getByRole('heading', { name: 'Informaci\u00f3n de contacto' }) })
    .getByPlaceholder('987654321').fill('999999999');
  await page.getByPlaceholder('correo@ejemplo.com').fill(method + '@example.invalid');
  if (!authenticated && await page.getByRole('button', { name: 'Enviar c\u00f3digo al correo' }).isVisible())
    await verifyGuestAddress(page, method + '@example.invalid');
  await page.getByRole('button', { name: 'Continuar', exact: true }).click();
}

async function completeDelivery(page) {
  await page.getByPlaceholder('Av. Principal 123, Dpto 4B').fill('Calle Prueba 123');
  await submit(page, '/checkout/quote', 'POST', () => page.locator('#zonaEnvio').selectOption({ index: 1 }));
}

async function confirmOrder(page, method = 'cash', authenticated = false) {
  await completeContact(page, method, authenticated);
  await page.getByPlaceholder('Av. Principal 123, Dpto 4B').fill('Calle Prueba 123');
  if (!await page.locator('#zonaEnvio').inputValue() || (await page.locator('#zonaEnvio').inputValue()).startsWith('0:')) {
    await completeDelivery(page);
  } else await submit(page, '/checkout/quote', 'POST', () => page.getByRole('button', { name: 'Actualizar cotizaci\u00f3n' }).click());
  await page.getByRole('button', { name: 'Continuar', exact: true }).click();
  const names = { cash: 'Efectivo contraentrega', yape: 'Yape', transfer: 'Transferencia' };
  await reviewPage(page, 'checkout-revision-' + method);
  await page.getByRole('button', { name: names[method], exact: true }).click();
  await page.locator('.checkout-form-col input[type=checkbox]').check();
  await reviewPage(page, 'checkout-pago-' + method);
  const confirm = () => page.locator('.btn-confirm').click();
  let route = '/ecommerce/orders';
  if (method !== 'cash') {
    route += '/with-evidence';
    if (method === 'yape') await page.locator('.payment-detail').getByPlaceholder('987654321').fill('999999999');
    else {
      await page.getByPlaceholder('BCP, BBVA, Interbank...').fill('Banco de ensayo');
      await page.getByPlaceholder('123456789').fill('123456789');
    }
    const file = page.locator('.payment-detail input[type=file]');
    if (method === 'yape') {
      await file.setInputFiles({ name: 'invalido.png', mimeType: 'image/png', buffer: Buffer.from('archivo de ensayo') });
      await submit(page, route, 'POST', confirm, 400);
    }
    await file.setInputFiles({ name: 'pago.png', mimeType: 'image/png', buffer: evidence });
  }
  const response = await submit(page, route, 'POST', confirm);
  const order = await response.json();
  if (order.total !== 59 || order.estadoPago !== (method === 'cash' ? 'Pendiente' : 'EnRevision')) throw new Error('Total o estado de pago inesperado.');
  if (authenticated) await page.waitForURL(url => url.pathname === '/account');
  else await page.waitForURL(url => url.pathname === '/track-order' && url.searchParams.get('pedido') === order.numeroPedido);
  return order;
}

async function verifyGuestAddress(page, email) {
  if (!(await page.locator('.btn-confirm').isDisabled())) throw new Error('El checkout debe pedir la verificación primero.');
  const base = '/checkout/guest-verification';
  await submit(page, base + '/request', 'POST',
    () => page.getByRole('button', { name: 'Enviar código al correo' }).click(), 202);
  const mensaje = inbox.findLast(m => m.to.includes(email) && m.subject === 'Verifica tu correo para comprar en NobleStep');
  const codigo = mensaje?.html.match(/<strong>([0-9]{6})<\/strong>/)?.[1];
  if (!codigo) throw new Error('No llegó el código de compra al buzón local.');
  await page.getByLabel('Código de verificación').fill(codigo);
  await submit(page, base + '/confirm', 'POST', () => page.getByRole('button', { name: 'Verificar código' }).click());
  await page.getByText('Correo verificado. Ya puedes confirmar el pedido.').waitFor();
}

async function loginAdmin({ page, origin }) {
  await page.goto(origin + '/login');
  await page.locator('input[type=text]').fill('admin');
  await page.locator('input[type=password]').fill('admin123');
  await submit(page, '/auth/login', 'POST', () => page.locator('button[type=submit]').click());
  await page.waitForURL('**/dashboard');
  await page.goto(origin + '/ecommerce-orders');
  await page.locator('tbody tr').first().waitFor();
  await reviewPage(page, 'pedidos-administracion');
}

async function deliverOrder({ page, origin }, order) {
  await loginAdmin({ page, origin });
  const row = page.locator('tbody tr').filter({ hasText: order.numeroPedido });
  const status = row.locator('select.status-select');
  const route = '/admin/ecommerce-orders/' + order.id;
  const scheduled = new Date(Date.now() + 19 * 3600000).toISOString().slice(0, 16);
  await status.selectOption('Confirmado');
  await page.getByLabel('Despacho programado (hora de Lima)').fill(scheduled);
  await submit(page, route + '/status', 'PUT', () => page.getByRole('button', { name: 'Confirmar cambio', exact: true }).click());
  await status.selectOption('EnPreparacion');
  await submit(page, route + '/status', 'PUT', () => page.getByRole('button', { name: 'Confirmar cambio', exact: true }).click());
  await status.selectOption('Enviado');
  await submit(page, route + '/status', 'PUT', () => page.getByRole('button', { name: 'Confirmar cambio', exact: true }).click());
  await row.getByRole('button', { name: 'Registrar cobro' }).click();
  await page.getByLabel('Referencia de la operaci\u00f3n').fill('SMOKE-CHROME-COD');
  await submit(page, route + '/payments/verify', 'POST', () => page.getByRole('dialog').getByRole('button', { name: 'Registrar cobro', exact: true }).click(), 204);
  await row.getByText('Pagado', { exact: true }).waitFor();
  if (await status.inputValue() !== 'Entregado') throw new Error('El cobro no confirm\u00f3 la entrega.');
  console.log('Chrome: compra m\u00f3vil contraentrega y formularios administrativos confirmados.');
}

async function verifyPrepayment(page, order, reference, expectedEvidence = evidence) {
  const row = page.locator('tbody tr').filter({ hasText: order.numeroPedido });
  await row.getByText('EnRevision', { exact: true }).waitFor();
  const evidencePath = `/ecommerce/orders/${order.id}/payment-evidence/`;
  const [download] = await Promise.all([
    page.waitForResponse(response => response.url().startsWith(api + evidencePath) && response.ok(), { timeout: 15000 }),
    row.getByRole('button', { name: 'Descargar comprobante' }).click()
  ]);
  const actualEvidence = await download.body();
  const pixelsEqual = await page.evaluate(async ({ actual, expected }) => {
    async function decode(bytes) {
      const bitmap = await createImageBitmap(new Blob([new Uint8Array(bytes)], { type: 'image/png' }));
      const canvas = document.createElement('canvas'); canvas.width = bitmap.width; canvas.height = bitmap.height;
      const context = canvas.getContext('2d'); context.drawImage(bitmap,0,0);
      const result = [bitmap.width, bitmap.height, ...context.getImageData(0,0,bitmap.width,bitmap.height).data];
      bitmap.close(); return JSON.stringify(result);
    }
    return await decode(actual) === await decode(expected);
  }, { actual: [...actualEvidence], expected: [...expectedEvidence] });
  if (!pixelsEqual || !download.headers()['cache-control']?.includes('no-store'))
    throw new Error('La evidencia descargada perdió píxeles o admite caché.');
  const unauthorized = await fetch(download.url());
  if (unauthorized.status !== 401) throw new Error('La evidencia debe exigir autenticación.');
  await row.getByRole('button', { name: 'Registrar cobro' }).click();
  await page.getByLabel('Referencia de la operaci\u00f3n').fill(reference);
  await page.getByLabel('Importe comprobado en soles').fill('1');
  await submit(page, '/admin/ecommerce-orders/' + order.id + '/payments/verify', 'POST',
    () => page.getByRole('dialog').getByRole('button', { name: 'Registrar cobro', exact: true }).click(), 409);
  await page.getByRole('alert').getByText('El importe debe coincidir con el total del pedido.').waitFor();
  if (await page.getByLabel('Referencia de la operación').inputValue() !== reference)
    throw new Error('El formulario perdió los datos tras un error.');
  for (let i = 0; i < 10; i++) {
    await page.keyboard.press('Tab');
    if (!await page.evaluate(() => !!document.activeElement?.closest('dialog')))
      throw new Error('El foco salió del diálogo de cobro.');
  }
  await reviewPage(page, 'dialogo-cobro');
  await page.getByLabel('Importe comprobado en soles').fill(String(order.total));
  await submit(page, '/admin/ecommerce-orders/' + order.id + '/payments/verify', 'POST',
    () => page.getByRole('dialog').getByRole('button', { name: 'Registrar cobro', exact: true }).click(), 204);
  await row.getByText('Pagado', { exact: true }).waitFor();
}

async function registerCustomer(page, shop) {
  await page.goto(`${shop}/login?returnUrl=%2Faccount`);
  await page.getByText('Regístrate gratis', { exact: true }).click();
  await page.locator('#fullName').fill('Cliente Navegador');
  await page.locator('#email').fill('transfer@example.invalid');
  await page.locator('#phone').fill('999999999');
  await page.locator('#password').fill('EnsayoLocal2026');
  await page.locator('#confirmPassword').fill('EnsayoLocal2026');
  await submit(page, '/ecommerce/auth/register', 'POST', () => page.getByRole('button', { name: 'Crear cuenta' }).click());
  await page.waitForURL('**/account');
}

async function rejectEvidence(admin, order, reason) {
  const row = admin.locator('tbody tr').filter({ hasText: order.numeroPedido });
  await row.getByText('EnRevision', { exact: true }).waitFor();
  await row.getByRole('button', { name: 'Rechazar comprobante' }).click();
  await admin.getByLabel('Motivo para el cliente').fill(reason);
  await submit(admin, `/admin/ecommerce-orders/${order.id}/payments/reject`, 'POST',
    () => admin.getByRole('button', { name: 'Registrar rechazo' }).click(), 204);
  await row.getByText('Rechazado', { exact: true }).waitFor();
}

async function resubmitEvidence(customer, card, order, reason) {
  await card.getByText(`Motivo del rechazo: ${reason}`).waitFor();
  const data = await customer.evaluate(() => {
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = 2;
    return canvas.toDataURL('image/png').split(',')[1];
  });
  const newEvidence = Buffer.from(data, 'base64');
  const route = `/ecommerce/orders/${order.id}/payment-evidence`;
  await card.getByLabel('Nuevo comprobante', { exact: true })
    .setInputFiles({ name: 'nuevo.png', mimeType: 'image/png', buffer: newEvidence });
  await submit(customer, route, 'POST', () => card.getByRole('button', { name: 'Enviar comprobante' }).click());
  await card.getByText(/^Estado (de|del) pago: En revisión$/).waitFor();
  return newEvidence;
}

async function checkEvidenceOwnership(page, otherOrder) {
  const token = await tokenFromPage(page, api, '/ecommerce/auth/profile');
  if (!token) throw new Error('La compra por transferencia debe conservar la sesión del cliente.');
  const url = `${api}/ecommerce/orders/${otherOrder.id}/payment-evidence`;
  const headers = { Authorization: `Bearer ${token}` };
  const body = new FormData();
  body.append('archivo', new Blob([evidence], { type: 'image/png' }), 'comprobante.png');
  const results = await Promise.all([fetch(url, { headers }), fetch(url, { method: 'POST', headers, body })]);
  if (results.some(result => result.status !== 404))
    throw new Error('Una sesión ajena no debe poder leer ni adjuntar comprobantes.');
}

async function trackGuest(page, shop, order, status) {
  await page.goto(`${shop}/track-order?pedido=${encodeURIComponent(order.numeroPedido)}`);
  await page.getByLabel('Correo usado en la compra').fill('yape@example.invalid');
  await submit(page, '/ecommerce/guest-orders/request', 'POST',
    () => page.getByRole('button', { name: 'Solicitar enlace' }).click(), 202);
  const email = inbox.findLast(message => message.to.includes('yape@example.invalid') && message.subject === 'Consulta tu pedido en NobleStep');
  const link = email?.html.match(/href='([^']+)'/)?.[1];
  if (!link?.startsWith(`${shop}/track-order#`) || !/#[A-F0-9]{64}$/.test(link))
    throw new Error('No se recibió un enlace de seguimiento para la tienda local.');
  await page.goto('about:blank');
  const redeemed = await submit(page, '/ecommerce/guest-orders/redeem', 'POST', () => page.goto(link));
  const result = await redeemed.json();
  if (result.numeroPedido !== order.numeroPedido || result.estadoPago !== status ||
      'correoCliente' in result || 'direccionCliente' in result || new URL(page.url()).hash)
    throw new Error('El seguimiento debe mostrar solo el resumen y retirar el token de la URL.');
  await page.getByText(`Estado del pago: ${status}`).waitFor();
  return { link, result };
}

async function checkSingleUse(page, link) {
  await page.goto('about:blank');
  await submit(page, '/ecommerce/guest-orders/redeem', 'POST', () => page.goto(link), 404);
  await page.getByRole('status').getByText('El enlace ya no está disponible. Solicita otro.').waitFor();
  console.log('Chrome: enlace de seguimiento recibido por el buzón local, canjeado y rechazado al reutilizarlo.');
}

async function checkGuestScope(order, otherOrder, acceso) {
  const headers = { 'X-NobleStep-Guest-Order': acceso };
  const evidenceUrl = id => `${api}/ecommerce/orders/${id}/payment-evidence`;
  const body = new FormData();
  body.append('archivo', new Blob([evidence], { type: 'image/png' }), 'comprobante.png');
  const responses = await Promise.all([
    fetch(evidenceUrl(otherOrder.id), { headers }),
    fetch(evidenceUrl(otherOrder.id), { method: 'POST', headers, body }),
    fetch(`${api}/admin/ecommerce-orders`, { headers }),
    fetch(`${api}/ecommerce/orders/${order.id}/receipt`, { headers }),
    fetch(evidenceUrl(order.id), { headers: { 'X-NobleStep-Guest-Order': '!invalid!' } }),
    fetch(`${api}/ecommerce/guest-orders/${otherOrder.id}/status`, { headers }),
    fetch(`${api}/ecommerce/guest-orders/${order.id}/status`)
  ]);
  const statuses = responses.map(result => result.status).join(',');
  if (statuses !== '404,404,401,401,401,404,401') throw new Error(`Respuestas de autorización inesperadas: ${statuses}`);
}

async function verifyDesign(page, shop) {
  if (process.env.NOBLESTEP_SMOKE_A11Y !== '1') return;
  const initial = page.viewportSize();
  for (const width of [1440, 390, 320]) {
    await page.setViewportSize({ width, height: 900 });
    await page.goto(shop);
    await page.locator('.home-grid a').first().waitFor();
    await reviewPage(page, 'inicio-' + width);
    await page.goto(shop + '/catalog?sort=precio-asc');
    await page.locator('.product-card').first().waitFor();
    await reviewPage(page, 'catalogo-' + width);
    if (width === 390) {
      await page.getByRole('button', { name: 'Filtrar productos' }).click();
      await page.getByLabel('Marca', { exact: true }).selectOption({ index: 1 });
      await page.getByRole('button', { name: 'Aplicar filtros' }).click();
      await page.waitForURL(url => url.searchParams.has('brand'));
      await page.locator('.product-card').first().waitFor();
      const expected = page.url();
      await page.locator('.product-card').first().click();
      await page.locator('.btn-add-cart').waitFor();
      await page.getByRole('button', { name: 'Volver a la colección' }).click();
      await page.waitForURL(expected);
      await page.locator('.product-card').first().waitFor();
      const selected = new URL(expected).searchParams.get('brand');
      if (await page.getByLabel('Marca', { exact: true }).inputValue() !== selected)
        throw new Error('El catálogo perdió los filtros al regresar.');
    }
  }
  await page.setViewportSize(initial);
  console.log('Chrome: inicio y catálogo en 320, 390 y 1440 px; filtros conservados al regresar.');
}

async function prepareCheckout(page, shop) {
  await page.goto(shop + '/product/2');
  await page.locator('.btn-add-cart').waitFor({ timeout: 12000 });
  await reviewPage(page, 'producto');
  const talla = page.locator('.size-chip:enabled').first();
  if (await talla.count()) await talla.click();
  await page.locator('.btn-add-cart').click();
  await page.locator('a.cart-btn').click();
  await page.locator('.btn-checkout').click();
  await page.waitForURL('**/checkout');
  await reviewPage(page, 'checkout-contacto');
  const recuperacion = page.waitForResponse(response =>
    response.url() === api + '/shop/products/2' && response.ok(), { timeout: 12000 });
  await page.reload();
  const producto = await (await recuperacion).json();
  await page.locator('.summary-card').getByText(producto.nombre, { exact: true }).first()
    .waitFor({ timeout: 12000 });
  console.log('Chrome: recarga del checkout en el paso de contacto con carrito recuperado.');
}

async function verifySynchronization(page) {
  const login = await fetch(api + '/auth/login', { method: 'POST',
    headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ nombreUsuario: 'admin', contrasena: 'admin123' }) });
  if (!login.ok) throw new Error('No se pudo preparar la sincronización administrativa.');
  const { token } = await login.json();
  const headers = { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' };
  const original = await (await fetch(api + '/products/2', { headers })).json();
  async function update(changes) {
    const response = await fetch(api + '/products/2', { method: 'PUT', headers,
      body: JSON.stringify({ ...original, ...changes }) });
    if (!response.ok) throw new Error('Falló la actualización administrativa de sincronización.');
  }
  async function featured() {
    const response = await fetch(api + '/shop/products/featured?limit=50');
    if (!response.ok || !response.headers.get('cache-control')?.includes('no-store'))
      throw new Error('Los destacados deben devolver información actual sin caché.');
    return response.json();
  }
  try {
    await featured();
    await update({ precio: 62, precioVenta: 0 });
    const updated = (await featured()).find(item => item.id === 2);
    if (updated?.precioVenta !== 62) throw new Error('Los destacados conservaron el precio anterior.');
    for (const url of ['/shop/products/2', '/shop/products?search=Adidas&pageSize=100']) {
      const response = await fetch(api + url);
      const data = await response.json();
      const product = Array.isArray(data.items) ? data.items.find(item => item.id === 2) : data;
      if (product?.codigo !== original.codigo || !product.codigo || product.codigo === product.marca)
        throw new Error('La tienda y administración deben devolver el mismo código de producto.');
    }
    if (updated.codigo !== original.codigo) throw new Error('Código incorrecto en destacados.');
    const quote = page.waitForResponse(async response => response.url() === api + '/checkout/quote' &&
      response.ok() && (await response.json()).total === 71, { timeout: 25000 });
    await page.evaluate(() => window.dispatchEvent(new Event('focus')));
    await quote;
    await page.waitForFunction(() => document.querySelector('.summary-total')?.textContent.includes('71.00'));
    const line = await page.locator('.si-price').first().innerText();
    const subtotal = await page.locator('.summary-row').first().innerText();
    if (!line.includes('62.00') || !subtotal.includes('62.00'))
      throw new Error('Las líneas, subtotal y total del checkout no coinciden.');
    await update({ precio: 62, precioVenta: 40 });
    for (const [range, expected] of [['minPrice=40&maxPrice=40', true], ['minPrice=41', false], ['maxPrice=0', false]]) {
      const response = await fetch(`${api}/shop/products?search=Adidas&pageSize=100&${range}`);
      if (!response.ok) throw new Error('Falló el filtro de precios.');
      const data = await response.json();
      if (data.items.some(item => item.id === 2) !== expected) throw new Error('El filtro no usa el precio de oferta.');
    }
    await update({ precio: 62, precioVenta: 0, stock: 0 });
    if ((await featured()).some(item => item.id === 2)) throw new Error('Los destacados conservaron un producto agotado.');
    const conflict = page.waitForResponse(response => response.url() === api + '/checkout/quote' && response.status() === 409);
    await page.evaluate(() => window.dispatchEvent(new Event('focus')));
    await conflict;
    await page.getByText('Por cotizar', { exact: true }).waitFor();
    if (!(await page.locator('.btn-confirm').isDisabled())) throw new Error('Se permitió confirmar un producto agotado.');
  } finally {
    await update({});
    const restored = page.waitForResponse(response => response.url() === api + '/checkout/quote' && response.ok());
    await page.evaluate(() => window.dispatchEvent(new Event('focus')));
    await restored;
  }
  console.log('Chrome/MySQL: cambios administrativos de precio y stock reflejados en destacados y checkout abierto.');
}

async function run() {
  if (!api) throw new Error('Falta NOBLESTEP_SMOKE_API.');
  const complete = process.env.NOBLESTEP_SMOKE_CONTRAENTREGA === '1';
  const prepay = process.env.NOBLESTEP_SMOKE_PREPAGO === '1';
  const servers = [];
  let browser;
  try {
    browser = await chromium.launch({ channel: 'chrome', headless: true });
    const { page, origin: shop, server } = await openApp(browser, 'ecommerce',
      complete || prepay ? { width: 390, height: 844 } : { width: 1280, height: 720 });
    servers.push(server);
    if (process.env.NOBLESTEP_REFUND_ONLY === '1') {
      await registerCustomer(page, shop);
      const ownerToken = await tokenFromPage(page, api, '/ecommerce/auth/profile');
      const admin = await openApp(browser, 'admin', { width: 1440, height: 900 });
      servers.push(admin.server);
      await loginAdmin(admin);
      await require('./refund-flow.cjs').verificar({ adminPage: admin.page, api, ownerToken, evidence });
      return;
    }
    await verifyDesign(page, shop);
    await prepareCheckout(page, shop);
    await completeContact(page, prepay ? 'yape' : 'cash', false);
    await completeDelivery(page);
    await verifySynchronization(page);
    if (complete) {
      const order = await confirmOrder(page);
      const admin = await openApp(browser, 'admin', { width: 1440, height: 900 });
      servers.push(admin.server);
      await deliverOrder(admin, order);
    }
    if (prepay) {
      const yape = await confirmOrder(page, 'yape');
      await registerCustomer(page, shop);
      await prepareCheckout(page, shop);
      const transfer = await confirmOrder(page, 'transfer', true);
      await checkEvidenceOwnership(page, yape);
      const admin = await openApp(browser, 'admin', { width: 1440, height: 900 });
      servers.push(admin.server);
      await loginAdmin(admin);
      const reason = 'La referencia debe verse completa';
      await rejectEvidence(admin.page, transfer, reason);
      await page.evaluate(() => window.dispatchEvent(new Event('focus')));
      const card = page.locator('.order-card').filter({ hasText: transfer.numeroPedido });
      const newEvidence = await resubmitEvidence(page, card, transfer, reason);
      await admin.page.evaluate(() => window.dispatchEvent(new Event('focus')));
      await verifyPrepayment(admin.page, transfer, 'SMOKE-TRANSFER', newEvidence);
      await page.evaluate(() => window.dispatchEvent(new Event('focus')));
      await card.getByText('Estado de pago: Pagado', { exact: true }).waitFor({ timeout: 25000 });
      await rejectEvidence(admin.page, yape, reason);
      const guest = await trackGuest(page, shop, yape, 'Rechazado');
      await checkGuestScope(yape, transfer, guest.result.acceso);
      const tracking = page.getByRole('main', { name: 'Consultar pedido como invitado' });
      const guestEvidence = await resubmitEvidence(page, tracking, yape, reason);
      await admin.page.evaluate(() => window.dispatchEvent(new Event('focus')));
      await verifyPrepayment(admin.page, yape, 'SMOKE-YAPE', guestEvidence);
      await page.getByRole('button', { name: 'Actualizar estado', exact: true }).click();
      await page.getByText('Estado del pago: Pagado', { exact: true }).waitFor({ timeout: 25000 });
      console.log('Chrome: Yape de invitado y transferencia autenticada verificados tras rechazo y reenvío.');
      await checkSingleUse(page, guest.link);
      await trackGuest(page, shop, yape, 'Pagado');
      if (process.env.NOBLESTEP_SMOKE_ESTADOS === '1') {
        await page.goto(shop + '/account');
        const ownerToken = await tokenFromPage(page, api, '/ecommerce/auth/profile');
        await require('./browser-session.cjs').verificar({ browser, shop, adminPage: admin.page, api });
        await require('./security-states.cjs').verificar({ browser, shop, adminPage: admin.page, api, inbox, order: transfer, ownerToken });
        await require('./refund-flow.cjs').verificar({ adminPage: admin.page, api, ownerToken, evidence });
      }
    }
  } finally {
    if (browser) await browser.close();
    await Promise.all(servers.map(server => new Promise(resolve => server.close(resolve))));
  }
}

run().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
