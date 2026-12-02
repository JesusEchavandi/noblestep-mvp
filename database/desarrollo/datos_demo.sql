-- Datos exclusivos de desarrollo y pruebas. Ejecutar en un entorno desechable.

INSERT INTO `usuarios` (`nombre_usuario`, `hash_contrasena`, `nombre_completo`, `correo`, `rol`, `activo`, `fecha_creacion`)
VALUES
  ('admin', '$2a$11$mSiqqJc66CfN.QSbauOBaexU2tSznqKFHKUKj3KX4D3UaaIGWK4qK', 'Administrador del Sistema', 'admin@noblestep.com', 'Administrador', 1, NOW()),
  ('vendedor1', '$2a$11$mSiqqJc66CfN.QSbauOBaexU2tSznqKFHKUKj3KX4D3UaaIGWK4qK', 'Juan Vendedor', 'vendedor@noblestep.com', 'Vendedor', 1, NOW());

INSERT INTO `categorias` (`nombre`, `descripcion`, `activo`, `fecha_creacion`)
VALUES
  ('Zapatillas', 'Zapatillas deportivas y casuales', 1, NOW()),
  ('Botas', 'Botas para trabajo y montaña', 1, NOW()),
  ('Formales', 'Zapatos formales para oficina', 1, NOW()),
  ('Sandalias', 'Sandalias y calzado de verano', 1, NOW());

