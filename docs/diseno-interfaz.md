# Rediseño de NobleStep

Entrega local del 1 de diciembre de 2026. Conserva Angular 22 y los contratos comerciales de pedidos, reservas y pagos. Los filtros del catálogo amplían la API sin cambiar el esquema de MySQL.

## Cambios aplicados

1. Sistema visual compartido en `frontend/shared`: Inter local, colores grafito/coral, fondo cálido, botones, estados de foco, campos, paneles y diálogos. Iconos locales con licencia MIT y tipografía con licencia OFL. Se conserva la preferencia de tema guardada; el panel inicia en claro cuando no existe una preferencia.
2. Inicio con una campaña estática, categorías obtenidas del servidor y productos destacados. Fotografías de muestra identificadas como referenciales; sus fuentes están en `frontend/projects/ecommerce/public/demo/README.md`.
3. Catálogo con filtros reales por categoría, marca, talla disponible y precio efectivo. Ordenación global antes de paginar. Búsqueda, filtros, orden y página quedan en la URL y se recuperan al volver del producto. En móvil los filtros se despliegan dentro de la página.
4. Producto con precio, referencia, selección de talla, disponibilidad, cantidad y acción principal claras. Se eliminaron la galería simulada y el contacto con un teléfono ficticio. La fotografía propia se utiliza cuando existe. No se inventa una guía de medidas.
5. Checkout de tres pasos: contacto y verificación, entrega y cotización, comprobante fiscal solicitado y pago. Conserva el carrito frente a errores. Un cambio de líneas, precio, zona o envío exige revisar otra vez la cotización. Yape y transferencia conservan la revisión administrativa del comprobante.
6. Formularios administrativos para cambios de estado, programación del despacho, recepción de devoluciones, cobro, rechazo y reembolso. Los errores permanecen dentro del diálogo y conservan los datos. El foco se mantiene dentro y vuelve al control de origen al cerrar. No quedan llamadas a `prompt` en los frontends.
7. Ajuste de inventario con existencia final y motivo explícitos, validación de enteros y recuperación tras fallos. El formulario permite existencia cero y no interpreta un reembolso como reposición.
8. Estilo compartido aplicado a la administración y a las pantallas auxiliares de tienda. Contacto mantiene el número real de solicitud. Se retiraron tarjetas, envío gratuito ficticio y promesas de soporte que la operación no garantiza.
9. Prueba de navegador adaptada al nuevo checkout; comprobaciones responsive, accesibilidad, conservación de filtros, sincronización de precio/stock y recuperación del formulario de cobro. Playwright y axe-core están fijados como dependencias de desarrollo. CI incluye un trabajo de navegador y conserva capturas como artefacto.

## Validación realizada

- 50 pruebas del backend aprobadas.
- Compilación de producción de administración y tienda aprobada.
- MySQL real: instalación, reintentos, reservas, concurrencia sobre la última unidad, consultas con precio de oferta y revocación de sesión.
- Chrome: compra móvil de invitado con Yape y de cliente registrado con transferencia; rechazo y nueva presentación de comprobantes; verificación administrativa y seguimiento privado de invitado.
- Chrome: compra contraentrega, programación, despacho y cobro al entregar, con un único cobro persistido.
- Inicio y catálogo en anchos 320, 390 y 1440; regreso del producto con filtros conservados.
- axe-core sin hallazgos graves o críticos en las pantallas revisadas: inicio, catálogo, producto, pasos de checkout, listado de pedidos y diálogo de cobro. Esto no constituye certificación completa WCAG ni revisión de todas las pantallas.
- Un importe incorrecto devuelve conflicto, conserva referencia e importe y permite corregirlos; diez pulsaciones de Tab permanecen dentro del diálogo.
- Respaldo cifrado y restauración en base desechable: recuentos, ventas, cobros y archivo privado coincidentes.

Las pruebas utilizan bases desechables. No sustituyen ni reinician los datos de la instancia manual o de producción. La nueva configuración de CI debe confirmarse en la ejecución del proveedor al subir los cambios.

## Repetir las comprobaciones

Desde `frontend`:

```powershell
npm ci
npx playwright install chrome
npx ng build noblestep-web --configuration development --output-path .angular/smoke/admin
npx ng build ecommerce --configuration development --output-path .angular/smoke/ecommerce
npm run build
npm run build:ecommerce
```

Desde la raíz, con Docker y Chrome disponibles:

```powershell
dotnet build backend/NobleStep.Api.csproj
dotnet test backend/NobleStep.Api.Tests/NobleStep.Api.Tests.csproj
$env:NOBLESTEP_SMOKE_A11Y = '1'
./backend/NobleStep.Api.Tests/Verificar-ConcurrenciaMySql.ps1 -PuertoApi 15084 -PagosAdelantados -RespaldoCifrado
./backend/NobleStep.Api.Tests/Verificar-ConcurrenciaMySql.ps1 -PuertoApi 15094 -CompraContraentrega
```

