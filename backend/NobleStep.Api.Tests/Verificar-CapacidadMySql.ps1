param([int]$PuertoApi=15098)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$name='noblestep-capacity-'+[guid]::NewGuid().ToString('N').Substring(0,8)
$password=[guid]::NewGuid().ToString('N')
$api=$null
$apiDir=if($env:NOBLESTEP_TEST_API_DIR){$env:NOBLESTEP_TEST_API_DIR}else{Join-Path $root 'backend/.integration-bin/Debug/net10.0'}
if(!(Test-Path "$apiDir/NobleStep.Api.dll")){throw 'Compilar primero la API aislada.'}
docker run --rm -d --name $name -p '127.0.0.1::3306' -e "MYSQL_ROOT_PASSWORD=$password" -e MYSQL_ROOT_HOST=% -e MYSQL_DATABASE=noblestep_db mysql:8.4 | Out-Null
if($LASTEXITCODE){throw 'No se pudo crear MySQL desechable.'}
try {
 for($i=0;$i -lt 45;$i++){docker exec $name mysqladmin ping -h 127.0.0.1 --silent 2>$null | Out-Null;if(!$LASTEXITCODE){break};Start-Sleep 1}
 docker cp "$root/database" "${name}:/tmp/database"
 docker exec -e "MYSQL_PWD=$password" $name bash /tmp/database/instalar.sh noblestep_db --user=root
 if($LASTEXITCODE){throw 'Instalación fallida'}
 docker exec -e "MYSQL_PWD=$password" $name sh -c 'mysql -uroot noblestep_db < /tmp/database/desarrollo/datos_demo.sql'
 if($LASTEXITCODE){throw 'Seed fallido'}
 $digits='(SELECT 0 n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4 UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9)'
 $sql="INSERT INTO productos(nombre,codigo,marca,categoria_id,talla,precio,precio_oferta,stock,descripcion,activo,fecha_creacion) SELECT CONCAT('Capacidad ',a.n+10*b.n+100*c.n),CONCAT('CAP-',a.n+10*b.n+100*c.n),'Ensayo',1,'42',50,0,20,'Solo ensayo',1,UTC_TIMESTAMP() FROM $digits a CROSS JOIN $digits b CROSS JOIN $digits c; INSERT INTO pedidos(nombre_completo_cliente,correo_cliente,telefono_cliente,direccion_cliente,ciudad_cliente,distrito_cliente,numero_pedido,subtotal,total,metodo_pago) SELECT 'Cliente Ensayo','capacity@example.invalid','999999999','Solo ensayo','Lima','Lima',CONCAT('CAP-',a.n+10*b.n+100*c.n+1000*d.n),50,50,'transfer' FROM $digits a CROSS JOIN $digits b CROSS JOIN $digits c CROSS JOIN $digits d;"
 docker exec -e "MYSQL_PWD=$password" $name mysql -uroot noblestep_db -e $sql
 if($LASTEXITCODE){throw 'Volumen sintético fallido'}
 $variantSql="INSERT INTO variantes_producto(id,producto_id,talla,stock,activo) SELECT 50000+p.id,p.id,'42',20,1 FROM productos p WHERE p.codigo LIKE 'CAP-%' ORDER BY p.id LIMIT 20;"
 docker exec -e "MYSQL_PWD=$password" $name mysql -uroot noblestep_db -e $variantSql
 if($LASTEXITCODE){throw 'Variantes sintéticas fallidas'}
 $env:NOBLESTEP_CAPACITY_PRODUCTS=(docker exec -e "MYSQL_PWD=$password" $name mysql -uroot -NB noblestep_db -e "SELECT producto_id FROM variantes_producto WHERE id>=50000 ORDER BY producto_id LIMIT 20") -join ','

 $port=(docker port $name 3306/tcp).Split(':')[-1]
 $env:NOBLESTEP_DB_CONNECTION="Server=127.0.0.1;Port=$port;Database=noblestep_db;User=root;Password=$password;"
 $env:NOBLESTEP_JWT_SECRET=[guid]::NewGuid().ToString('N')+[guid]::NewGuid().ToString('N')
 $env:ASPNETCORE_ENVIRONMENT='Development'
 $env:Proxy__TrustedAddress='127.0.0.1'
 $env:Atencion__EnviarNotificaciones='false'
 $env:NOBLESTEP_CAPACITY_API="http://127.0.0.1:$PuertoApi/api"
 $env:NOBLESTEP_CAPACITY_OUT=Join-Path $root 'frontend/.angular/capacity'
 New-Item -ItemType Directory -Force $env:NOBLESTEP_CAPACITY_OUT | Out-Null
 $processOptions=@{ FilePath='dotnet'; ArgumentList=@('NobleStep.Api.dll','--urls',"http://127.0.0.1:$PuertoApi"); WorkingDirectory=$apiDir; RedirectStandardOutput="$env:NOBLESTEP_CAPACITY_OUT/api.log"; RedirectStandardError="$env:NOBLESTEP_CAPACITY_OUT/api.err.log"; PassThru=$true }
 if($IsWindows){$processOptions.WindowStyle='Hidden'}
 $api=Start-Process @processOptions
 $ready=$false
 for($i=0;$i -lt 20;$i++){try{Invoke-RestMethod "$env:NOBLESTEP_CAPACITY_API/ready" -TimeoutSec 2 | Out-Null;$ready=$true;break}catch{Start-Sleep 1}}
 if(!$ready){throw 'API de ensayo no inició'}
 node "$PSScriptRoot/capacidad.cjs"
 if($LASTEXITCODE){throw 'Capacidad registra errores HTTP; revisar latest.json'}
} finally {if($api -and !$api.HasExited){Stop-Process -Id $api.Id};docker stop $name | Out-Null}
