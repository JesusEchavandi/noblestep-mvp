# Pedidos y notificaciones persistentes

Cambios aditivos: aplicar `20261201_pedidos_operacion.sql` antes de la API.

Nuevo recorrido: Pendiente → Confirmado → EnPreparacion → Enviado → Entregado. EnProceso se conserva para leer y despachar pedidos históricos; no se ofrece para nuevos cambios. Contraentrega exige al confirmar fecha UTC entre ahora y siete días; se almacena y la reserva vence 24 horas después. El trabajador existente libera reservas vencidas y encola notificación y auditoría junto con el cambio. Los pedidos pagados no vencen automáticamente; la lista administrativa alerta al existir cobro de hace 48 horas y pedido pendiente/confirmado.

Creación y cambios de estado insertan una notificación en la misma transacción del pedido. El trabajador toma un lease atómico, intenta hasta seis veces, conserva agotados y recupera leases vencidos al reiniciar. No se envía correo desde el controlador. Desactivar con `Pedidos__EnviarNotificaciones=false`; los trabajos se conservan. La entrega de email es al menos una vez: un fallo después del envío y antes de marcarlo puede repetir el correo, nunca la operación comercial.

Integración requerida: declarar y llamar ConfigurarPedidosOperacion en AppDbContext principal, registrar AddHostedService<NotificacionesPedidoWorker>(). Pruebas completas a cargo de integración central; no se ejecutó compilación compartida para evitar interferir con la API manual.

Pendiente: bandeja administrativa de trabajos agotados y reintento manual, y ampliar cola a bienvenida/recuperación (fuera de archivos asignados). El timeout del trabajador deja de esperar a los 30 segundos; IServicioCorreo todavía no permite cancelar el transporte subyacente.
