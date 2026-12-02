# Atención al cliente

Los formularios públicos de contacto y reclamaciones registran una solicitud y devuelven su número. La bandeja **Atención al cliente** del panel permite al administrador revisar solicitudes, registrar una respuesta y comprobar el estado de sus avisos. Las consultas de detalle y las resoluciones generan registros de auditoría.

Aplica la migración aditiva de atención mediante el procedimiento de migraciones de la base de datos. En un entorno de pruebas, abre el panel y verifica el registro y la respuesta con una dirección de tu propio buzón de pruebas.

Configura el proveedor de correo y establece `Atencion__EnviarNotificaciones=true` para procesar la cola. La configuración desactivada conserva las solicitudes y sus avisos pendientes en MySQL. La cola reintenta entregas fallidas hasta seis veces y muestra **Intentos agotados** si el envío sigue fallando. En ese caso, revisa la configuración y escala la solicitud a la persona responsable de atención.

La tabla de solicitudes contiene datos personales. Restringe sus respaldos y su acceso a las personas autorizadas. Evita copiar detalles del reclamo en logs. La pantalla de confirmación entrega el número de registro aunque el proveedor de correo esté temporalmente inactivo.
