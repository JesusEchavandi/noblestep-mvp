-- Additive: historical refunds remain valid without invented evidence.
ALTER TABLE movimientos_pago_pedido
  ADD COLUMN EvidenciaContenido MEDIUMBLOB NULL,
  ADD COLUMN EvidenciaTipoContenido VARCHAR(30) NULL,
  ADD COLUMN EvidenciaSha256 VARCHAR(64) NULL;
