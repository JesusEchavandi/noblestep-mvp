ALTER TABLE usuarios ADD COLUMN version_sesion INT NOT NULL DEFAULT 0;
ALTER TABLE clientes_ecommerce ADD COLUMN version_sesion INT NOT NULL DEFAULT 0;
