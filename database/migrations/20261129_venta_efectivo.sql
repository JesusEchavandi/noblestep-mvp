ALTER TABLE ventas
    ADD COLUMN metodo_pago VARCHAR(20) NULL,
    ADD COLUMN monto_recibido DECIMAL(18,2) NULL,
    ADD COLUMN vuelto DECIMAL(18,2) NULL;
