ALTER TABLE productos ADD COLUMN costo_promedio DECIMAL(18,6) NULL;
ALTER TABLE variantes_producto ADD COLUMN costo_promedio DECIMAL(18,6) NULL;
ALTER TABLE detalle_ventas ADD COLUMN costo_unitario_historico DECIMAL(18,6) NULL;
ALTER TABLE detalle_pedidos ADD COLUMN costo_unitario_historico DECIMAL(18,6) NULL;
