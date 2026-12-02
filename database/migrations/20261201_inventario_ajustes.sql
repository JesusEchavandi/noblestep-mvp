CREATE TABLE IF NOT EXISTS ajustes_inventario (
 Clave varchar(32) NOT NULL PRIMARY KEY, HashSolicitud varchar(64) NOT NULL,
 ProductoId int NOT NULL, VarianteId int NOT NULL, UsuarioId int NOT NULL,
 DisponibleAnterior int NOT NULL, DisponibleNuevo int NOT NULL, Reservado int NOT NULL,
 CreadoUtc datetime(6) NOT NULL,
 CONSTRAINT chk_ajuste_saldos CHECK (DisponibleAnterior >= 0 AND DisponibleNuevo >= 0 AND Reservado >= 0)
) ENGINE=InnoDB;
