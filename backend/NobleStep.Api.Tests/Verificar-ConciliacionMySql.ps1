$ErrorActionPreference = 'Stop'
$raiz = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$contenedor = 'noblestep-conciliacion-' + [guid]::NewGuid().ToString('N').Substring(0, 8)
$clave = [guid]::NewGuid().ToString('N')

function Copiar-Sql([string]$archivo, [string]$destino) {
    docker cp (Join-Path $raiz $archivo) "${contenedor}:$destino"
    if ($LASTEXITCODE) { throw "Falló la copia de $archivo" }
}

function Consultar([string]$sql) {
    $salida = docker exec -e "MYSQL_PWD=$clave" $contenedor mysql -uroot -NB noblestep_db -e $sql
    if ($LASTEXITCODE) { throw 'Falló la consulta de conciliación' }
    $salida
}

function Ejecutar-ArchivoSql([string]$archivo, [string]$preparacion = '') {
    $salida = docker exec -e "MYSQL_PWD=$clave" $contenedor sh -c '{ printf "%s\n" "$2"; cat "$1"; } | mysql -uroot -NB noblestep_db' sh $archivo $preparacion
    if ($LASTEXITCODE) { throw "Falló la ejecución de $archivo" }
    $salida
}

docker run --rm -d --name $contenedor --network none -e "MYSQL_ROOT_PASSWORD=$clave" mysql:8.4 | Out-Null
if ($LASTEXITCODE) { throw 'No se pudo iniciar MySQL de conciliación' }

try {
    $listo = $false
    for ($intento = 0; $intento -lt 40; $intento++) {
        docker exec $contenedor mysqladmin ping --protocol=tcp -h 127.0.0.1 --silent 2>$null | Out-Null
        if (!$LASTEXITCODE) { $listo = $true; break }
        Start-Sleep -Seconds 1
    }
    if (!$listo) { throw 'MySQL de conciliación no inició' }

    Copiar-Sql 'database/conciliacion_inventario.sql' '/tmp/conciliacion.sql'
    foreach ($archivo in @('database/historico/exportacion_historica.sql', 'database/historico/base_demostracion_historica.sql')) {
        Copiar-Sql $archivo '/tmp/historico.sql'
        docker exec -e "MYSQL_PWD=$clave" $contenedor sh -c 'mysql -uroot < /tmp/historico.sql'
        if ($LASTEXITCODE) { throw "Falló la restauración de $archivo" }
        $filas = @(Ejecutar-ArchivoSql '/tmp/conciliacion.sql')
        $total = [int](Consultar 'SELECT COUNT(*) FROM productos')
        $catalogo = @($filas | Where-Object { ($_ -split "`t").Length -eq 11 })
        if ($total -eq 0 -or $catalogo.Count -ne $total) { throw "Informe incompleto para $archivo" }
        $grupos = $catalogo | ForEach-Object { ($_ -split "`t")[-1] } | Group-Object | Sort-Object Name
        $resumen = ($grupos | ForEach-Object { "$($_.Name)=$($_.Count)" }) -join ', '
        Write-Output "$archivo ($total productos). $resumen"
        $saldosHistoricos = Consultar @'
SELECT SUM(p.stock), SUM(COALESCE(v.stock,0)), SUM(v.stock IS NOT NULL AND p.stock <> v.stock)
FROM productos p LEFT JOIN (
    SELECT producto_id, SUM(stock) AS stock FROM variantes_producto WHERE activo=1 GROUP BY producto_id
) v ON v.producto_id=p.id;
'@
        $producto, $tallas, $diferencias = $saldosHistoricos -split "`t"
        Write-Output "Stock de producto: $producto. Stock por talla activa: $tallas. Diferencias con tallas activas: $diferencias."
    }

    Consultar 'INSERT INTO ventas(id,cliente_id,usuario_id,total) VALUES(900,1,1,42.50)' | Out-Null
    $migraciones = Get-ChildItem (Join-Path $raiz 'database/migrations') -Filter '*.sql' | Sort-Object Name
    foreach ($migracion in $migraciones) {
        Copiar-Sql "database/migrations/$($migracion.Name)" '/tmp/migracion.sql'
        Ejecutar-ArchivoSql '/tmp/migracion.sql' | Out-Null
    }
    $venta = Consultar 'SELECT id,total,metodo_pago IS NULL FROM ventas WHERE id=900'
    if ($venta -ne "900`t42.50`t1") { throw 'La actualización alteró una venta histórica' }
    Write-Output 'Las migraciones preservaron el identificador y el importe de la venta histórica.'
    Copiar-Sql 'database/materializar_talla_historica.sql' '/tmp/materializar.sql'

    # Reservar un segundo producto de demostracion con la representacion historica.
    Consultar @'
UPDATE productos SET costo_promedio=21.50 WHERE id=1;
INSERT INTO pedidos(nombre_completo_cliente,correo_cliente,telefono_cliente,direccion_cliente,ciudad_cliente,
    distrito_cliente,numero_pedido,subtotal,total,metodo_pago,estado_reserva)
VALUES('Cliente Ensayo','conciliacion@example.invalid','999999999','Calle Ensayo','Lima','Lima',
    'ENSAYO-CONCILIACION',50,50,'transfer','Activa');
INSERT INTO detalle_pedidos(pedido_id,producto_id,nombre_producto,codigo_producto,talla_producto,cantidad,precio_unitario,subtotal)
VALUES(LAST_INSERT_ID(),2,'Producto Ensayo','ENSAYO','41',1,50,50);
'@ | Out-Null

    $antes = Consultar 'SELECT SUM(stock), COUNT(*) FROM productos'
    $rechazado = Ejecutar-ArchivoSql '/tmp/materializar.sql' "SET @conciliacion_producto=1, @conciliacion_talla='42', @conciliacion_stock=16;"
    if ($rechazado) { throw 'Una aprobación desactualizada cambió el inventario' }
    $bloqueado = Ejecutar-ArchivoSql '/tmp/materializar.sql' "SET @conciliacion_producto=2, @conciliacion_talla='41', @conciliacion_stock=12;"
    if ($bloqueado) { throw 'Se cambió la ubicación de una reserva abierta' }
    $aprobacion = "SET @conciliacion_producto=1, @conciliacion_talla='42', @conciliacion_stock=15;"
    if (!(Ejecutar-ArchivoSql '/tmp/materializar.sql' $aprobacion)) { throw 'No se creó la talla aprobada' }
    if (Ejecutar-ArchivoSql '/tmp/materializar.sql' $aprobacion) { throw 'Se repitió el traslado al ejecutar la misma aprobación' }
    if ((Consultar 'SELECT SUM(stock), COUNT(*) FROM productos') -ne $antes) { throw 'Cambió el total del catálogo' }
    $saldos = Consultar @'
SELECT p.stock, v.stock, v.talla, v.costo_promedio, COUNT(m.id), SUM(m.cambio_disponible), SUM(m.cambio_reservado)
FROM productos p JOIN variantes_producto v ON v.producto_id=p.id
JOIN movimientos_inventario m ON m.producto_id=p.id AND m.motivo='TrasladoConciliacion'
WHERE p.id=1 GROUP BY p.id,v.id;
'@
    if ($saldos -ne "15`t15`t42`t21.500000`t2`t0`t0") { throw "Traslado sin conciliar: $saldos" }
    Write-Output 'La variante aprobada conservó 15 unidades y el costo. La reserva abierta permaneció en su ubicación.'
}
finally {
    docker stop $contenedor | Out-Null
}
