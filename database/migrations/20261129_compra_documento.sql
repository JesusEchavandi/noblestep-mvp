ALTER TABLE compras
    ADD COLUMN tipo_documento_proveedor VARCHAR(20) NULL,
    ADD COLUMN numero_documento_proveedor VARCHAR(60) NULL,
    ADD UNIQUE INDEX uq_compras_documento_proveedor
        (proveedor_id, tipo_documento_proveedor, numero_documento_proveedor);
