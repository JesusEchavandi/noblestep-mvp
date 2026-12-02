-- Aditiva: no se reinterpretan fechas históricas ni se cambia EnProceso sin evidencia.
ALTER TABLE pedidos
    ADD COLUMN confirmado_utc DATETIME(6) NULL,
    ADD COLUMN despacho_programado_utc DATETIME(6) NULL;

CREATE TABLE IF NOT EXISTS notificaciones_pedido (
    Id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    PedidoId INT NOT NULL,
    Clave VARCHAR(100) NOT NULL,
    Tipo VARCHAR(20) NOT NULL,
    Correo VARCHAR(120) NOT NULL,
    Nombre VARCHAR(120) NOT NULL,
    NumeroPedido VARCHAR(50) NOT NULL,
    EstadoPedido VARCHAR(40) NOT NULL,
    Total DECIMAL(18,2) NOT NULL,
    ItemsJson LONGTEXT NOT NULL,
    CreadaUtc DATETIME(6) NOT NULL,
    DisponibleUtc DATETIME(6) NOT NULL,
    Intentos INT NOT NULL DEFAULT 0,
    EnviadaUtc DATETIME(6) NULL,
    AgotadaUtc DATETIME(6) NULL,
    LeaseId VARCHAR(36) NULL,
    LeaseExpiraUtc DATETIME(6) NULL,
    UNIQUE KEY uq_notificacion_pedido_clave (Clave),
    KEY ix_notificacion_pedido_pendiente (EnviadaUtc, AgotadaUtc, DisponibleUtc),
    CONSTRAINT fk_notificacion_pedido FOREIGN KEY (PedidoId) REFERENCES pedidos(id) ON DELETE RESTRICT
) ENGINE=InnoDB;
