// Inspect network transport in tests; application code exposes no session through storage or window.
exports.tokenFromPage = async (page, api, route) => {
  const request = page.waitForRequest(r => r.url().startsWith(api + '/') && !!r.headers().authorization, { timeout: 15000 });
  await page.reload();
  return (await request).headers().authorization.replace(/^Bearer /, '');
};
exports.refreshFromPage = async (page, customer) => {
  const name = customer ? 'ns-dev-customer' : 'ns-dev-staff';
  const value = (await page.context().cookies()).find(cookie => cookie.name === name)?.value;
  return value ? decodeURIComponent(value) : undefined;
};

// The combined suite legitimately exceeds the production login budget. Wait for it;
// do not weaken the limiter or inject a session into browser storage.
exports.loginUi = async (page, url) => {
  for (let attempt = 0; attempt < 2; attempt++) {
    const waiting = page.waitForResponse(r => r.url() === url && r.request().method() === 'POST');
    await page.locator('button[type=submit]').click();
    const response = await waiting;
    if (response.status() !== 429) {
      if (response.status() !== 200) throw new Error('Login de ensayo: HTTP ' + response.status() + ' ' + await response.text());
      return;
    }
    const seconds = Number(response.headers()['retry-after'] || 60);
    console.log('Ensayo: esperando el límite real de login, sin cambiar su configuración.');
    await page.waitForTimeout((seconds + 1) * 1000);
  }
  throw new Error('El presupuesto de login no se recuperó.');
};
