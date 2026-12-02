# Estado verificable del MVP — 2 de diciembre de 2026

El sistema sigue como piloto local. No se ha publicado ni modificado producción. El propietario confirmó que aún faltan datos reales del negocio. Las URLs y servicios publicados todavía deben identificarse; nunca incluir claves en este documento.

Estados: **Local** = implementado y con evidencia local; **Parcial** = quedan requisitos; **Externo** = requiere datos/accesos o validación operativa. Una compilación o una prueba local no cierran producción.

| Nº del inventario | Requisito | Estado actual |
|---|---|---|
| 1 | Familias y reutilización | Local: historial hash, revocación de familia, SQL aditivo y pruebas. |
| 2 | Pestañas | Local: Web Locks; probado en Chrome, otros navegadores por validar. |
| 3 | Vencimiento y dispositivos | Local: JWT limitado por fecha absoluta, familias independientes por login. |
| 4 | Permisos completos | Parcial: vendedor con ventas propias; falta asignación y cobro contraentrega por vendedor. |
| 5 | Límites IP/identidad | Local: ambos, hashes de identidad y memoria acotada; proxy real por validar. |
| 6 | Rotación externa | En curso / próximamente: identificar proveedores (correo, DNI/RUC), emitir/revocar claves y verificar servicio. |
| 7 | Cuentas reales | Externo: retirar demo/cambiar contraseñas en publicación. |
| 8 | HTTPS/cookies/dominios | Externo: configuración del hosting y prueba desde URLs reales. |
| 9 | Monolito modular | Parcial: cuatro ensamblados y dos verticales; quedan controladores históricos con reglas/EF. |
| 10 | Pruebas de arquitectura | Parcial: dependencias de capas protegidas; extender prohibición a controladores heredados. |
| 11 | Inventario por variante | Local: ajuste físico transaccional e idempotente; compatibilidad heredada sin variantes retirada en ventas, pedidos web y compras. |
| 12 | Conciliación histórica | Externo: revisar saldos/tallas y aplicar conversión aprobada sobre copia real. |
| 13 | Estados de pedidos | Local: confirmación y preparación separadas; EnProceso se admite como origen histórico. |
| 14 | Contraentrega programada | Local: fecha obligatoria, hasta siete días y reserva hasta 24 horas después. |
| 15 | Alerta 48 horas | Local: pedidos pagados pendientes de preparación y contadores operativos. |
| 16 | Notificaciones persistentes | Parcial: pedidos, estados, vencimiento, bienvenida y recuperación; recuperación cifrada y descarte de enlaces reemplazados. Quedan por unificar en la cola los códigos de checkout y enlaces de invitado, que aún usan envío directo con tratamiento de fallos. Requiere proveedor y claves persistentes al publicar. |
| 17 | Imágenes | Local: decodificación/recodificación real, límites y prueba nativa Linux. |
| 18 | Evidencia de reembolso | Local: API privada, interfaz y recorrido completo de cancelación/reembolso, error 503, descarga y duplicado. |
| 19 | Venta única web | Local: fuente única consolidada (`VentasConsolidadasQuery`) alineada entre reportes y panel de control sin duplicar stock ni reportes. |
| 20 | Errores/OpenAPI | Parcial: nuevos casos con códigos; homogeneizar contratos históricos. |
| 21 | UTC histórico | Pendiente: revisar semántica por columna y ensayar conversión; no se desplazan todos los datos automáticamente. |
| 22 | Identidad del negocio | Externo: razón social/RUC/contacto/horarios confirmados como faltantes. |
| 23 | Catálogo/fotos/medidas | Externo: material real aprobado y revisión de datos. |
| 24 | Tarifas/cobertura/cuentas | Externo: configurar valores reales y validar con el negocio. |
| 25 | Correo real y DNI/RUC | En curso / próximamente: selección de proveedor real y adquisición de credenciales/tokens pendientes; ensayos locales usan buzón aislado. |
| 26 | Operación de atención | Parcial: bandeja/reintentos implementados; responsables, plazos y procedimiento por definir. |
| 27 | Políticas y retención | Externo: revisión de textos y operación reales. |
| 28 | Costos/reportes reales | Externo: completar costos desconocidos y conciliar datos del negocio. |
| 29 | Versión publicada | Externo: identificar commits/artefactos y referencias remotas autorizadas. |
| 30 | Migración copia real | Externo: las migraciones nuevas se ensayan en MySQL desechable; falta copia protegida real. |
| 31 | CI remoto | Parcial: pipeline configurado; falta ejecución en el proveedor. |
| 32 | Construcción/licencias | Parcial: paquetes frontend fijados, inventario de versiones/licencias y Docker compilado; falta revisión de licencias no declaradas y promoción de artefactos en hosting. Node local/CI permanece en 22.22.3, no se declara migrado a Node 24. |
| 33 | Matriz de aceptación | Parcial: nuevas pruebas de sesiones, estados, imágenes, ajuste, paginación; falta completar todos los escenarios y fallos del plan. |
| 34 | Capacidad | Local: 20 usuarios, 1.030 productos y 10.000 pedidos; objetivo local alcanzado tras paginación. Falta carga sostenida en infraestructura comparable a producción. |
| 35 | Validación humana | Externo: usuarios reales, lector de pantalla, Safari y dispositivos físicos. |
| 36 | Infraestructura final | Parcial: Docker sin root, MySQL aislado y claves persistentes preparados; validar servidor real y permisos de volúmenes. |
| 37 | Monitoreo | Parcial: endpoint administrativo de colas/reservas/pedidos y estado de backup; falta recolector y alertas del servidor. |
| 38 | Backups operativos | Parcial: cifrado, checksum, copia verificada y timer horario preparados; instalar, retención externa de 30 días y vigilancia pendientes. |
| 39 | Recuperación completa | Parcial: base/documentos restaurados y comparados localmente; falta ensayo real con configuración/claves y medir RPO 1h/RTO 4h. |
| 40 | Documentación | Parcial: guías actualizadas; completar manual de explotación con datos definitivos. |
| 41 | Publicación/reversión | Externo: ventana, respaldo final, despliegue coordinado y verificación. |
| 42 | Cierre | Externo: observación de 72 horas, limitaciones aceptadas y etiqueta de entrega. |

