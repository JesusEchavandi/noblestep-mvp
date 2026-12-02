# Arquitectura modular: estado implementado

La API referencia Infrastructure; Infrastructure referencia Application; Application referencia Domain. Domain no referencia HTTP, EF ni los otros proyectos. Las pruebas `ArchitectureTests` verifican estas dependencias y que el controlador de ajustes solo reciba su caso de uso.

Por compatibilidad, las entidades siguen en `backend/Models` y conservan el namespace histórico, pero se compilan exclusivamente en `NobleStep.Domain`. Los archivos `Data` se compilan exclusivamente en Infrastructure. No hay entidades o contextos duplicados en la API. Los enlaces de compilación permiten conservar rutas y migrar sin romper cambios simultáneos.

## Verticales separadas

- Inventario: `AjustesInventarioController` → `AdjustInventory` → `IInventoryAdjustments` → `EfInventoryAdjustments`; la regla de físico menos reservado vive en Domain.
- Operación: `OperacionController` → `IOperationHealth` → `EfOperationHealth`; expone solo contadores administrativos y nunca contenidos de correos o credenciales.

El ajuste utiliza conteo físico, disponibilidad esperada, motivo y usuario obtenido del token. El servidor deduce reservas y rechaza conteos inferiores a ellas. Clave GUID idempotente, resultado original para el mismo contenido y conflicto si cambia. Persistencia de cantidades, movimiento y auditoría en una transacción; bloqueo ordenado del producto y restricciones de concurrencia. La interfaz usa el saldo físico de la talla y conserva la clave al reintentar el mismo formulario.

## Límites abiertos

La separación de ensamblados no significa que todos los casos de uso hayan sido extraídos. Varios controladores históricos todavía usan EF directamente. Hay que trasladar ventas, compras, pedidos y reportes por verticales, conservar contratos y extender las pruebas de arquitectura hasta eliminar esas dependencias. Tampoco se ha eliminado el respaldo histórico de stock en productos sin variantes: requiere conciliación antes de bloquearlos o convertirlos.

Para una funcionalidad nueva: definir reglas en Domain, contrato/caso de uso en Application, adaptador en Infrastructure y transporte/permisos en API; añadir wiring en Program. No introducir EF o HTTP en Domain/Application. Probar reglas y comportamiento transaccional real de MySQL, no certificar concurrencia con InMemory.
