-- Solo lectura. Ejecutar en cada copia restaurada antes y despues de migrarla.
WITH variantes AS (
    SELECT producto_id, COUNT(*) AS total,
           SUM(activo = 1) AS activas,
           SUM(CASE WHEN activo = 1 THEN stock ELSE 0 END) AS stock_activo,
           SUM(CASE WHEN activo = 0 THEN stock ELSE 0 END) AS stock_inactivo,
           SUM(activo = 0 AND stock <> 0) AS inactivas_con_saldo,
           SUM(stock < 0) AS negativas,
           SUM(activo = 1 AND TRIM(talla) = '') AS sin_talla,
           SUM(activo = 1) - COUNT(DISTINCT CASE WHEN activo = 1 THEN UPPER(TRIM(talla)) END) AS duplicadas
    FROM variantes_producto
    GROUP BY producto_id
), pedidos_abiertos AS (
    SELECT d.producto_id, COUNT(*) AS lineas_sin_ubicacion
    FROM detalle_pedidos d
    JOIN pedidos pe ON pe.id = d.pedido_id
    LEFT JOIN variantes_producto v ON v.id = d.variante_id AND v.producto_id = d.producto_id
    WHERE pe.estado_pedido NOT IN ('Entregado','Cancelado','Vencido','Devuelto','Reembolsado')
      AND (v.id IS NULL OR v.activo <> 1)
    GROUP BY d.producto_id
)
SELECT p.id AS producto_id, p.codigo, p.talla AS talla_historica, p.activo,
       p.stock AS stock_producto, COALESCE(v.stock_activo, 0) AS stock_tallas_activas,
       COALESCE(v.stock_inactivo, 0) AS stock_tallas_inactivas, COALESCE(v.total, 0) AS tallas,
       COALESCE(v.activas, 0) AS tallas_activas, COALESCE(a.lineas_sin_ubicacion, 0) AS lineas_abiertas_sin_ubicacion,
       CASE
           WHEN p.stock < 0 OR v.negativas > 0 THEN 'STOCK_NEGATIVO'
           WHEN v.sin_talla > 0 OR v.duplicadas > 0 THEN 'TALLA_AMBIGUA'
           WHEN a.lineas_sin_ubicacion > 0 THEN 'PEDIDOS_SIN_UBICACION'
           WHEN v.inactivas_con_saldo > 0 THEN 'TALLA_INACTIVA_CON_SALDO'
           WHEN v.total > 0 AND v.activas = 0 THEN 'SIN_TALLAS_ACTIVAS'
           WHEN v.activas > 0 AND p.stock <> v.stock_activo THEN 'DIFERENCIA_DE_STOCK'
           WHEN v.activas > 0 THEN 'CONCILIADO'
           WHEN p.activo = 0 THEN 'INACTIVO_SIN_TALLA'
           WHEN REGEXP_LIKE(TRIM(p.talla), '^[1-9][0-9]{0,2}([.,][0-9]{1,2})?$') THEN 'CANDIDATO_TALLA_HISTORICA'
           ELSE 'TALLA_HISTORICA_POR_CONFIRMAR'
       END AS diagnostico
FROM productos p
LEFT JOIN variantes v ON v.producto_id = p.id
LEFT JOIN pedidos_abiertos a ON a.producto_id = p.id
ORDER BY p.id;

-- Una referencia valida por FK aun puede apuntar a la talla de otro producto.
SELECT 'venta' AS origen, d.id AS detalle_id, d.producto_id, d.variante_id, v.producto_id AS producto_de_la_talla
FROM detalle_ventas d LEFT JOIN variantes_producto v ON v.id = d.variante_id
WHERE d.variante_id IS NOT NULL AND (v.id IS NULL OR v.producto_id <> d.producto_id)
UNION ALL
SELECT 'compra', d.id, d.producto_id, d.variante_id, v.producto_id
FROM detalle_compras d LEFT JOIN variantes_producto v ON v.id = d.variante_id
WHERE d.variante_id IS NOT NULL AND (v.id IS NULL OR v.producto_id <> d.producto_id)
UNION ALL
SELECT 'pedido', d.id, d.producto_id, d.variante_id, v.producto_id
FROM detalle_pedidos d LEFT JOIN variantes_producto v ON v.id = d.variante_id
WHERE d.variante_id IS NOT NULL AND (v.id IS NULL OR v.producto_id <> d.producto_id)
ORDER BY origen, detalle_id;
