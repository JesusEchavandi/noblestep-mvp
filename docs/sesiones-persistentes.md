# Sesiones persistentes y protección ante reutilización

## Implementación

La migración aditiva `database/migrations/20261201_sesiones.sql` crea `sesiones_refresco`: solo hashes SHA-256, familia aleatoria, titular y tipo de cuenta, versión de sesión, fechas de creación, vencimiento absoluto, consumo y revocación. Incorpora una vez los tokens históricos todavía activos, acotando su plazo. No borra cuentas ni datos comerciales. Aplicar antes de arrancar la nueva API y con respaldo previo.

Cada login crea una familia independiente. La renovación consume el token mediante comparación atómica dentro de una transacción y emite un único sucesor de la misma familia. Una repetición del token consumido revoca la familia completa, incluidos los JWT sucesores. Otras familias de la misma cuenta permanecen activas. Un cambio de contraseña o privilegios sigue invalidando todas mediante `VersionSesion`.

Los tokens de acceso incluyen `sessionFamily`; el middleware debe verificarla con `SesionesService.FamiliaActivaAsync` además de los controles existentes de versión, rol y cuenta activa. El cierre de sesión por cookie permite utilizar un token ya consumido para localizar y revocar su familia. No depende de un JWT vigente. Los JWT históricos sin familia conservan los controles previos hasta su expiración; la publicación debe revocarlos durante la rotación acordada.

Los límites absolutos son ocho horas para administración y treinta días para clientes. La renovación no mueve la fecha. Los JWT vencen en el menor valor entre quince minutos y el vencimiento absoluto de la familia.

## Pestañas

`frontend/shared/browser-session.ts` serializa login, renovación y logout mediante Web Locks para las pestañas del mismo origen y el mismo endpoint de autenticación. La petición comienza después de adquirir el bloqueo y usa la cookie HttpOnly actual. No se comparten JWT por almacenamiento web ni canales de mensajes. Una pestaña puede conservar su JWT corto y la siguiente renovación lee la cookie más reciente.

Si Web Locks no existe, se permite login y logout, pero se rechaza la renovación automática antes de enviar la petición. El usuario deberá iniciar sesión nuevamente; no se implementa un bloqueo inseguro en localStorage. Verificar los navegadores realmente soportados y dominios de publicación.

## Pruebas y aceptación

`SesionesPersistentesTests` cubre plazos, hashes, consumo, rechazo por audiencia de cuenta, revocación por reutilización, independencia de familias y versiones de cuenta. Son pruebas de reglas con EF InMemory: no certifican concurrencia SQL.

El ensayo Chrome/MySQL amplía `browser-session.cjs` con recarga simultánea en dos pestañas. `security-states.cjs` mantiene la carrera sobre un único refresh: un ganador y un rechazo; después exige que el token y JWT ganadores también estén revocados. La familia creada por otro login debe seguir funcionando. El token utilizado para comprobar revocación por recuperación pertenece a esa otra familia, todavía activa antes del restablecimiento.

Ejecutar las pruebas centrales y MySQL desechable después de integrar middleware y migración. No se declara validación en producción. El historial no se elimina automáticamente: conservar consumidos hasta vencer la familia, definir retención y una limpieza operativa en una entrega posterior.


## Correo de identidad persistente

`20261201_sesiones_correo.sql` agrega una cola separada para bienvenida y recuperación. El registro guarda bienvenida en el mismo SaveChanges que crea la cuenta; la solicitud de recuperación guarda el hash, vencimiento y trabajo juntos. El secreto de recuperación se cifra con Data Protection (`NobleStep.Identity.ResetMail.v1`), nunca se persiste en texto plano. Las claves de Data Protection deben persistirse y respaldarse de forma privada, también para recuperar esta cola.

`SesionesCorreoWorker` toma trabajos con lease, reintenta hasta seis veces con espera exponencial y no modifica operaciones comerciales. Antes de un correo de recuperación comprueba que el hash siga siendo el actual y que no haya vencido. Los trabajos vencidos o sustituidos se agotan sin enviarse; su carga cifrada se borra, igual que tras envío correcto o agotamiento de reintentos. El worker se registra en Program y `Sesiones:EnviarNotificaciones=false` permite pausar sin perder trabajos. El hash se conserva como evidencia no reversible.

La entrega de correo es al menos una vez: un corte entre el envío externo y su confirmación en MySQL puede duplicar un email. Los enlaces mantienen un solo uso y no se repiten operaciones de negocio. El procesador no registra secretos ni cuerpos de error del proveedor. La prueba nueva verifica cifrado, asociación de cliente, hash y vencimiento; el recorrido de recuperación con buzón aislado valida el procesamiento real después de integrarlo.


## Presupuesto de acceso por identidad

Ambos endpoints de login conservan la política IP `login` y añaden `LoginIdentityFilter` después de validar el DTO. El presupuesto por identidad es cinco solicitudes por minuto por defecto, independiente de la IP. Cuenta tanto éxito como fallo para no ofrecer un oráculo de existencia de cuentas. Administración y clientes tienen particiones distintas; la identidad se normaliza y se conserva únicamente como SHA-256, sin almacenar el correo/nombre o contraseña en la memoria del limitador ni añadir logs de dichos valores.

Configuración opcional: `Security__LoginIdentity__Attempts` (1–20), `WindowMinutes` (1–15) y `MaxIdentities` (1–100000, predeterminado 10000). Los presupuestos vencen y se eliminan; al llenarse la capacidad se rechazan identidades nuevas en lugar de expulsar una cuenta activa y permitir eludir el límite. Las respuestas 429 llevan Retry-After. Los valores de identidad mayores de 320 caracteres se rechazan antes de normalizar o crear particiones.

El limitador es por proceso, apropiado para la instancia única del MVP. Antes de desplegar múltiples réplicas debe sustituirse por un presupuesto compartido o aplicarse la misma regla en un perímetro común; no se declara protección global entre servidores. Reiniciar la API reinicia este presupuesto en memoria, sin afectar el historial de familias guardado en MySQL. Los cinco tests adicionales verifican independencia de IP, separación por tipo de cuenta, conservación de la política IP, capacidad acotada, vencimiento y cien intentos concurrentes.
