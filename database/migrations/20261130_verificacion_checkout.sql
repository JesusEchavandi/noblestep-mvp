CREATE TABLE verificaciones_checkout (
    CorreoHash CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
    CodigoProtegido VARCHAR(256) NULL,
    CodigoVenceUtc DATETIME(6) NOT NULL,
    VentanaUtc DATETIME(6) NOT NULL,
    ReenvioUtc DATETIME(6) NOT NULL,
    Envios INT NOT NULL,
    Intentos INT NOT NULL,
    PruebaHash CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NULL,
    PruebaVenceUtc DATETIME(6) NOT NULL,
    Version CHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL
) ENGINE=InnoDB;
