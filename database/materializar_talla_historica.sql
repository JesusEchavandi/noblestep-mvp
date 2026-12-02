-- Ejecutar tras las migraciones, con las escrituras pausadas y un producto aprobado por ejecucion.
-- Fijar @conciliacion_producto, @conciliacion_talla y @conciliacion_stock en esta sesion.
-- Sin los tres valores o si difieren de la copia actual, esta operacion no cambia filas.
CREATE TEMPORARY TABLE talla_historica_aprobada (
    producto_id INT PRIMARY KEY, talla VARCHAR(20) NOT NULL, stock INT NOT NULL,
    costo_promedio DECIMAL(18,6) NULL
);

START TRANSACTION;

INSERT INTO talla_historica_aprobada (producto_id, talla, stock, costo_promedio)
SELECT p.id, TRIM(p.talla), p.stock, p.costo_promedio
FROM productos p
WHERE p.id = @conciliacion_producto AND p.activo = 1
  AND BINARY TRIM(p.talla) = BINARY @conciliacion_talla
  AND p.stock = @conciliacion_stock AND p.stock >= 0
  AND REGEXP_LIKE(TRIM(p.talla), '^[1-9][0-9]{0,2}([.,][0-9]{1,2})?$')
  AND NOT EXISTS (SELECT 1 FROM variantes_producto v WHERE v.producto_id = p.id)
  AND NOT EXISTS (SELECT 1 FROM detalle_ventas d WHERE d.producto_id = p.id AND d.variante_id IS NOT NULL)
  AND NOT EXISTS (SELECT 1 FROM detalle_compras d WHERE d.producto_id = p.id AND d.variante_id IS NOT NULL)
  AND NOT EXISTS (
      SELECT 1 FROM detalle_pedidos d JOIN pedidos pe ON pe.id = d.pedido_id
      WHERE d.producto_id = p.id AND (
          d.variante_id IS NOT NULL OR pe.estado_reserva IN ('Activa', 'Consumida')
          OR pe.estado_pedido NOT IN ('Entregado','Cancelado','Vencido','Devuelto','Reembolsado')
      )
  )
FOR UPDATE;

INSERT INTO variantes_producto (producto_id, talla, stock, activo, costo_promedio)
SELECT producto_id, talla, stock, 1, costo_promedio FROM talla_historica_aprobada;

-- Trasladar disponibilidad del registro legado a la talla sin variar el saldo del producto.
INSERT INTO movimientos_inventario (producto_id, variante_id, motivo, detalle_motivo, cambio_disponible, cambio_reservado, fecha_utc)
SELECT a.producto_id, NULL, 'TrasladoConciliacion', 'Salida de la ubicacion historica sin talla', -a.stock, 0, UTC_TIMESTAMP(6)
FROM talla_historica_aprobada a;

INSERT INTO movimientos_inventario (producto_id, variante_id, motivo, detalle_motivo, cambio_disponible, cambio_reservado, fecha_utc)
SELECT a.producto_id, v.id, 'TrasladoConciliacion', 'Ingreso a la talla historica conciliada', a.stock, 0, UTC_TIMESTAMP(6)
FROM talla_historica_aprobada a JOIN variantes_producto v ON v.producto_id = a.producto_id AND BINARY v.talla = BINARY a.talla;

COMMIT;

SELECT a.producto_id, v.id AS variante_id, v.talla, v.stock, v.costo_promedio
FROM talla_historica_aprobada a JOIN variantes_producto v ON v.producto_id = a.producto_id AND BINARY v.talla = BINARY a.talla;
DROP TEMPORARY TABLE talla_historica_aprobada;
SET @conciliacion_producto = NULL, @conciliacion_talla = NULL, @conciliacion_stock = NULL;
