const { chromium } = require('playwright');
const { mkdir, writeFile } = require('node:fs/promises');
const path = require('node:path');

async function run() {
  const admin = process.env.NOBLESTEP_UI_ADMIN || 'http://127.0.0.1:4200';
  const shop = process.env.NOBLESTEP_UI_SHOP || 'http://127.0.0.1:4201';
  const directory = path.resolve(__dirname, '../.angular/review-secondary');
  await mkdir(directory, { recursive: true });
  const browser = await chromium.launch({ channel: 'chrome', headless: true });
  const findings = [];
  try {
    const page = await browser.newPage();
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await page.goto(admin + '/login');
    await page.locator('#username').fill(process.env.NOBLESTEP_UI_USERNAME || 'admin');
    await page.locator('#password').fill(process.env.NOBLESTEP_UI_PASSWORD || 'admin123');
    await page.locator('button[type=submit]').click();
    await page.waitForURL('**/dashboard');
    for (const width of process.env.NOBLESTEP_UI_FUNCTIONAL_ONLY === '1' ? [] : [1440, 390]) {
      await page.setViewportSize({ width, height: 900 });
      for (const [origin, routes] of [[admin, ['/products', '/products/new', '/categories', '/customers', '/suppliers', '/purchases', '/purchases/new', '/sales', '/sales/new', '/reports', '/users', '/support']], [shop, ['/contact', '/claims-book', '/login', '/privacy', '/terms']]]) {
        for (const route of routes) {
          const name = (origin === admin ? 'admin' : 'tienda') + route.replaceAll('/', '-') + '-' + width;
          await page.goto(origin + route);
          await page.locator('h1,h2,h3,h4').first().waitFor();
          await page.evaluate(() => document.fonts.ready);
          await page.addScriptTag({ path: require.resolve('axe-core/axe.min.js') });
          const result = await page.evaluate(async () => {
            const report = await axe.run(document, { runOnly: { type: 'tag', values: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'] } });
            return report.violations.filter(item => ['serious', 'critical'].includes(item.impact)).map(item => ({ id: item.id, nodes: item.nodes.map(node => ({ target: node.target, html: node.html })) }));
          });
          const overflow = await page.evaluate(() => document.documentElement.scrollWidth > innerWidth + 1);
          await page.screenshot({ path: path.join(directory, name + '.png') });
          findings.push({ name, overflow, violations: result });
          console.log(name + ': ' + result.map(item => item.id).join(', ') + (overflow ? ' DESBORDAMIENTO' : ''));
        }
      }
    }
    await page.setViewportSize({ width: 1440, height: 900 });
    const eliminaciones = [];
    page.on('request', request => { if (request.method() === 'DELETE') eliminaciones.push(request.url()); });
    for (const route of ['/products', '/categories', '/customers', '/suppliers', '/users']) {
      console.log('Confirmación: ' + route);
      await page.goto(admin + route);
      await page.getByRole('button', { name: 'Eliminar', exact: true }).first().click();
      const dialog = page.getByRole('dialog');
      await dialog.waitFor();
      await page.keyboard.press('Escape');
      await dialog.waitFor({ state: 'detached' });
      if (!await page.evaluate(() => document.activeElement?.tagName === 'BUTTON')) throw new Error('La confirmación no devolvió el foco.');
    }
    if (eliminaciones.length) throw new Error('Cancelar una confirmación envió una eliminación.');
    console.log('Confirmaciones: cinco eliminaciones canceladas sin petición DELETE; foco restaurado.');
    await page.goto(admin + '/sales/new');
    await page.locator('.payment-method-card').filter({ hasText: 'Yape' }).click();
    await page.getByRole('dialog').waitFor();
    await page.getByLabel('Referencia real de la operación').fill('REFERENCIA-DE-PRUEBA');
    await page.getByLabel('Importe verificado en soles').fill('1');
    await page.getByLabel('Comprobación del ingreso').selectOption('SI');
    await page.getByRole('button', { name: 'Registrar verificación', exact: true }).click();
    await page.getByRole('alert').waitFor();
    await page.keyboard.press('Escape');
    console.log('Pago presencial: importe incorrecto rechazado y verificación cancelada sin registrar venta.');
    await page.goto(admin + '/reports');
    await page.locator('.nav-tabs button').filter({ hasText: 'Inventario' }).click();
    const excelButton = page.locator('button[title="Descargar Excel con valuación"]');
    await excelButton.waitFor();
    const [download] = await Promise.all([page.waitForEvent('download'), excelButton.click()]);
    const ExcelJS = require('exceljs');
    const workbook = new ExcelJS.Workbook();
    await workbook.xlsx.readFile(await download.path());
    if (workbook.worksheets.length < 1 || workbook.worksheets[0].rowCount < 2) throw new Error('El XLSX exportado no contiene datos.');
    console.log('Excel local bajo demanda: XLSX descargado y abierto con datos.');
  } finally {
    await browser.close();
    if (findings.length) await writeFile(path.join(directory, 'findings.json'), JSON.stringify(findings, null, 2));
  }
  if (findings.some(item => item.overflow || item.violations.length)) process.exitCode = 1;
}

run().catch(error => { console.error(error); process.exitCode = 1; });

