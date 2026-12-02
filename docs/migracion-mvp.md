# Preparación de la migración del MVP

Restaurar el respaldo de producción en una instancia aislada con acceso restringido. Los SQL de `database/historico/` se conservan como insumos de comparación. La actualización de producción se hace sobre el esquema respaldado. Para una instalación nueva, crear una base MySQL vacía y aplicar `bash database/instalar.sh <base> --defaults-extra-file=/ruta/privada.cnf`. El instalador combina `database/esquema.sql` y `database/migrations/` y rechaza una base con tablas existentes.

Compose de producción y de ensayo inicializan los volúmenes nuevos con el esquema y las migraciones del instalador único. La carga de datos de demostración está disponible en Docker local mediante una opción explícita. Los volúmenes existentes se actualizan mediante el procedimiento de migración. Para ensayar una restauración, verificar que el respaldo recree sus tablas o restaurarlo en una base vacía independiente y seleccionar esa base en la conexión de la API antes de habilitar tráfico.

1. Exportar el esquema de la copia, anotar la versión de MySQL y ejecutar `database/preflight.sql`.
2. Comparar el esquema con los dos SQL históricos y con el modelo EF. Investigar diferencias de stock, estados, claves y restricciones antes de transformar datos.
3. Aplicar los SQL de `database/migrations/` por orden de nombre a la copia antes de arrancar la nueva API. Repetir la inspección y comparar recuentos, importes, identificadores y relaciones. Detener el cambio ante una diferencia sin conciliación.
4. Probar inicio de sesión, pedidos, ventas, ajustes y recuperación sobre esa copia. Ensayar también la restauración de archivos privados.
5. Obtener un respaldo final durante una ventana de mantenimiento y pausar escrituras antes del corte. Si ya hay operaciones nuevas tras el corte, preservar esos datos y conciliarlos antes de revertir.

### Conciliación de inventario por talla

Ejecutar `database/conciliacion_inventario.sql` en cada copia restaurada. El primer resultado permite comparar el stock histórico del producto con el stock por tallas activas e inactivas. El segundo enumera detalles de venta, compra o pedido cuya variante falta o pertenece a otro producto. Conservar ambos resultados junto con la identificación del respaldo. Los dos archivos históricos contienen instrucciones de recreación del esquema y se ensayan en contenedores desechables independientes de cualquier servidor operativo.

En MySQL 8.4, `database/historico/exportacion_historica.sql` registró 737 unidades en productos y 982 al sumar las tallas activas. Seis productos presentaron diferencias de stock y seis tenían pedidos abiertos sin una ubicación de talla válida. Las categorías pueden solaparse. `database/historico/base_demostracion_historica.sql` registró 439 unidades en 30 productos sin variantes. Estos resultados describen los archivos del repositorio y sirven de referencia para comparar el esquema restaurado de producción.

Revisar primero los saldos negativos, tallas ambiguas o inactivas con saldo, pedidos abiertos sin ubicación y diferencias entre producto y variantes. Mantener esos casos fuera de la venta hasta confirmar las unidades por talla. Validar el segundo resultado incluso cuando el primer resultado marque un producto como candidato. Una talla histórica numérica con stock no negativo puede pasar a variante si no existe ninguna talla anterior ni una reserva o referencia histórica incompatible. Las tallas con formatos compuestos o etiquetas no numéricas requieren revisión manual.

Para ensayar una materialización, aplicar primero las migraciones de costos y reservas. Con las escrituras pausadas, introducir el ID, la talla y la cantidad revisados en la misma sesión. Ejecutar en modo por lotes sin `--force` para que un error interrumpa el archivo antes del `COMMIT`. Este ejemplo usa un producto de demostración.

```bash
{
  printf '%s\n' "SET @conciliacion_producto=1, @conciliacion_talla='42', @conciliacion_stock=15;"
  cat database/materializar_talla_historica.sql
} | mysql --defaults-extra-file=/ruta/privada.cnf --batch base_de_ensayo
```

Una fila de salida identifica la variante creada. Una salida sin filas indica que la aprobación no coincide o el producto tiene un bloqueo. El traslado preserva el stock total, el costo conocido y las referencias existentes. Los dos movimientos registran la salida de la ubicación histórica y la entrada a la variante. Ejecutar de nuevo el informe antes de continuar con la migración. `pwsh -File backend/NobleStep.Api.Tests/Verificar-ConciliacionMySql.ps1` compara ambos SQL y ensaya la materialización en MySQL 8.4.

