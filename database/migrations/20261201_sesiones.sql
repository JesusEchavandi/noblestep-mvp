-- Additive refresh history. Account/session versions continue invalidating password and role changes.
CREATE TABLE IF NOT EXISTS sesiones_refresco (
    Id varchar(36) NOT NULL PRIMARY KEY,
    FamiliaId varchar(36) NOT NULL,
    Hash varchar(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    Cliente tinyint(1) NOT NULL,
    TitularId int NOT NULL,
    VersionSesion int NOT NULL,
    CreadoUtc datetime(6) NOT NULL,
    VenceUtc datetime(6) NOT NULL,
    ConsumidoUtc datetime(6) NULL,
    RevocadoUtc datetime(6) NULL,
    UNIQUE KEY IX_sesiones_refresco_Hash (Hash),
    KEY IX_sesiones_refresco_FamiliaId (FamiliaId)
) ENGINE=InnoDB;

-- Existing active renewal is migrated once, bounded to the new maximum window.
-- No password, account, sales or stock data is removed.
INSERT INTO sesiones_refresco (Id,FamiliaId,Hash,Cliente,TitularId,VersionSesion,CreadoUtc,VenceUtc)
SELECT UUID(), UUID(), u.hash_token_refresco, 0, u.id, u.version_sesion,
       UTC_TIMESTAMP(6), LEAST(u.expiracion_token_refresco, DATE_ADD(UTC_TIMESTAMP(6), INTERVAL 8 HOUR))
FROM usuarios u
WHERE u.hash_token_refresco IS NOT NULL AND u.expiracion_token_refresco > UTC_TIMESTAMP(6)
  AND NOT EXISTS (SELECT 1 FROM sesiones_refresco s WHERE BINARY s.Hash=BINARY u.hash_token_refresco);
INSERT INTO sesiones_refresco (Id,FamiliaId,Hash,Cliente,TitularId,VersionSesion,CreadoUtc,VenceUtc)
SELECT UUID(), UUID(), c.hash_token_refresco, 1, c.id, c.version_sesion,
       UTC_TIMESTAMP(6), LEAST(c.expiracion_token_refresco, DATE_ADD(UTC_TIMESTAMP(6), INTERVAL 30 DAY))
FROM clientes_ecommerce c
WHERE c.hash_token_refresco IS NOT NULL AND c.expiracion_token_refresco > UTC_TIMESTAMP(6)
  AND NOT EXISTS (SELECT 1 FROM sesiones_refresco s WHERE BINARY s.Hash=BINARY c.hash_token_refresco);
