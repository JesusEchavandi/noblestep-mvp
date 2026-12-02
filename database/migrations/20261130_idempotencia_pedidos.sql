ALTER TABLE pedidos
    ADD COLUMN clave_idempotencia VARCHAR(36) NULL,
    ADD COLUMN huella_solicitud CHAR(64) NULL,
    ADD UNIQUE INDEX uq_pedidos_idempotencia (clave_idempotencia),
    ADD COLUMN invitado_token_hash VARCHAR(64) NULL,
    ADD COLUMN invitado_token_vence_utc DATETIME(6) NULL,
    ADD UNIQUE INDEX uq_pedidos_invitado_token (invitado_token_hash);