## Configuración y rotación

### Entorno separado con MySQL 8.4

Preparar un archivo de entorno fuera del repositorio con credenciales exclusivas de ensayo, `NOBLESTEP_API_BIND_PORT=15090`, orígenes del frontend de ensayo y un buzón controlado. Usar los archivos Compose con `docker compose --env-file <archivo> -p noblestep-ensayo -f docker-compose.prod.yml -f docker-compose.ensayo.yml config --quiet`. Con los mismos argumentos, iniciar primero `up -d db`, restaurar una copia autorizada o cargar los datos de demostración y aplicar las migraciones. Iniciar la API con `up -d api` una vez migrada la base. Los contenedores, volúmenes y red de ensayo tienen nombres propios. El Compose base conserva la versión de MySQL del despliegue actual hasta que se ensaye el cambio sobre la copia protegida.

Configurar `NOBLESTEP_DB_CONNECTION`, `NOBLESTEP_JWT_SECRET` y, si se emplean, `NOBLESTEP_API_TOKEN` y `NOBLESTEP_SMTP_PASSWORD` fuera del repositorio. Docker Compose puede leer un archivo de entorno externo mediante `--env-file`. La configuración versionada contiene campos vacíos para los secretos.

Para habilitar las cabeceras reenviadas, declarar `Proxy__TrustedAddress` con la IP exacta del proxy inmediato que llega a la API. Verificar desde dos clientes distintos que cada uno recibe su propio cupo del limitador antes de abrir el acceso público.

Tras aplicar la migración de atención y configurar el correo, habilitar el trabajador con `Atencion__EnviarNotificaciones=true`. Comprobar desde la bandeja que un acuse de prueba pase a enviado.

Configurar las zonas de envío desde el panel antes de habilitar compras públicas. Para ofrecer Yape y transferencia, configurar `Checkout__YapeTelefono` y `Checkout__TransferenciaCuenta` con los datos reales del negocio. En producción, los métodos sin datos configurados quedan deshabilitados.

Las cotizaciones viven 15 minutos. Configurar `DataProtection__KeysPath` en un directorio persistente, privado y accesible para la API para que las cotizaciones sigan vigentes al reiniciar. Si hay réplicas, todas deben usar el mismo almacén de claves.

## Respaldo y recuperación

Ejecutar `docker/deploy/4_backup.sh` en el servidor con `NOBLESTEP_BACKUP_RECIPIENT` (huella de la clave pública GPG) y `NOBLESTEP_BACKUP_MYSQL_CONFIG` (archivo privado de cliente MySQL). Configurar el programador del servidor para la frecuencia acordada y mantener una copia externa cifrada. La clave privada para restaurar debe conservarse fuera del servidor de la API.

Para ensayar la restauración, crear una base vacía en una instancia aislada y ejecutar `gpg --decrypt respaldo.sql.gz.gpg | gzip -dc | mysql --defaults-extra-file=/ruta/privada.cnf base_de_ensayo` con `pipefail`. Conciliar recuentos, totales y huellas de comprobantes. El respaldo MySQL incluye las evidencias de pago y documentos fiscales guardados como binarios. Respaldar aparte la configuración, las claves de Data Protection y cualquier archivo retenido fuera de MySQL.

El script de verificación MySQL admite `-RespaldoCifrado`. Genera una clave GPG temporal, ejecuta el script de respaldo y restaura en una segunda base dentro del contenedor de demostración. Requiere Bash, GPG y gzip. En Windows, `NOBLESTEP_SMOKE_BASH` puede apuntar al ejecutable de Git Bash. La restauración en un entorno separado con la configuración, claves y archivos privados de producción se ensaya antes de publicar.

## Verificación local

Desde la raíz, compilar la API en `Debug` con `dotnet build backend/NobleStep.Api.csproj`, ejecutar las pruebas .NET y luego `pwsh -File backend/NobleStep.Api.Tests/Verificar-ConcurrenciaMySql.ps1`. El script usa un contenedor desechable y prepara una segunda base para validar la restauración. CI ejecuta el ensayo de MySQL con `-RespaldoCifrado` antes de generar el artefacto de la API.

Para verificar la recarga del checkout, compilar la tienda en desarrollo desde `frontend` con `npx ng build ecommerce --configuration development --output-path .angular/smoke/ecommerce`. Instalar Playwright en un directorio temporal, indicar el directorio de su módulo mediante `NOBLESTEP_PLAYWRIGHT` y ejecutar el mismo script con `-RecargaCheckout`. La prueba usa Chrome instalado y una tienda local conectada a la API de ensayo.

