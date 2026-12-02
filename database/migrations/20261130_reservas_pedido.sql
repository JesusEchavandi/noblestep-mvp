ALTER TABLE pedidos
    ADD COLUMN estado_reserva VARCHAR(20) NULL,
    ADD COLUMN reserva_hasta_utc DATETIME(6) NULL,
    ADD COLUMN reserva_comprobante_utc DATETIME(6) NULL,
    ADD INDEX ix_pedidos_vencimiento (estado_reserva, reserva_hasta_utc);

CREATE TABLE IF NOT EXISTS movimientos_inventario (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    producto_id INT NOT NULL,
    variante_id INT NULL,
    pedido_id INT NULL,
    usuario_id INT NULL,
    motivo VARCHAR(40) NOT NULL,
    detalle_motivo VARCHAR(160) NULL,
    cambio_disponible INT NOT NULL,
    cambio_reservado INT NOT NULL,
    fecha_utc DATETIME(6) NOT NULL,
    KEY ix_mov_inventario_producto (producto_id, id),
    KEY ix_mov_inventario_pedido (pedido_id)
) ENGINE=InnoDB;
