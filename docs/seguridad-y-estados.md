# Estados secundarios y revisión de seguridad

Trabajo del 1 de diciembre de 2026, en hora de Lima. Las comprobaciones se realizan sobre una instancia desechable de MySQL y correos de ensayo, sin cambiar datos de producción.

## 3. Estados secundarios

- Perfil: cancelar restaura los datos guardados; un fallo conserva el borrador y permite reintentar. El guardado tiene un estado independiente de la actualización periódica de pedidos. Los campos respetan sus límites y permiten borrar el teléfono opcional.
- Detalle de pedidos: las acciones de detalle y seguimiento muestran información privada del pedido, sus líneas, talla, envío y total. Los estados incluyen vencimiento, devolución e incidencia. Una respuesta tardía de una constancia anterior no reemplaza el contenido de otro pedido.
- Recuperación: error dentro del formulario, confirmación genérica sin revelar cuentas existentes, diálogo con foco controlado y enlace retirado de la URL al cargarlo. Las contraseñas conservan los espacios elegidos por el usuario. Se rechazan enlaces inválidos, vencidos y utilizados; la actualización invalida acceso y renovación anteriores.
- Consulta DNI/RUC: tiempo máximo de ocho segundos, respuesta de indisponibilidad ante proveedor caído o JSON inválido y opción de completar los datos manualmente. No se envía un documento al proveedor cuando falta su credencial. El formulario evita solicitudes duplicadas y que Enter en la consulta dispare la venta.
- Documentos fiscales externos: validación del PDF y del tamaño antes de enviar; error persistente dentro del formulario, campos conservados y bloqueo de envío duplicado. La confirmación se muestra después de guardar. La descarga sigue privada y como archivo adjunto.
- Los errores de perfil, consulta, recuperación y documento se incluyen en la revisión de accesibilidad del recorrido de navegador. Las pruebas de fallo de interfaz interceptan una respuesta 503; las respuestas inválidas del proveedor también se prueban en el controlador real con un transporte HTTP simulado.

## 6. Seguridad y dependencias

### Permisos y credenciales

La API y las rutas del panel distinguen administración y venta. El vendedor conserva catálogo, categorías, clientes y sus ventas. Compras, proveedores, reportes generales/costos, tablero administrativo, usuarios, configuración y pedidos web requieren administración. La consulta y constancia de una venta ajena devuelven 404 al vendedor. Las modificaciones administrativas se rechazan aunque se invoquen directamente por HTTP. La interfaz oculta accesos que el rol no tiene.

Las nuevas contraseñas y los restablecimientos exigen 12 caracteres como mínimo y 72 bytes UTF-8 como máximo, conforme al límite de BCrypt. Esto no cambia contraseñas históricas ni impide iniciar sesión con ellas; deben renovarse antes de operar en producción. Un campo de contraseña vacío al editar un usuario conserva la anterior.

La renovación de tokens consume el hash anterior mediante una actualización condicional atómica en MySQL. Dos solicitudes concurrentes producen un éxito y un rechazo. El cliente web comparte la renovación en curso para no competir consigo mismo. La recuperación usa control de concurrencia sobre el hash del enlace: dos restablecimientos simultáneos no pueden confirmarse ambos.

Seguimiento de invitados y recuperación tienen presupuestos independientes de solicitudes. Se corrigió la reutilización de la política `forgot-password` por el seguimiento, que podía impedir solicitar un nuevo enlace después de consultar pedidos. Los valores máximos se mantienen; las respuestas 429 incluyen un mensaje estable y, cuando corresponde, `Retry-After`.

### Dependencias: evidencia y alcance

| Comprobación | Resultado |
|---|---|
| npm, incluidas herramientas de desarrollo | Sin altas ni críticas después de la corrección. Dos avisos moderados corresponden a ExcelJS/UUID y a un mismo advisory transitivo. |
| Angular | Se mantiene 22.3.0; constructores migrados de `@angular-devkit/build-angular` a `@angular/build`. Se retiran dependencias de Webpack/proxy que no utiliza esta construcción. |
| Terser | Versión fijada en 5.51.4 mediante override de parche. |
| NuGet | Restauración renovada y consulta de vulnerabilidades directas/transitivas completadas sin incidencias conocidas informadas. |
| CI | npm comprueba también desarrollo; NuGet audita transitivas y hace fallar las incidencias altas/críticas conocidas. |

