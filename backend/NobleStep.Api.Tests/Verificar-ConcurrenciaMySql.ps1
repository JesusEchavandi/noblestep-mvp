param([int]$PuertoApi = 15081, [switch]$RecargaCheckout, [switch]$CompraContraentrega,
    [switch]$RespaldoCifrado, [switch]$PagosAdelantados)

$ErrorActionPreference = 'Stop'
if ($CompraContraentrega -and $PagosAdelantados) { throw 'Ejecuta los recorridos de cobro en ensayos separados.' }
$raiz = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$apiDir = if ($env:NOBLESTEP_TEST_API_DIR) { (Resolve-Path $env:NOBLESTEP_TEST_API_DIR).Path } else { Join-Path $raiz 'backend/bin/Debug/net10.0' }
$nombre = 'noblestep-stock-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
$clave = [guid]::NewGuid().ToString('N')
$api = $null

docker run --rm -d --name $nombre -p '127.0.0.1::3306' -e "MYSQL_ROOT_PASSWORD=$clave" -e MYSQL_ROOT_HOST=% -e MYSQL_DATABASE=noblestep_db mysql:8.4 | Out-Null
if ($LASTEXITCODE) { throw 'No se pudo iniciar MySQL en Docker' }

try {
    $listo = $false
    for ($intento = 0; $intento -lt 40; $intento++) {
        docker exec $nombre mysqladmin ping --protocol=tcp -h 127.0.0.1 --silent 2>$null | Out-Null
        if (!$LASTEXITCODE) { $listo = $true; break }
        Start-Sleep 1
    }
    if (!$listo) { throw 'MySQL no inició' }

    docker exec $nombre mkdir -p /tmp/noblestep
    if ($LASTEXITCODE) { throw 'No se pudo preparar el directorio de instalación' }
    foreach ($entrada in @('instalar.sh', 'esquema.sql', 'migrations', 'desarrollo')) {
        docker cp (Join-Path $raiz "database/$entrada") "${nombre}:/tmp/noblestep/"
        if ($LASTEXITCODE) { throw "No se pudo copiar $entrada" }
    }
    docker exec -e "MYSQL_PWD=$clave" $nombre bash /tmp/noblestep/instalar.sh noblestep_db --user=root
    if ($LASTEXITCODE) { throw 'Falló la instalación de la base canónica' }
    $usuariosIniciales = docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot -NB noblestep_db -e 'SELECT COUNT(*) FROM usuarios'
    if ($LASTEXITCODE -or $usuariosIniciales -ne '0') { throw 'La base canónica incluyó usuarios de demostración' }
    docker exec -e "MYSQL_PWD=$clave" $nombre sh -c 'mysql -uroot noblestep_db < /tmp/noblestep/desarrollo/datos_demo.sql'
    if ($LASTEXITCODE) { throw 'Falló la carga de datos de ensayo' }
    $reinstalacion = docker exec -e "MYSQL_PWD=$clave" $nombre bash /tmp/noblestep/instalar.sh noblestep_db --user=root 2>&1
    if (!$LASTEXITCODE -or $reinstalacion -notmatch 'requiere una base vacía') { throw 'La instalación debe rechazar una base con datos' }
    Write-Output 'MySQL: instalación canónica verificada. Una base existente conserva sus registros.'

    docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot noblestep_db -e "INSERT INTO ventas(id,cliente_id,usuario_id,total) VALUES(900,1,1,42.50)"
    if ($LASTEXITCODE) { throw 'No se pudo crear una venta histórica de prueba' }

    docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot noblestep_db -e "DELETE FROM variantes_producto WHERE producto_id=1; INSERT INTO variantes_producto(id,producto_id,talla,stock) VALUES(900,1,'40',1); UPDATE productos SET stock=1 WHERE id=1"
    if ($LASTEXITCODE) { throw 'Falló la preparación del stock' }
    docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot noblestep_db -e "DELETE FROM variantes_producto WHERE producto_id=2; UPDATE productos SET precio=50,precio_oferta=0,stock=5 WHERE id=2"
    if ($LASTEXITCODE) { throw 'Falló la preparación de la venta en efectivo' }
    $env:NOBLESTEP_SMOKE_GUEST_TOKEN = [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    $hashInvitado = [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData(
        [System.Text.Encoding]::UTF8.GetBytes($env:NOBLESTEP_SMOKE_GUEST_TOKEN)))
    docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot noblestep_db -e "INSERT INTO pedidos(nombre_completo_cliente,correo_cliente,telefono_cliente,direccion_cliente,ciudad_cliente,distrito_cliente,numero_pedido,subtotal,total,metodo_pago,invitado_token_hash,invitado_token_vence_utc) VALUES('Invitado Prueba','tracking@example.invalid','999999999','Calle Prueba','Lima','Lima','SMOKE-TRACK',50,50,'transfer','$hashInvitado',DATE_ADD(UTC_TIMESTAMP(),INTERVAL 15 MINUTE))"
    if ($LASTEXITCODE) { throw 'Falló la preparación del seguimiento de invitado' }

    $puertoMySql = (docker port $nombre 3306/tcp).Split(':')[-1]
    $urlApi = "http://127.0.0.1:$PuertoApi"
    $env:NOBLESTEP_DB_CONNECTION = "Server=127.0.0.1;Port=$puertoMySql;Database=noblestep_db;User=root;Password=$clave;"
    $env:NOBLESTEP_JWT_SECRET = [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:Email__SmtpHost = '127.0.0.1'
    $env:Email__SmtpPort = '1'
    $env:NOBLESTEP_SMOKE_SHOP_PORT = $PuertoApi + 2
    $env:App__FrontendUrl = "http://127.0.0.1:$env:NOBLESTEP_SMOKE_SHOP_PORT"
    $env:Resend__ApiUrl = "$env:App__FrontendUrl/correo-de-ensayo"
    $env:Resend__ApiKey = 'noblestep-smoke-local'
    $env:NOBLESTEP_SMOKE_PREPAGO = if ($PagosAdelantados) { '1' } else { '0' }
    $env:NOBLESTEP_SMOKE_API = "$urlApi/api"
    $env:NOBLESTEP_RECEIPTS_PATH = Join-Path ([IO.Path]::GetTempPath()) $nombre
    $opcionesProceso = @{
        FilePath = 'dotnet'
        ArgumentList = @('NobleStep.Api.dll', '--urls', $urlApi)
        WorkingDirectory = $apiDir
        PassThru = $true
    }
    if ($IsWindows) { $opcionesProceso.WindowStyle = 'Hidden' }
    $api = Start-Process @opcionesProceso
    $listo = $false
    for ($intento = 0; $intento -lt 15; $intento++) {
        if ($api.HasExited) { break }
        try {
            Invoke-RestMethod "$urlApi/api/health" -TimeoutSec 2 | Out-Null
            Invoke-RestMethod "$urlApi/api/ready" -TimeoutSec 2 | Out-Null
            $listo = $true
            break
        }
        catch { Start-Sleep 1 }
    }
    if (!$listo -or $api.HasExited) { throw 'La API de prueba no inició' }

    @'
const base = process.env.NOBLESTEP_SMOKE_API;
const { createServer } = require('node:http');
const mensajes = [];
const inbox = createServer(async (req, res) => {
  if (req.method !== 'POST' || req.url !== '/correo-de-ensayo') return res.writeHead(404).end();
  const partes = [];
  for await (const parte of req) partes.push(parte);
  mensajes.push(JSON.parse(Buffer.concat(partes).toString('utf8')));
  res.writeHead(200, { 'Content-Type': 'application/json' }).end('{"id":"ensayo"}');
});
const post = (route, payload, token, key, proof) => fetch(base + route, {
  method: 'POST',
  headers: {
    'Content-Type': 'application/json',
    ...(token ? { Authorization: 'Bearer ' + token } : {}),
    ...(key ? { 'Idempotency-Key': key } : {}),
    ...(proof ? { 'X-NobleStep-Checkout-Proof': proof } : {})
  },
  body: JSON.stringify(payload)
});

async function verificar() {
  const login = await post('/auth/login', { nombreUsuario: 'admin', contrasena: 'admin123' });
  if (!login.ok) throw new Error('Acceso de demostración: HTTP ' + login.status);
  const { token, tokenRefresco } = await login.json();
  const adjustmentProduct = await (await fetch(base + '/products/3', { headers: { Authorization: 'Bearer ' + token } })).json();
  const variantResponse = await post('/products/3/variants', { talla: '42', stock: adjustmentProduct.stock }, token);
  if (!variantResponse.ok) throw new Error('Preparación ajuste de talla: ' + variantResponse.status);
  const adjustmentVariant = await variantResponse.json();
  const adjustment = { productoId: 3, varianteId: adjustmentVariant.id, existenciaFisica: adjustmentProduct.stock + 1,
    disponibleEsperado: adjustmentProduct.stock, motivo: 'Conteo de ensayo' };
  const adjustmentKey = crypto.randomUUID();
  const adjustmentFirst = await post('/inventory/adjustments', adjustment, token, adjustmentKey);
  const adjustmentReplay = await post('/inventory/adjustments', adjustment, token, adjustmentKey);
  if (!adjustmentFirst.ok || !adjustmentReplay.ok ||
      JSON.stringify(await adjustmentFirst.json()) !== JSON.stringify(await adjustmentReplay.json()))
    throw new Error('El ajuste físico no fue idempotente.');
  if ((await post('/inventory/adjustments', { ...adjustment, existenciaFisica: adjustment.existenciaFisica + 1 }, token, adjustmentKey)).status !== 409 ||
      (await post('/inventory/adjustments', adjustment, token, crypto.randomUUID())).status !== 409)
    throw new Error('El ajuste permitió sobrescribir una lectura antigua o reutilizar una clave con otro contenido.');
  console.log('MySQL: ajuste físico por talla idempotente y rechazo de conteo obsoleto.');
  const registro = await post('/ecommerce/auth/register', {
    correo: 'pruebas-api@example.invalid', contrasena: 'EnsayoLocal2026', nombreCompleto: 'Cliente Prueba'
  });
  if (!registro.ok) throw new Error('Registro local: HTTP ' + registro.status);
  const { token: clienteToken } = await registro.json();
  const dashboardHeaders = { Authorization: 'Bearer ' + token };
  for (const endpoint of [
    '/dashboard/metrics', '/dashboard/sales-chart', '/dashboard/top-products', '/dashboard/recent-sales',
    '/reports/sales', '/reports/sales-by-product', '/reports/sales-by-customer',
    '/reports/inventory', '/reports/inventory-valuation', '/reports/profit-loss', '/reports/top-products'
  ]) {
    const dashboard = await fetch(base + endpoint, { headers: dashboardHeaders });
    if (!dashboard.ok) throw new Error('Dashboard MySQL: HTTP ' + dashboard.status);
    await dashboard.json();
  }
  const anterior = await fetch(base + '/sales/900', { headers: { Authorization: 'Bearer ' + token } });
  const historica = await anterior.json();
  if (!anterior.ok || historica.total !== 42.5 || historica.metodoPago !== null) {
    throw new Error('La migración cambió la venta histórica');
  }
  const ventaEfectivo = {
    clienteId: 1, metodoPago: 'efectivo', montoRecibido: 60, idTransaccion: 'SMOKE-POS-REF', detalles: [{ productoId: 2, cantidad: 1 }]
  };
  const claveVenta = crypto.randomUUID();
  const efectivo = await post('/sales', ventaEfectivo, token, claveVenta);
  if (!efectivo.ok) throw new Error('Venta en efectivo: HTTP ' + efectivo.status);
  const registrada = await fetch(base + '/sales/' + (await efectivo.json()).id, {
    headers: { Authorization: 'Bearer ' + token }
  });
  const cobro = await registrada.json();
  if (!registrada.ok || cobro.metodoPago !== 'efectivo' || cobro.montoRecibido !== 60 ||
      cobro.total !== 50 || cobro.vuelto !== 10) throw new Error('La venta no conservó el efectivo o el vuelto');
  console.log('MySQL: venta histórica preservada y nuevo cobro en efectivo recuperado.');
  const compra = {
    proveedorId: 1, fechaCompra: new Date().toISOString(),
    tipoDocumentoProveedor: 'factura', numeroDocumentoProveedor: 'F001-900',
    detalles: [{ productoId: 2, cantidad: 1, costoUnitario: 25 }]
  };
  const compras = await Promise.all([post('/purchases', compra, token), post('/purchases', compra, token)]);
  if (compras.map(r => r.status).sort().join(',') !== '201,409')
    throw new Error('Se esperaba una recepción y un conflicto al repetir el documento');
  const compraRegistrada = await compras.find(r => r.ok).json();
  if (compraRegistrada.numeroFactura === compraRegistrada.numeroDocumentoProveedor ||
      compraRegistrada.numeroDocumentoProveedor !== 'F001-900')
    throw new Error('Los números de compra y documento no se conservaron por separado');
  console.log('MySQL: un documento repetido produjo una sola recepción.');
  const repetida = await post('/sales', ventaEfectivo, token, claveVenta);
  if (repetida.status !== 200 || (await repetida.json()).id !== cobro.id)
    throw new Error('El reintento de venta debe recuperar el mismo registro');
  if ((await post('/sales', { ...ventaEfectivo, montoRecibido: 70 }, token, claveVenta)).status !== 409)
    throw new Error('El cambio de importe debe producir conflicto de idempotencia');
  const compraSinDocumento = { proveedorId: compra.proveedorId, fechaCompra: compra.fechaCompra, detalles: compra.detalles };
  const claveCompra = crypto.randomUUID();
  const primeraCompra = await post('/purchases', compraSinDocumento, token, claveCompra);
  const segundaCompra = await post('/purchases', compraSinDocumento, token, claveCompra);
  if (primeraCompra.status !== 201 || segundaCompra.status !== 200 ||
      (await primeraCompra.json()).id !== (await segundaCompra.json()).id)
    throw new Error('La compra sin documento se debe registrar una sola vez');
  console.log('MySQL: reintentos de venta y compra devolvieron los registros originales.');
  const headersAdmin = { Authorization: 'Bearer ' + token };
  const consultarStock = async () => {
    const respuesta = await fetch(base + '/products/2/variants/summary', { headers: headersAdmin });
    if (!respuesta.ok) throw new Error('No se pudo consultar el inventario de prueba');
    return respuesta.json();
  };
  const antesReserva = await consultarStock();
  const reserva = await post('/ecommerce/orders', {
    nombreCompletoCliente: 'Cliente Prueba', correoCliente: 'smoke@example.invalid',
    telefonoCliente: '999999999', direccionCliente: 'Calle Prueba', ciudadCliente: 'Lima',
    distritoCliente: 'Lima', metodoPago: 'transfer', items: [{ productoId: 2, cantidad: 1 }]
  }, clienteToken);
  if (!reserva.ok) throw new Error('Reserva por HTTP: ' + reserva.status);
  const reservada = await consultarStock();
  if (reservada.stockFisico !== antesReserva.stockFisico ||
      reservada.stockDisponible !== antesReserva.stockDisponible - 1 ||
      reservada.stockReservado !== antesReserva.stockReservado + 1)
    throw new Error('Los saldos no separan físico, reservado y disponible');
  const { id: pedidoReservado } = await reserva.json();
  for (let i = 0; i < 2; i++) {
    const cancelacion = await fetch(base + '/admin/ecommerce-orders/' + pedidoReservado + '/status', {
      method: 'PUT', headers: { ...headersAdmin, 'Content-Type': 'application/json' },
      body: JSON.stringify({ estadoPedido: 'Cancelado' })
    });
    if (!cancelacion.ok) throw new Error('Cancelación de reserva: HTTP ' + cancelacion.status);
  }
  const liberada = await consultarStock();
  if (liberada.stockFisico !== antesReserva.stockFisico ||
      liberada.stockDisponible !== antesReserva.stockDisponible ||
      liberada.stockReservado !== antesReserva.stockReservado)
    throw new Error('La cancelación debe liberar la reserva una sola vez');
  console.log('MySQL: saldos de inventario conciliados antes, durante y después de una reserva.');
  const pedidoInvitado = {
    nombreCompletoCliente: 'Cliente Prueba', correoCliente: 'reintento@example.invalid',
    telefonoCliente: '999999999', direccionCliente: 'Calle Prueba', ciudadCliente: 'Lima',
    distritoCliente: 'Lima', metodoPago: 'transfer', items: [{ productoId: 2, cantidad: 1 }]
  };
  const clavePedido = crypto.randomUUID();
  const sinPrueba = await post('/ecommerce/orders', pedidoInvitado, null, clavePedido);
  if (sinPrueba.status !== 409 || (await sinPrueba.json()).code !== 'guest_verification_required')
    throw new Error('El pedido sin verificar debe rechazarse antes de reservar stock');
  const stockSinPrueba = await consultarStock();
  if (stockSinPrueba.stockDisponible !== liberada.stockDisponible) throw new Error('Se reservó stock sin verificar el correo');
  const ruta = '/checkout/guest-verification';
  const correo = pedidoInvitado.correoCliente;
  if ((await post(ruta + '/request', { correo })).status !== 202 ||
      (await post(ruta + '/request', { correo })).status !== 429)
    throw new Error('El código no se envió o se permitió un reenvío inmediato');
  const codigo = mensajes.find(m => m.to.includes(correo))?.html.match(/<strong>([0-9]{6})<\/strong>/)?.[1];
  if (!codigo) throw new Error('No llegó el código al buzón de prueba');
  const errados = codigo === '000000' ? '111111' : '000000';
  if ((await post(ruta + '/confirm', { correo, codigo: errados })).status !== 400)
    throw new Error('Código incorrecto aceptado');
  const verificada = await post(ruta + '/confirm', { correo, codigo });
  if (!verificada.ok || (await post(ruta + '/confirm', { correo, codigo })).status !== 400)
    throw new Error('El código de checkout debe utilizarse una sola vez');
  const { prueba } = await verificada.json();
  const correoBloqueado = 'limite@example.invalid';
  if ((await post(ruta + '/request', { correo: correoBloqueado })).status !== 202)
    throw new Error('No se pudo preparar el límite de intentos');
  const codigoBloqueado = mensajes.find(m => m.to.includes(correoBloqueado))?.html.match(/<strong>([0-9]{6})<\/strong>/)?.[1];
  if (!codigoBloqueado) throw new Error('No llegó el código para probar el límite');
  for (let intento = 0; intento < 5; intento++) {
    const malo = codigoBloqueado === '000000' ? '111111' : '000000';
    if ((await post(ruta + '/confirm', { correo: correoBloqueado, codigo: malo })).status !== 400)
      throw new Error('El código incorrecto debe rechazarse');
  }
  if ((await post(ruta + '/confirm', { correo: correoBloqueado, codigo: codigoBloqueado })).status !== 400)
    throw new Error('Después de cinco intentos, el código debe quedar bloqueado');
  const originalWeb = await post('/ecommerce/orders', pedidoInvitado, null, clavePedido, prueba);
  const repetidoWeb = await post('/ecommerce/orders', pedidoInvitado, null, clavePedido, prueba);
  if (!originalWeb.ok || !repetidoWeb.ok || (await originalWeb.json()).id !== (await repetidoWeb.json()).id)
    throw new Error('El reintento web debe recuperar el mismo pedido');
  if (process.env.NOBLESTEP_SMOKE_PREPAGO !== '1' &&
      (await post('/ecommerce/orders', pedidoInvitado, null, crypto.randomUUID(), prueba)).status !== 409)
    throw new Error('El acceso verificado solo debe permitir un pedido');
  console.log('MySQL: correo de invitado verificado antes de reservar, código de un uso y pedido idempotente.');
  const item = { productoId: 1, varianteId: 900, cantidad: 1 };
  const venta = () => post('/sales', { clienteId: 1, detalles: [item] }, token);
  const pedido = () => post('/ecommerce/orders', {
    nombreCompletoCliente: 'Cliente Prueba',
    correoCliente: 'smoke@example.invalid',
    telefonoCliente: '999999999',
    direccionCliente: 'Calle Prueba',
    ciudadCliente: 'Lima',
    distritoCliente: 'Lima',
    metodoPago: 'transfer',
    items: [item]
  }, clienteToken);
  // Se deja margen en el límite por IP para las cotizaciones y los pedidos de navegador.
  const respuestas = await Promise.all(Array.from({ length: 100 }, (_, i) => i === 0 ? pedido() : venta()));
  const conteo = {};
  for (const respuesta of respuestas) {
    conteo[respuesta.status] = (conteo[respuesta.status] ?? 0) + 1;
    await respuesta.arrayBuffer();
  }
  console.log('Respuestas HTTP:', JSON.stringify(conteo));
  if (respuestas.filter(r => r.ok).length !== 1 ||
      respuestas.some(r => !r.ok && ![400, 409].includes(r.status))) {
    throw new Error('Se esperaba una operación exitosa y 99 conflictos o faltas de stock');
  }
  const canjear = () => post('/ecommerce/guest-orders/redeem', { token: process.env.NOBLESTEP_SMOKE_GUEST_TOKEN });
  const canjes = await Promise.all([canjear(), canjear()]);
  if (canjes.map(r => r.status).sort().join(',') !== '200,404')
    throw new Error('El enlace de invitado no se canjeó una sola vez');
  const seguimiento = await canjes.find(r => r.ok).json();
  if (seguimiento.numeroPedido !== 'SMOKE-TRACK' || 'correoCliente' in seguimiento || 'direccionCliente' in seguimiento)
    throw new Error('El seguimiento no está limitado al resumen del pedido');
  console.log('MySQL: enlace de invitado canjeado una vez sin exponer datos personales.');

  const zonaRespuesta = await fetch(base + '/admin/shipping/zones/150101', {
    method: 'PUT', headers: { ...headersAdmin, 'Content-Type': 'application/json' },
    body: JSON.stringify({ ciudad: 'Lima', distrito: 'Lima', tarifa: 9, contraentrega: true, activa: true })
  });
  if (!zonaRespuesta.ok) throw new Error('No se pudo preparar la zona: HTTP ' + zonaRespuesta.status);
  const zona = await zonaRespuesta.json();
  const respuestaCotizacion = await post('/checkout/quote', { zonaId: zona.id, items: pedidoInvitado.items });
  if (!respuestaCotizacion.ok) throw new Error('Cotización HTTP ' + respuestaCotizacion.status);
  const cotizacion = await respuestaCotizacion.json();
  if (!cotizacion.cotizacionId || Date.parse(cotizacion.venceUtc) <= Date.now() || cotizacion.costoEnvio !== 9)
    throw new Error('La cotización no tiene un identificador vigente y la tarifa configurada');
  const datosCotizados = { ...pedidoInvitado, envioZonaId: zona.id,
    cotizacionId: cotizacion.cotizacionId, totalCotizado: cotizacion.total };
  if ((await post('/ecommerce/orders', { ...datosCotizados, cotizacionId: 'invalida' }, clienteToken)).status !== 409)
    throw new Error('El pedido aceptó una cotización inválida');
  const cotizada = await post('/ecommerce/orders', datosCotizados, clienteToken);
  if (!cotizada.ok || (await cotizada.json()).total !== cotizacion.total)
    throw new Error('El pedido no respetó la cotización válida: HTTP ' + cotizada.status);
  console.log('MySQL: pedido con cotización válida y rechazo de cotización inválida.');
  const cierre = await post('/auth/revoke', { tokenRefresco }, token);
  const revocada = await fetch(base + '/dashboard/metrics', { headers: headersAdmin });
  if (!cierre.ok || revocada.status !== 401)
    throw new Error('La revocación debe invalidar el JWT ya emitido');
  console.log('MySQL: el JWT emitido quedó revocado de inmediato.');
}

inbox.on('error', error => { console.error(error); process.exitCode = 1; });
inbox.listen(Number(process.env.NOBLESTEP_SMOKE_SHOP_PORT), '127.0.0.1', async () => {
  try { await verificar(); }
  catch (error) { console.error(error); process.exitCode = 1; }
  finally { inbox.close(); }
});
'@ | node -
    if ($LASTEXITCODE) { throw 'Falló la prueba HTTP de concurrencia' }
    if ($RecargaCheckout -or $CompraContraentrega -or $PagosAdelantados) {
        $env:NOBLESTEP_SMOKE_CONTRAENTREGA = if ($CompraContraentrega) { '1' } else { '0' }
        node (Join-Path $raiz 'frontend/tests/checkout-reload.cjs')
        if ($LASTEXITCODE) { throw 'Falló el recorrido de checkout en Chrome' }
    }
    if ($env:NOBLESTEP_SMOKE_LAST_ADMIN -eq '1') {
        @'
(async () => {
  const api = process.env.NOBLESTEP_SMOKE_API;
  const login = () => fetch(api + '/auth/login', { method:'POST', headers:{'Content-Type':'application/json'}, body:JSON.stringify({nombreUsuario:'admin',contrasena:'admin123'}) });
  let response = await login();
  if (response.status === 429) {
    await new Promise(resolve => setTimeout(resolve, (Number(response.headers.get('retry-after') || 60) + 1) * 1000));
    response = await login();
  }
  if (!response.ok) throw new Error('Preparar prueba último administrador: HTTP ' + response.status);
  await require('./frontend/tests/last-admin.cjs').verificar({api,token:(await response.json()).token});
})().catch(error => { console.error(error); process.exitCode=1; });
'@ | node -
        if ($LASTEXITCODE) { throw 'Falló la carrera de protección del último administrador' }
    }
    if ($CompraContraentrega) {
        $cobro = docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot -NB noblestep_db -e "SELECT COUNT(*), COALESCE(SUM(m.Importe),0) FROM movimientos_pago_pedido m JOIN pedidos p ON p.id=m.PedidoId WHERE m.Referencia='SMOKE-CHROME-COD' AND m.Tipo='Cobro' AND p.estado_pedido='Entregado' AND p.estado_pago='Pagado'"
        if ($LASTEXITCODE -or $cobro -ne "1`t59.00") { throw "Cobro contraentrega no conciliado: $cobro" }
        Write-Output 'MySQL: un único cobro de S/ 59.00 persistido para el pedido entregado.'
    }
    if ($PagosAdelantados -and $env:NOBLESTEP_REFUND_ONLY -ne '1') {
        $cobros = docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot -NB noblestep_db -e "SELECT COUNT(*), SUM(m.Importe), COUNT(DISTINCT p.metodo_pago) FROM movimientos_pago_pedido m JOIN pedidos p ON p.id=m.PedidoId JOIN evidencias_pago_pedido e ON e.PedidoId=p.id AND e.Estado='Verificado' WHERE m.Referencia IN ('SMOKE-YAPE','SMOKE-TRANSFER') AND p.estado_pago='Pagado'"
        if ($LASTEXITCODE -or $cobros -ne "2`t118.00`t2") { throw "Cobros anticipados no conciliados: $cobros" }
        $reenvio = docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot -NB noblestep_db -e @'
SELECT m.Referencia, COUNT(*), SUM(e.Estado='Rechazado' AND e.Motivo='La referencia debe verse completa'),
       SUM(e.Estado='Verificado'), COUNT(DISTINCT SHA2(e.Contenido,256)),
       SUM(e.Estado='Rechazado' AND e.CreadoUtc >= p.reserva_comprobante_utc AND
           DATE_ADD(e.CreadoUtc, INTERVAL 1 DAY) >= p.reserva_hasta_utc)
FROM evidencias_pago_pedido e
JOIN pedidos p ON p.id=e.PedidoId
JOIN movimientos_pago_pedido m ON m.PedidoId=p.id
WHERE ((m.Referencia='SMOKE-TRANSFER' AND p.cliente_ecommerce_id IS NOT NULL)
       OR (m.Referencia='SMOKE-YAPE' AND p.cliente_ecommerce_id IS NULL))
  AND p.reserva_hasta_utc=DATE_ADD(p.reserva_comprobante_utc, INTERVAL 1 DAY)
  AND EXISTS (SELECT 1 FROM audit_logs a WHERE a.EntidadId=p.id AND a.Accion='AdjuntarComprobante')
GROUP BY m.Referencia ORDER BY m.Referencia
'@
        if ($LASTEXITCODE -or ($reenvio -join "`n") -ne "SMOKE-TRANSFER`t2`t1`t1`t2`t1`nSMOKE-YAPE`t2`t1`t1`t2`t1") {
            throw "Historial o vencimiento de comprobantes no conciliado: $reenvio"
        }
        Write-Output 'MySQL: dos cobros de S/ 59.00. Ambos pedidos conservaron sus evidencias y el plazo original.'
    }

    $referenciaPresencial = docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot -NB noblestep_db -e "SELECT COUNT(*) FROM audit_logs WHERE Accion='PAGO_PRESENCIAL' AND Entidad='Venta' AND Descripcion LIKE '%SMOKE-POS-REF%'"
    if ($LASTEXITCODE -or $referenciaPresencial -ne '1') { throw 'La referencia del pago presencial no se conservó una sola vez.' }
    Write-Output 'MySQL: referencia del pago presencial conservada en auditoría, sin duplicarla al reintentar.'

    $resultado = docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot -NB noblestep_db -e 'SELECT p.stock,v.stock,(SELECT COUNT(*) FROM detalle_ventas WHERE producto_id=1)+(SELECT COUNT(*) FROM detalle_pedidos WHERE producto_id=1) FROM productos p JOIN variantes_producto v ON v.producto_id=p.id WHERE v.id=900'
    if ($LASTEXITCODE -or $resultado -ne "0`t0`t1") { throw "Stock o persistencia inesperados: $resultado" }
    Write-Output 'MySQL confirmó stock total y por talla en cero con un detalle persistido.'

    docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot noblestep_db -e "INSERT INTO evidencias_pago_pedido(PedidoId,TipoContenido,Contenido,Estado,CreadoUtc) SELECT MIN(id),'image/png',UNHEX('89504E470D0A1A0A'),'EnRevision',UTC_TIMESTAMP() FROM pedidos"
    if ($LASTEXITCODE) { throw 'No se pudo preparar un archivo privado para el ensayo de respaldo' }
    docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot -e 'CREATE DATABASE noble_restore CHARACTER SET utf8mb4'
    if ($LASTEXITCODE) { throw 'No se pudo preparar la base de restauración' }
    if ($RespaldoCifrado) {
        $bash = if ($env:NOBLESTEP_SMOKE_BASH) { $env:NOBLESTEP_SMOKE_BASH } else { 'bash' }
        $env:NOBLESTEP_SMOKE_MYSQL_CONTAINER = $nombre
        $env:MYSQL_PWD = $clave
        try { & $bash (Join-Path $raiz 'docker/deploy/verificar_respaldo.sh') }
        finally { Remove-Item Env:MYSQL_PWD, Env:NOBLESTEP_SMOKE_MYSQL_CONTAINER }
    } else {
        docker exec -e "MYSQL_PWD=$clave" $nombre sh -c 'mysqldump -uroot --single-transaction --no-tablespaces --set-gtid-purged=OFF --hex-blob noblestep_db > /tmp/respaldo.sql && mysql -uroot noble_restore < /tmp/respaldo.sql'
    }
    if ($LASTEXITCODE) { throw 'Falló el ensayo de respaldo y restauración' }

    $consulta = 'SELECT (SELECT COUNT(*) FROM ventas), (SELECT COUNT(*) FROM compras), (SELECT COUNT(*) FROM pedidos), (SELECT COUNT(*) FROM audit_logs), (SELECT SUM(total) FROM ventas), (SELECT COUNT(*) FROM movimientos_pago_pedido), (SELECT SUM(Importe) FROM movimientos_pago_pedido WHERE Tipo = "Cobro"), (SELECT SHA2(contenido, 256) FROM evidencias_pago_pedido ORDER BY id DESC LIMIT 1)'
    $baseOriginal = docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot -NB noblestep_db -e $consulta
    if ($LASTEXITCODE) { throw 'No se pudo conciliar la base original' }
    $baseRestaurada = docker exec -e "MYSQL_PWD=$clave" $nombre mysql -uroot -NB noble_restore -e $consulta
    if ($LASTEXITCODE -or $baseOriginal -ne $baseRestaurada) { throw 'No coinciden los datos restaurados' }
    Write-Output 'MySQL: respaldo restaurado con recuentos, ventas, cobros y archivo privado coincidentes.'
}
finally {
    if ($api -and !$api.HasExited) { Stop-Process -Id $api.Id }
    docker stop $nombre | Out-Null
}