## Evidencia local

- Pruebas backend: 96 aprobadas antes de la última integración de navegador.
- Arquitectura con Domain/Application/Infrastructure/API; reglas de inventario probadas sin HTTP.
- Capacidad: 800 lecturas con 20 usuarios, P95 global 251,58 ms; bandeja 258,71 ms (antes 4.130,4 ms). Veinte ajustes físicos independientes, P95 650,46 ms. Cero errores/429. Medición local breve, no certificación del hosting.
- Recodificación real validada dentro de Linux como usuario sin privilegios.
- Dependencias revisadas: npm 0 altas/críticas y 2 avisos moderados conocidos; NuGet sin paquetes vulnerables informados en API/tests/capas.
- Inventario de licencias npm identifica una licencia no declarada (`buffers` 0.1.1); revisar su licencia de origen antes de declarar cerrado el requisito.

Ver `arquitectura-modular.md`, `sesiones-persistentes.md`, `pedidos-operacion.md`, `archivos-operacion.md` y `capacidad-local.md` para mecanismos y límites. La evidencia final de los recorridos ampliados se registra al terminar su ejecución.


## Cierre de verificación local de esta entrega

- **97 pruebas backend** y **3 pruebas del detector de secretos** aprobadas. Escaneo: cero hallazgos en archivos publicables.
- Chrome/MySQL, pagos adelantados: Yape, transferencia, idempotencia, privacidad, recuperación, familias de sesión con reutilización, dos pestañas, PDF privado, ajuste físico, reembolso desde interfaz con evidencia y rechazo de duplicado. Aprobado.
- Carrera HTTP real sobre todos los administradores: queda exactamente uno activo y se impide desactivarlo o cambiarle el rol por otra ruta. Aprobado; solo base desechable.
- Chrome/MySQL, contraentrega: Confirmado con fecha, EnPreparacion, Enviado y cobro/entrega; un cobro de S/59 conciliado. Aprobado.
- Respaldo cifrado GPG restaurado en otra base; recuentos, ventas, cobros y huellas de archivos privados coinciden. Aprobado. No mide el RTO/RPO de producción.
- Frontends de producción sin avisos de compilación: panel 588,71 kB iniciales, tienda 442,36 kB. El diálogo de reembolso se corrigió para actualizar el estado después de la respuesta asíncrona; su compilación final y recorrido aislado quedan verificados.
- Imagen Docker Linux construida como usuario `app`; recodificador real ejecutado dentro de Linux con dimensiones preservadas y contenido añadido eliminado. Compose validado con plantilla vacía, API con capacidades eliminadas y sin nuevos privilegios.
- Base manual respaldada y migrada con las seis migraciones nuevas, conservando recuentos, existencias e importes. API integrada y ambos frontends responden 200; cuentas demo comprobadas. El buzón local está disponible en 8026. Volver a iniciar sesión por la rotación de la clave JWT local.

La configuración de respaldos externos, los datos del negocio y la publicación permanecen sin ejecutar. El propietario confirmó que todavía faltan los datos reales del negocio. Las tareas marcadas Parcial/Pendiente en la tabla continúan abiertas, incluidas extracción del código heredado, retiro del stock sin variante, asignación del vendedor, registro comercial web y conversión histórica de fechas.