En Windows, si `bash` no corresponde a Git Bash, indicar su ruta mediante `NOBLESTEP_SMOKE_BASH`. Las capturas se generan en `frontend/.angular/review`, fuera del control de versiones. Los dos recorridos se ejecutan por separado.

## Continuidad del diseño

- Sustituir imágenes referenciales por fotos reales aprobadas y cargar medidas verificadas por marca/modelo.
- Completar identidad legal, cobertura, tarifas y cuentas reales del negocio; revisar también textos y datos antiguos con problemas de codificación. No se modificaron masivamente datos históricos para corregir su apariencia.
- Estados de perfil, recuperación, error de proveedor y documentos externos corregidos y probados; consultar `seguridad-y-estados.md`. Continúa pendiente la revisión manual con lectores de pantalla y dispositivos físicos.
- Revisar con el personal los textos de las confirmaciones compartidas. Productos, tallas, categorías, clientes, proveedores y usuarios ya utilizan el nuevo diálogo; se comprobaron cinco cancelaciones sin enviar DELETE y la restauración del foco.
- Probar con usuarios del negocio y completar revisión manual con lector de pantalla, Safari y dispositivos físicos.
- Auditorías npm y NuGet renovadas. Antes de producción siguen pendientes la rotación externa de credenciales históricas y el trabajo de sesiones detallado en `seguridad-y-estados.md`.

La entrega habilita un piloto local del rediseño. No implica publicación en producción ni cierre de todos los requisitos operativos del MVP.


## Segunda entrega: pantallas secundarias y tamaño del panel

- Revisión de 17 pantallas en 1440 y 390 píxeles: productos, alta de producto, categorías, clientes, proveedores, compras, nueva compra, ventas, nueva venta, reportes, usuarios, atención, contacto, reclamaciones, acceso, privacidad y términos. Las 34 vistas revisadas no presentan hallazgos graves/críticos de axe ni desbordamiento de página. No equivale a revisar todos los estados posibles o certificar WCAG.
- Etiquetas accesibles en controles y filtros, nombres explícitos en acciones con iconos, contraste corregido, encabezados visibles y regiones de tablas navegables con teclado.
- Confirmaciones de eliminación y cambios de estado de usuarios mediante un servicio compartido que utiliza el diálogo existente. Las pruebas cancelan cinco eliminaciones y comprueban que no se envía DELETE ni se pierde el foco.
- Venta presencial sin formulario de tarjeta, QR simulado ni cuentas bancarias ficticias. La comprobación manual de Yape/transferencia exige referencia, importe correcto y declaración del operador. Cambiar el total invalida esa comprobación. La referencia enviada se conserva en auditoría dentro de la transacción de venta y no se duplica al reintentar. No existe integración automática con un banco.
- La referencia opcional de venta mantiene la serialización anterior cuando está ausente, para conservar la compatibilidad de las claves de idempotencia existentes. No requiere una migración de esquema.
- Bootstrap se compila con los componentes que usa la administración; se conservan sus utilidades responsive. El paquete inicial del panel pasó de 630,76 kB a aproximadamente 585 kB, bajo el presupuesto de 600 kB. El estilo de ventas quedó bajo 10 kB. Las compilaciones de ambos frontends terminan sin advertencias.
- ExcelJS utiliza su distribución oficial para navegador, copiada junto a su licencia y cargada desde el propio sitio al exportar. La biblioteca completa sigue ocupando aproximadamente 948 kB y se descarga al solicitar XLSX; no se redujo su funcionalidad ni se ocultó el aviso con una excepción de CommonJS. Se descargó un XLSX y se abrió con ExcelJS comprobando sus filas.
- Identidad del negocio centralizada en `frontend/projects/ecommerce/src/app/config/business.config.ts`. Los datos desconocidos permanecen nulos y no se muestran como reales. El propietario debe aportar razón social, RUC, dirección, teléfono, correo, horario y fotografías aprobadas. Las imágenes referenciales siguen identificadas.

Prueba manual automatizada contra la instancia local, sin crear ventas ni eliminar datos:

```powershell
cd frontend
node tests/secondary-ui.cjs
```

Requiere el panel y la tienda iniciados, Chrome y las dependencias de desarrollo. Usa las cuentas de demostración locales; para otro entorno indicar `NOBLESTEP_UI_ADMIN`, `NOBLESTEP_UI_SHOP`, `NOBLESTEP_UI_USERNAME` y `NOBLESTEP_UI_PASSWORD`. No utilizar cuentas de producción. Genera capturas y hallazgos en `.angular/review-secondary`. Para repetir solo confirmaciones, validación del pago y exportación usar `NOBLESTEP_UI_FUNCTIONAL_ONLY=1`.