Los avisos corregidos se contrastaron con [el advisory de http-proxy-middleware](https://github.com/advisories/GHSA-hvp5-3mrg-q5hg) y [el de Terser](https://github.com/advisories/GHSA-6jpm-p5cq-9q44).

El aviso pendiente de [UUID afecta v3/v5/v6 cuando se proporciona un buffer](https://github.com/advisories/GHSA-w5hq-g745-h8pq). En ExcelJS 4.4.0 la referencia encontrada en `lib/xlsx/xform/sheet/cf-ext/cf-rule-ext-xform.js` importa `v4` y llama `uuidv4()` sin buffer. NobleStep genera archivos nuevos y no ofrece importación de XLSX. Por estas condiciones, el advisory no resulta aplicable al recorrido de exportación actual. Esto es una evaluación acotada a esta versión y uso; npm continúa mostrándolo. No se aplicó el downgrade forzado sugerido por npm ni se presentó el árbol como libre de todo aviso. Reevaluar al cambiar ExcelJS o habilitar importaciones.

### Secretos y protección de páginas

- `.env` se conserva localmente y queda fuera del seguimiento de Git. `.env.example` solo contiene nombres de variables con valores vacíos.
- `tools/check_secrets.py` revisa archivos publicables y reporta ubicación/tipo sin imprimir valores. Detecta credenciales en configuración y formatos concretos de tokens/claves; no sustituye un análisis completo del historial ni garantiza detectar todo secreto.
- El historial conserva configuraciones antiguas con valores de credenciales. Se deben considerar expuestas hasta confirmar su revocación en los servicios correspondientes.
- Los HTML incluyen `no-referrer`, y las configuraciones de Vercel añaden esa política, protección contra interpretación de contenido y contra marcos. Estas configuraciones todavía deben verificarse en las respuestas del alojamiento real al publicar.

### Rotación externa pendiente

La copia actual no contiene credenciales reales activas de los proveedores en su configuración. Falta identificar y acceder a los servicios publicados para completar la rotación. No debe interpretarse esta revisión local como confirmación de que las claves antiguas ya fueron revocadas.

Secuencia operativa preparada:

1. Identificar el servicio de API, cuenta de correo/Resend/SMTP, proveedor DNI/RUC, usuarios MySQL y administrador de secretos.
2. Conservar un respaldo protegido y preparar la ventana de mantenimiento.
3. Emitir nuevas credenciales de correo y consulta; introducirlas en el administrador de secretos. Validar el servicio correspondiente y revocar las anteriores.
4. Generar una clave JWT aleatoria independiente para producción; actualizar `NOBLESTEP_JWT_SECRET` (o su variable de Compose `JWT_SECRET_KEY`).
5. Invalidar las sesiones persistidas, además de cambiar la clave. Cambiar solo JWT no revoca por sí mismo los refresh tokens.
6. Cambiar las contraseñas reales de los usuarios MySQL utilizados por la API y actualizar la conexión de forma coordinada, conservando los datos.
7. Reiniciar/promover API y frontends compatibles; comprobar acceso, renovación, recuperación, correo, documentos y conexión de base. Los tokens anteriores deben rechazarse.
8. Registrar fecha, responsable y comprobaciones, sin incluir valores de secretos. Los accesos de demostración deben retirarse o cambiarse antes de producción.

La invalidación del paso 5 puede hacerse en la base seleccionada durante la ventana, tras revisar y respaldar sus datos:

```sql
START TRANSACTION;
UPDATE usuarios
SET version_sesion = version_sesion + 1,
    hash_token_refresco = NULL, expiracion_token_refresco = NULL;
UPDATE clientes_ecommerce
SET version_sesion = version_sesion + 1,
    hash_token_refresco = NULL, expiracion_token_refresco = NULL,
    token_recuperacion = NULL, expiracion_recuperacion = NULL;
COMMIT;
```

Este procedimiento no se ha ejecutado sobre producción. La rotación externa requiere los servicios y accesos operativos; no enviar secretos por el chat.

### Sesiones de navegador: continuación

Ambos frontends mantienen el JWT únicamente en memoria y eliminan las claves antiguas de `localStorage` y `sessionStorage`. Antes de activar las rutas restauran la sesión desde la API. La renovación viaja en una cookie HttpOnly distinta para personal y clientes; no se devuelve su secreto al JavaScript del navegador. Los clientes explícitos de la API que no usan `Origin` ni cookies conservan el contrato Bearer para compatibilidad.

En producción las cookies llevan `Secure`, `SameSite=None`, prefijo `__Host-`, `Path=/` y ningún `Domain`. Desarrollo local permite HTTP únicamente con nombres distintos sin prefijo seguro. Las operaciones de login, registro y renovación desde navegador requieren origen exacto permitido, cabecera de navegador y token antiforgery de ASP.NET Core. El token CSRF se obtiene con `GET /api/auth/session/csrf` o su equivalente de ecommerce y se conserva en memoria. Se usa [la API oficial de antiforgery](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.antiforgery.iantiforgery?view=aspnetcore-10.0).

El acceso dura como máximo 15 minutos. La ventana de renovación administrativa vence 8 horas después del login; la de clientes, a los 30 días. Rotar no extiende estas fechas. `POST /api/auth/session/logout` y su equivalente de ecommerce revocan mediante cookie y CSRF sin depender de un JWT todavía vigente. La revocación invalida también los accesos de esa cuenta mediante la versión de sesión. Esta etapa mantiene el modelo existente de una renovación activa por cuenta, no múltiples sesiones independientes.

Para publicar: API y frontends necesitan HTTPS, orígenes exactos y claves de Data Protection persistentes. Los navegadores pueden bloquear cookies de terceros cuando la API y la web están en sitios distintos: usar dominios propios bajo el mismo sitio o un proxy del mismo origen, y verificar los dominios reales. No se ha certificado una combinación de hosting externa. Un corte de conexión puede impedir la revocación del servidor: hay que reintentar al recuperar la conectividad.

### Trabajo de sesiones que sigue abierto

Queda introducir familias persistentes con historial de tokens consumidos y revocación al detectar reutilización. La rotación atómica actual rechaza el token anterior, pero no revoca automáticamente al sucesor ante una repetición. También queda coordinar renovación entre pestañas antes de habilitar esa revocación estricta, para evitar cierres de sesión por carreras legítimas. La rotación de credenciales externas continúa pendiente. Estos puntos impiden declarar terminada toda la etapa de identidad del MVP.

## Repetir la verificación

```powershell
python -m unittest discover -s tools -p "test_*.py"
python tools/check_secrets.py
dotnet restore backend/NobleStep.Api.sln --force-evaluate
dotnet test backend/NobleStep.Api.Tests/NobleStep.Api.Tests.csproj
dotnet list backend/NobleStep.Api.sln package --vulnerable --include-transitive
npm audit --audit-level=high --prefix frontend
```

Después de construir ambos frontends en `.angular/smoke` según `diseno-interfaz.md`:

```powershell
$env:NOBLESTEP_SMOKE_A11Y = '1'
$env:NOBLESTEP_SMOKE_ESTADOS = '1'
./backend/NobleStep.Api.Tests/Verificar-ConcurrenciaMySql.ps1 -PuertoApi 15084 -PagosAdelantados
```

El recorrido de seguridad solo se activa dentro del ensayo desechable; incluye perfil, error de proveedor, documentos privados, matriz de permisos, renovación simultánea y recuperación mediante el buzón local. Capturas de estados: `frontend/.angular/review-states`, fuera del control de versiones.


## Evidencia de la entrega anterior

- 62 pruebas del backend y 3 pruebas del control de secretos aprobadas.
- Compilaciones de producción de ambos frontends aprobadas, sin avisos de compilación. El panel permanece bajo 600 kB iniciales y la tienda bajo 500 kB.
- Ensayo completo aprobado con MySQL real y Chrome, incluido perfil móvil sin desbordamiento interno, error de consulta con datos manuales, documentos privados, concurrencia de refresh administrativo y de cliente, revocación después del restablecimiento y carrera sobre un enlace de un uso.
- Comprobaciones graves/críticas de axe aprobadas también en los estados de error y recuperación capturados en `.angular/review-states`.
- Auditoría final npm: 0 altas, 0 críticas, 2 avisos moderados transitivos descritos arriba. NuGet consultado tras restauración renovada, sin vulnerabilidades conocidas informadas.
- Control de archivos publicables: 0 hallazgos; las credenciales del historial y su rotación externa continúan pendientes.

Las pruebas de navegador no sustituyen la revisión manual con lector de pantalla o en dispositivos físicos. La nueva configuración de CI necesita confirmarse en el proveedor al subir estos cambios.


## Evidencia de continuación: sesiones de navegador

- 71 pruebas backend aprobadas, incluidas cookies seguras de producción y orígenes exactos; 3 pruebas del detector de secretos aprobadas y 0 hallazgos en archivos publicables.
- Compilación de producción aprobada: panel 588,27 kB iniciales y tienda 441,97 kB, dentro de los presupuestos vigentes y sin avisos de compilación.
- Ensayo completo aprobado con Chrome y MySQL desechable: HttpOnly, ausencia de tokens en almacenamiento web, restauración al recargar, CSRF ausente/inválido, rechazo de origen ajeno y logout sin Authorization que invalida acceso y renovación.
- También pasan permisos, perfil, recuperación, documentos privados, concurrencia, compras Yape/transferencia, conciliación de cobros y restauración de respaldo. Las comprobaciones de accesibilidad del recorrido permanecen aprobadas.
- El ensayo ya no inyecta sesiones en sessionStorage: inicia sesión por la interfaz e inspecciona el transporte de red. Respeta el límite de login esperando su ventana; no se han relajado los límites para aprobar las pruebas.
- API manual reiniciada sobre la base existente; panel 4200, tienda 4201 y disponibilidad MySQL responden 200. Cuentas de demostración verificadas sin modificar contraseñas ni reiniciar datos. La clave JWT local cambió al reiniciar: volver a iniciar sesión.

Siguiente entrega: familias persistentes y coordinación entre pestañas. Publicación aún condicionada a esto, la rotación externa y la verificación de HTTPS/cookies en los dominios reales.


## Continuación del 2 de diciembre

El estado de familias, colas, arquitectura, imágenes y operación se actualiza en `estado-mvp.md` y las guías enlazadas. Las familias persistentes y Web Locks ya están implementados y probados; las menciones anteriores a esas tareas como pendientes describen entregas previas. Última batería: 97 pruebas backend y 3 de secretos; recorridos MySQL/Chrome ampliados y restauración cifrada aprobados. La rotación externa sigue sin ejecutar.
