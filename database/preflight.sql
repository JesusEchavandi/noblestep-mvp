-- Run on a restored copy before applying any migration. No rows are modified.
SELECT VERSION() AS mysql_version, DATABASE() AS schema_name;

SELECT table_name, column_name, column_type, is_nullable
FROM information_schema.columns
WHERE table_schema = DATABASE()
  AND table_name IN ('usuarios', 'productos', 'variantes_producto', 'pedidos',
                     'detalle_pedidos', 'ventas', 'detalle_ventas', 'compras',
                     'detalle_compras', 'audit_logs')
ORDER BY table_name, ordinal_position;

SELECT p.id AS producto_id, p.stock AS stock_registrado,
       SUM(v.stock) AS stock_tallas
FROM productos p
JOIN variantes_producto v ON v.producto_id = p.id AND v.activo = 1
GROUP BY p.id, p.stock
HAVING p.stock <> SUM(v.stock);

SELECT 'productos' AS entidad, COUNT(*) AS stock_negativo FROM productos WHERE stock < 0
UNION ALL
SELECT 'variantes_producto', COUNT(*) FROM variantes_producto WHERE stock < 0;

SELECT estado_pedido, estado_pago, COUNT(*) AS pedidos, SUM(total) AS importe
FROM pedidos
GROUP BY estado_pedido, estado_pago;

SELECT COUNT(*) AS detalles_pedido_sin_variante
FROM detalle_pedidos
WHERE variante_id IS NULL;

SELECT 'ventas' AS entidad, COUNT(*) AS registros, COALESCE(SUM(total),0) AS importe FROM ventas
UNION ALL
SELECT 'compras', COUNT(*), COALESCE(SUM(total),0) FROM compras
UNION ALL
SELECT 'pedidos', COUNT(*), COALESCE(SUM(total),0) FROM pedidos;
