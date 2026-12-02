# Capacidad local

Ejecutar `pwsh -File backend/NobleStep.Api.Tests/Verificar-CapacidadMySql.ps1` tras compilar API aislada en backend/.integration-bin/Debug/net10.0; NOBLESTEP_TEST_API_DIR admite otro output. Usa MySQL 8.4 nuevo con nombre aleatorio, datos de demostración más 1000 productos y 10000 pedidos sintéticos, API local15098 y20usuariosconcurrentes40lecturascadauno. Nunca apunta a la base operativa. El finally detiene exclusivamente API y contenedor creados.

Se mide HTTP incluyendo consumo del cuerpo en catálogo, detalle y bandeja administrativa. No representa compra ni mide correo o almacenamiento externo. Añade una fase de 20 ajustes físicos administrativos independientes, cada uno sobre un producto y una variante sintéticos distintos, con idempotencia y sin reservas. X-Forwarded-For distribuye20IPs de documentación192.0.2.x, aceptadas únicamente porque el proxy de esta API desechable es127.0.0.1. Los límites no se relajan. Resultado JSON en frontend/.angular/capacity/latest.json con p95, estados, errores, datos de infraestructura y muestras. Se informa si p95lectura cumple1000ms; no se convierte esto en certificación de producción. Falta repetir en infraestructura comparable y ensayar carga sostenida con mezcla real de transacciones.

## Resultado ejecutado

20 usuarios;1030productos;10000pedidos;800/800HTTP200;36,94s;p95global2795,66ms. El objetivolectura<1000ms NO se cumplió en este equipo Windows x64,12CPU lógicas,16GiB RAM. No se midieron comandos.

- /shop/products: p95 799.1 ms, 280 solicitudes.
- /shop/products/2: p95 90.9 ms, 20 solicitudes.
- /admin/ecommerce-orders: p95 4130.4 ms, 260 solicitudes.
- /shop/products/5: p95 1143.9 ms, 20 solicitudes.
- /shop/products/8: p95 75.1 ms, 20 solicitudes.
- /shop/products/11: p95 643.0 ms, 20 solicitudes.
- /shop/products/14: p95 351.8 ms, 20 solicitudes.
- /shop/products/17: p95 345.4 ms, 20 solicitudes.
- /shop/products/20: p95 321.4 ms, 20 solicitudes.
- /shop/products/3: p95 395.0 ms, 20 solicitudes.
- /shop/products/6: p95 348.7 ms, 20 solicitudes.
- /shop/products/9: p95 202.4 ms, 20 solicitudes.
- /shop/products/12: p95 97.5 ms, 20 solicitudes.
- /shop/products/15: p95 161.2 ms, 20 solicitudes.
- /shop/products/18: p95 270.9 ms, 20 solicitudes.

Necesita perfilado de consultas y repetición controlada con recursos dedicados antes de afirmar capacidad de publicación.


## Repetición después de optimizar la bandeja administrativa

Mismo equipo y volumen, API recompilada con paginación real, consultas sin seguimiento y carga dividida de detalles. Baseline preservado en frontend/.angular/capacity/baseline.json; nueva ejecución en latest.json.

- 800 lecturas HTTP 200; p95 global 251,58 ms (antes 2795,66 ms).
- Bandeja administrativa p95 258.71 ms (antes 4130,4 ms).
- 20 ajustes físicos independientes: 20 HTTP 200; p95 650,46 ms.
- Duración total de ambas fases: 4,69 segundos; sin errores ni 429.
- En este ensayo se cumplen los objetivos de lecturas <1000 ms y ajustes <2000 ms. No mide operaciones sobre la misma variante ni sustituye las pruebas de concurrencia transaccional o una carga sostenida. Datos sintéticos y ejecución local: no es certificación del hosting final.