Para probar una compra contraentrega hasta el cobro, compilar también el panel con `npx ng build noblestep-web --configuration development --output-path .angular/smoke/admin` y ejecutar el script con `-CompraContraentrega`. Chrome usa un ancho móvil para el checkout y abre el panel en un contexto de escritorio separado. El ensayo comprueba el rechazo de entrega antes del cobro y concilia el importe registrado en MySQL.

Con las mismas compilaciones, ejecutar `-PagosAdelantados` para ensayar Yape, transferencia y seguimiento de invitado. El checkout con comprobante usa `POST /api/ecommerce/orders/with-evidence` con `multipart/form-data`, un campo `pedido` en JSON, un archivo `archivo` y la cabecera `Idempotency-Key`. El pedido y la evidencia se guardan juntos. La prueba configura un buzón de ensayo en el puerto de la API más dos y comprueba el correo y el enlace sin enviar nada a un proveedor externo. Para verificar la entrega a un buzón externo, repetir en el entorno separado con la configuración de correo del negocio.

El recorrido de transferencia usa una cuenta recién creada. Tras el rechazo administrativo, el cliente consulta el motivo en **Mi cuenta** y envía un nuevo archivo. El recorrido de Yape como invitado hace lo mismo desde el enlace privado de seguimiento. Al canjear el enlace, la tienda conserva en memoria un acceso de 15 minutos para listar y presentar comprobantes del pedido. Para repetir el acceso tras recargar o cerrar el seguimiento, se solicita un enlace nuevo. El ensayo comprueba que en cada pedido se conserva la evidencia rechazada y el vencimiento original, y se registra un único cobro. También comprueba que el acceso de invitado se rechaza en otros pedidos y rutas internas.

Las pantallas de pedidos del panel, Mi cuenta y seguimiento de invitado consultan el estado cada 15 segundos y al recuperar el foco. El seguimiento permite además actualizar manualmente. Su consulta usa el acceso temporal del pedido y termina cuando vence ese acceso. La actualización de la lista conserva la página del panel y los formularios de comprobantes del cliente. El catálogo devuelve el código almacenado en `productos.codigo` y filtra por el precio efectivo de oferta. Los pedidos anteriores conservan sus referencias históricas.

Aplicar `20261130_verificacion_checkout.sql` antes de actualizar la API. Para confirmar una compra de invitado se solicita un código por correo, válido por 10 minutos. Se admiten cinco intentos y hasta tres envíos por ventana de 10 minutos, con un minuto entre envíos. La verificación concede una autorización de 10 minutos, ligada al correo y a un único pedido. Se consume junto con la reserva en MySQL y las solicitudes idempotentes conservan la regla de reintento. Ambos endpoints de compra aplican esta condición, por lo que la API y la tienda deben publicarse coordinadamente. El ensayo envía correos a un receptor local usando la integración de correo de la API.

La migración de sesiones conserva las cuentas e invalida los JWT previos que no incluyen la versión de sesión. Probar login, renovación y cierre con ambos tipos de cuenta. El seguimiento de invitados usa `App__FrontendUrl` y el proveedor de correo. Verificar el acuse de un enlace de prueba y confirmar que acepta un solo uso.

Identificar qué valores del historial se usaron realmente. Rotarlos en sus proveedores, actualizar los servicios y verificar la conexión y el envío de correo. Cambiar la clave de firma invalida JWT previos. Revocar también los tokens de renovación persistidos durante el corte para impedir que una sesión anterior se renueve.


## Migraciones de continuación

Aplicar en orden los archivos `20261201_*` y `20261202_consultas_pedidos.sql` antes de actualizar esta API. Añaden evidencias de reembolso, ajustes físicos, programación/colas de pedidos y familias/correos de identidad, además del índice de paginación. Los ALTER no deben repetirse ciegamente: inspeccionar columnas/índices y registrar lo aplicado. Las instalaciones nuevas ya recorren el conjunto completo con `instalar.sh`; una base con datos requiere respaldo e inspección según esta guía.

La migración de sesiones compara hashes como binarios para admitir cotejamientos distintos de las tablas antiguas. Las sesiones antiguas se acotan al nuevo plazo; en el corte de producción también hay que rotar la clave y revocar familias/versiones según la guía de seguridad. La copia manual local se actualizó tras respaldo y conciliación, sin cambiar recuentos, stock ni importes. Esto no sustituye un ensayo con datos de producción.
