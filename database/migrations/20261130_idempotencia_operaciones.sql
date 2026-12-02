ALTER TABLE ventas
    ADD COLUMN clave_idempotencia VARCHAR(36) NULL,
    ADD COLUMN huella_solicitud CHAR(64) NULL,
    ADD UNIQUE INDEX uq_ventas_idempotencia (usuario_id, clave_idempotencia);

ALTER TABLE compras
    ADD COLUMN clave_idempotencia VARCHAR(36) NULL,
    ADD COLUMN huella_solicitud CHAR(64) NULL,
    ADD UNIQUE INDEX uq_compras_idempotencia (usuario_id, clave_idempotencia);
