-- Esquema aditivo de atención y auditoría. Aplicar sobre una copia de la base antes de producción.
CREATE TABLE IF NOT EXISTS audit_logs (
    Id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    FechaUtc DATETIME(6) NOT NULL,
    UsuarioId INT NULL,
    NombreUsuario VARCHAR(100) NULL,
    Accion VARCHAR(50) NOT NULL,
    Entidad VARCHAR(100) NOT NULL,
    EntidadId INT NULL,
    Descripcion VARCHAR(500) NOT NULL,
    DireccionIp VARCHAR(45) NULL,
    DatosAdicionales LONGTEXT NULL,
    INDEX ix_audit_logs_fecha (FechaUtc),
    INDEX ix_audit_logs_usuario (UsuarioId),
    INDEX ix_audit_logs_entidad (Entidad, EntidadId)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS solicitudes_atencion (
    Id VARCHAR(36) NOT NULL PRIMARY KEY,
    Tipo VARCHAR(24) NOT NULL,
    Estado VARCHAR(20) NOT NULL,
    Correo VARCHAR(120) NOT NULL,
    ContenidoJson LONGTEXT NOT NULL,
    CreadaUtc DATETIME(6) NOT NULL,
    ResueltaUtc DATETIME(6) NULL,
    ResueltaPor INT NULL,
    Respuesta VARCHAR(2000) NULL,
    INDEX ix_solicitudes_atencion_estado_fecha (Estado, CreadaUtc)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS notificaciones_atencion (
    Id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    SolicitudId VARCHAR(36) NOT NULL,
    Tipo VARCHAR(20) NOT NULL,
    Intentos INT NOT NULL,
    DisponibleUtc DATETIME(6) NOT NULL,
    EnviadaUtc DATETIME(6) NULL,
    AgotadaUtc DATETIME(6) NULL,
    LeaseId VARCHAR(36) NULL,
    LeaseExpiraUtc DATETIME(6) NULL,
    UNIQUE KEY uq_notificaciones_atencion_solicitud_tipo (SolicitudId, Tipo),
    INDEX ix_notificaciones_atencion_pendientes (EnviadaUtc, AgotadaUtc, DisponibleUtc),
    CONSTRAINT fk_notificaciones_atencion_solicitud FOREIGN KEY (SolicitudId)
        REFERENCES solicitudes_atencion (Id) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