INSERT INTO `productos` (`nombre`, `codigo`, `marca`, `categoria_id`, `talla`, `precio`, `precio_oferta`, `stock`, `descripcion`, `activo`, `fecha_creacion`)
VALUES
  ('Nike Air Max 2024', 'NK-AM24-42', 'Nike', 1, '42', 129.99, 0.00, 15, 'Zapatillas deportivas con tecnología Air Max para máximo confort', 1, NOW()),
  ('Adidas Ultraboost', 'AD-UB21-41', 'Adidas', 1, '41', 149.99, 0.00, 12, 'Zapatillas running con tecnología Boost', 1, NOW()),
  ('Clarks Desert Boot', 'CL-DB-42', 'Clarks', 2, '42', 119.99, 0.00, 10, 'Botas clásicas de cuero genuino', 1, NOW()),
  ('Oxford Professional', 'OX-PR-43', 'Oxford', 3, '43', 89.99, 0.00, 8, 'Zapatos formales elegantes para oficina', 1, NOW()),
  ('Timberland Work Boot', 'TB-WB-44', 'Timberland', 2, '44', 179.99, 0.00, 8, 'Botas de trabajo resistentes e impermeables', 1, NOW()),
  ('Puma Running Pro', 'PM-RP-41', 'Puma', 1, '41', 99.99, 0.00, 20, 'Zapatillas running ligeras y respirables', 1, NOW()),
  ('Teva Summer Sandal', 'TV-SS-42', 'Teva', 4, '42', 49.99, 0.00, 25, 'Sandalias deportivas para verano', 1, NOW()),
  ('Reebok Classic', 'RB-CL-42', 'Reebok', 1, '42', 79.99, 0.00, 18, 'Zapatillas clásicas retro', 1, NOW()),
  ('Caterpillar Work', 'CT-WK-43', 'Caterpillar', 2, '43', 159.99, 0.00, 10, 'Botas industriales con puntera de acero', 1, NOW()),
  ('Skechers Comfort', 'SK-CF-41', 'Skechers', 1, '41', 69.99, 0.00, 30, 'Zapatillas ultra cómodas con memory foam', 1, NOW()),
  ('Zapatillas Nike Air Max 270', 'PROD-021', 'Nike', 1, '42', 499.00, 0.00, 15, 'Zapatillas deportivas con tecnología Air, suela de espuma, diseño moderno', 1, NOW()),
  ('Zapatillas Adidas Ultraboost', 'PROD-022', 'Adidas', 1, '41', 599.00, 0.00, 12, 'Zapatillas running con tecnología Boost, máximo confort y respuesta energética', 1, NOW()),
  ('Zapatillas Puma RS-X', 'PROD-023', 'Puma', 1, '40', 399.00, 0.00, 20, 'Zapatillas urbanas retro, diseño llamativo, ideal para uso casual', 1, NOW()),
  ('Zapatillas New Balance 574', 'PROD-024', 'New Balance', 1, '43', 349.00, 0.00, 15, 'Zapatillas clásicas con suela ENCAP, comodidad todo el día', 1, NOW()),
  ('Zapatillas Converse All Star', 'PROD-025', 'Converse', 1, '39', 189.00, 0.00, 25, 'Zapatillas icónicas de lona, estilo atemporal y versátil', 1, NOW()),
  ('Botas Timberland Premium 6"', 'PROD-026', 'Timberland', 2, '42', 699.00, 0.00, 10, 'Botas impermeables de cuero premium, ideales para trekking', 1, NOW()),
  ('Botas Dr. Martens 1460', 'PROD-027', 'Dr. Martens', 2, '41', 549.00, 0.00, 12, 'Botas de cuero suave, icónicas, con suela AirWair resistente', 1, NOW()),
  ('Botas Caterpillar Colorado', 'PROD-028', 'Caterpillar', 2, '43', 459.00, 0.00, 10, 'Botas de trabajo con puntera de acero, resistentes y duraderas', 1, NOW()),
  ('Botas Columbia Newton Ridge', 'PROD-029', 'Columbia', 2, '40', 399.00, 0.00, 15, 'Botas de montaña impermeables, tracción superior en terrenos difíciles', 1, NOW()),
  ('Botas North Face Thermoball', 'PROD-030', 'The North Face', 2, '42', 589.00, 0.00, 8, 'Botas térmicas aisladas, perfectas para clima frío extremo', 1, NOW()),
  ('Zapatos Oxford Clarks', 'PROD-031', 'Clarks', 3, '42', 449.00, 0.00, 12, 'Zapatos Oxford de cuero genuino, elegantes para ocasiones formales', 1, NOW()),
  ('Mocasines Gucci Horsebit', 'PROD-032', 'Gucci', 3, '41', 1299.00, 0.00, 5, 'Mocasines de lujo con detalle metálico, estilo italiano premium', 1, NOW()),
  ('Zapatos Derby Florsheim', 'PROD-033', 'Florsheim', 3, '43', 399.00, 0.00, 10, 'Zapatos Derby clásicos, cómodos y elegantes para oficina', 1, NOW()),
  ('Zapatos Monk Strap Magnanni', 'PROD-034', 'Magnanni', 3, '42', 699.00, 0.00, 6, 'Zapatos con hebilla doble, artesanía española de alta calidad', 1, NOW()),
  ('Zapatos Brogue Allen Edmonds', 'PROD-035', 'Allen Edmonds', 3, '41', 799.00, 0.00, 8, 'Zapatos brogue con perforaciones decorativas, estilo clásico británico', 1, NOW()),
  ('Sandalias Birkenstock Arizona', 'PROD-036', 'Birkenstock', 4, '42', 299.00, 0.00, 20, 'Sandalias ortopédicas con plantilla contorneada, máximo confort', 1, NOW()),
  ('Sandalias Teva Hurricane XLT2', 'PROD-037', 'Teva', 4, '41', 249.00, 0.00, 15, 'Sandalias deportivas con correas ajustables, ideales para aventuras', 1, NOW()),
  ('Sandalias Reef Fanning', 'PROD-038', 'Reef', 4, '40', 179.00, 0.00, 20, 'Sandalias playeras con abrebotellas en la suela, estilo surfer', 1, NOW()),
  ('Sandalias Havaianas Slim', 'PROD-039', 'Havaianas', 4, '39', 89.00, 0.00, 30, 'Chanclas brasileñas de caucho, ligeras y coloridas para verano', 1, NOW()),
  ('Sandalias Keen Newport H2', 'PROD-040', 'Keen', 4, '43', 349.00, 0.00, 15, 'Sandalias híbridas con protección de dedos, perfectas para agua y tierra', 1, NOW());

INSERT INTO `clientes` (`nombre_completo`, `numero_documento`, `telefono`, `correo`, `activo`, `fecha_creacion`)
VALUES
  ('Carlos Rodríguez', '45678912', '987654321', 'carlos.r@email.com', 1, NOW()),
  ('Ana Martínez', '78945612', '987123456', 'ana.m@email.com', 1, NOW()),
  ('Luis Fernández', '12398745', '956789123', 'luis.f@email.com', 1, NOW());

INSERT INTO `proveedores` (`razon_social`, `nombre_contacto`, `numero_documento`, `telefono`, `correo`, `direccion`, `ciudad`, `pais`, `activo`, `fecha_creacion`)
VALUES
  ('Nike Perú SAC', 'Roberto Silva', '20456789123', '014567890', 'ventas@nike.pe', 'Av. Javier Prado 2500', 'Lima', 'Perú', 1, NOW()),
  ('Adidas Distribution', 'María Torres', '20567891234', '014567891', 'ventas@adidas.pe', 'Av. Larco 1234', 'Lima', 'Perú', 1, NOW()),
  ('Calzados Importados SAC', 'Jorge Vargas', '20678912345', '014567892', 'ventas@calzimport.com', 'Jr. Puno 567', 'Lima', 'Perú', 1, NOW());
