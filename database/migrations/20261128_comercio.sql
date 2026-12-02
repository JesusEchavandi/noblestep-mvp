CREATE TABLE IF NOT EXISTS zonas_envio (
    Id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    CodigoDistrito VARCHAR(6) NOT NULL UNIQUE,
    Ciudad VARCHAR(80) NOT NULL,
    Distrito VARCHAR(80) NOT NULL,
    Tarifa DECIMAL(18,2) NOT NULL,
    Contraentrega BOOLEAN NOT NULL,
    Activa BOOLEAN NOT NULL,
    CHECK (Tarifa >= 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS evidencias_pago_pedido (
    Id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    PedidoId INT NOT NULL,
    TipoContenido VARCHAR(30) NOT NULL,
    Contenido MEDIUMBLOB NOT NULL,
    Estado VARCHAR(20) NOT NULL,
    Motivo VARCHAR(300),
    CreadoUtc DATETIME(6) NOT NULL,
    FOREIGN KEY (PedidoId) REFERENCES pedidos(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS movimientos_pago_pedido (
    Id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    PedidoId INT NOT NULL,
    Tipo VARCHAR(20) NOT NULL,
    Metodo VARCHAR(20) NOT NULL,
    Referencia VARCHAR(100) NOT NULL,
    Importe DECIMAL(18,2) NOT NULL,
    UsuarioId INT NOT NULL,
    CreadoUtc DATETIME(6) NOT NULL,
    UNIQUE (PedidoId, Tipo),
    UNIQUE (Metodo, Tipo, Referencia),
    FOREIGN KEY (PedidoId) REFERENCES pedidos(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS documentos_fiscales_pedido (
    Id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    PedidoId INT NOT NULL,
    Tipo VARCHAR(20) NOT NULL,
    Serie VARCHAR(10) NOT NULL,
    Numero VARCHAR(15) NOT NULL,
    FechaEmision DATE NOT NULL,
    Contenido MEDIUMBLOB NOT NULL,
    UsuarioId INT NOT NULL,
    UNIQUE (Tipo, Serie, Numero),
    FOREIGN KEY (PedidoId) REFERENCES pedidos(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
