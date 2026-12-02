using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Helpers;

namespace NobleStep.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = "Administrador")]
public class ReportesController : ControllerBase
{
    private readonly AppDbContext _context;

    public ReportesController(AppDbContext context)
    {
        _context = context;
    }

    // Sales Reports
    [HttpGet("sales")]
    public async Task<ActionResult<ReporteVentasDto>> GetReporteVentas([FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate)
    {
        var inicio = startDate ?? DateTimeHelper.GetPeruDateTime().AddMonths(-1);
        var fin = FinDelPeriodo(endDate);

        var items = await VentasConsolidadasQuery.ObtenerVentasReconocidas(_context, inicio, fin)
            .OrderByDescending(s => s.FechaVenta)
            .Select(s => new ItemReporteVentasDto
            {
                VentaId = s.OrigenId,
                Canal = s.Canal,
                Referencia = s.Referencia,
                FechaVenta = s.FechaVenta,
                NombreCliente = s.NombreCliente,
                DocumentoCliente = s.DocumentoCliente,
                Total = s.Total,
                Envio = s.Envio,
                CantidadItems = s.CantidadItems,
                Estado = s.Estado,
                NombreUsuario = s.NombreUsuario
            })
            .ToListAsync();
        foreach (var item in items.Where(i => i.Canal == "Presencial"))
            item.Referencia = $"Venta #{item.VentaId}";

        var inicioUtc = DateTimeHelper.ConvertToUtc(DateTime.SpecifyKind(inicio, DateTimeKind.Unspecified));
        var finUtc = DateTimeHelper.ConvertToUtc(DateTime.SpecifyKind(fin, DateTimeKind.Unspecified));
        var movimientos = await (from m in _context.MovimientosPagoPedido
            join p in _context.Pedidos on m.PedidoId equals p.Id
            where m.CreadoUtc >= inicioUtc && m.CreadoUtc <= finUtc
            select new
            {
                m.Tipo, m.Importe, p.FechaEntregado,
                ReembolsadoAlCierre = _context.MovimientosPagoPedido.Any(r =>
                    r.PedidoId == m.PedidoId && r.Tipo == "Reembolso" && r.CreadoUtc <= finUtc)
            }).ToListAsync();

        var totalVentas = items.Sum(s => s.Total);
        var totalTransacciones = items.Count;
        var ticketPromedio = totalTransacciones > 0 ? totalVentas / totalTransacciones : 0;

        var reporte = new ReporteVentasDto
        {
            FechaInicio = inicio,
            FechaFin = fin,
            Items = items,
            TotalVentas = totalVentas,
            TotalTransacciones = totalTransacciones,
            TicketPromedio = ticketPromedio,
            TotalEnvio = items.Where(i => i.Canal == "Web").Sum(p => p.Envio),
            CobrosWeb = movimientos.Where(m => m.Tipo == "Cobro").Sum(m => m.Importe),
            CobrosWebPendientesDeEntrega = movimientos.Where(m => m.Tipo == "Cobro" &&
                !m.ReembolsadoAlCierre && (!m.FechaEntregado.HasValue || m.FechaEntregado > fin))
                .Sum(m => m.Importe),
            ReembolsosWeb = movimientos.Where(m => m.Tipo == "Reembolso").Sum(m => m.Importe)
        };

        return Ok(reporte);
    }

    [HttpGet("sales-by-product")]
    public async Task<ActionResult<List<ReporteVentasPorProductoDto>>> GetReporteVentasPorProducto(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] int? categoryId)
    {
        var inicio = startDate ?? DateTimeHelper.GetPeruDateTime().AddMonths(-1);
        var fin = FinDelPeriodo(endDate);

        var query = VentasConsolidadasQuery.ObtenerDetallesReconocidos(_context, inicio, fin);
        if (categoryId.HasValue)
            query = query.Where(sd => sd.CategoriaId == categoryId.Value);

        var reporte = await query
            .GroupBy(sd => new
            {
                Id = sd.ProductoId,
                sd.Nombre,
                sd.Marca,
                sd.NombreCategoria
            })
            .Select(g => new ReporteVentasPorProductoDto
            {
                ProductoId = g.Key.Id,
                NombreProducto = g.Key.Nombre,
                Marca = g.Key.Marca,
                NombreCategoria = g.Key.NombreCategoria,
                CantidadTotalVendida = g.Sum(sd => sd.Cantidad),
                IngresosTotales = g.Sum(sd => sd.Subtotal),
                PrecioPromedio = g.Average(sd => sd.PrecioUnitario)
            })
            .OrderByDescending(r => r.IngresosTotales)
            .ToListAsync();

        return Ok(reporte);
    }

    [HttpGet("sales-by-customer")]
    public async Task<ActionResult<List<ReporteVentasPorClienteDto>>> GetReporteVentasPorCliente(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate)
    {
        var inicio = startDate ?? DateTimeHelper.GetPeruDateTime().AddMonths(-1);
        var fin = FinDelPeriodo(endDate);

        var reporte = await _context.Ventas
            .Include(s => s.Cliente)
            .Where(s => s.Estado == "Completada" && s.FechaVenta >= inicio && s.FechaVenta <= fin)
            .GroupBy(s => new { s.ClienteId, s.Cliente.NombreCompleto, s.Cliente.NumeroDocumento })
            .Select(g => new ReporteVentasPorClienteDto
            {
                ClienteId = g.Key.ClienteId,
                NombreCliente = g.Key.NombreCompleto,
                NumeroDocumento = g.Key.NumeroDocumento,
                TotalCompras = g.Count(),
                TotalGastado = g.Sum(s => s.Total),
                TicketPromedio = g.Average(s => s.Total),
                UltimaFechaCompra = g.Max(s => s.FechaVenta)
            })
            .OrderByDescending(r => r.TotalGastado)
            .ToListAsync();

        var web = await VentasConsolidadasQuery.ObtenerVentasReconocidas(_context, inicio, fin)
            .Where(v => v.Canal == "Web")
            .Select(p => new
            {
                Id = p.OrigenId,
                p.ClienteEcommerceId,
                NombreCompletoCliente = p.NombreCliente,
                p.DocumentoCliente,
                p.Total,
                Fecha = p.FechaVenta
            })
            .ToListAsync();
        var clientesWeb = web.GroupBy(p => (p.ClienteEcommerceId, Invitado: p.ClienteEcommerceId.HasValue ? 0 : p.Id))
            .Select(g =>
            {
                var ultimo = g.OrderByDescending(p => p.Fecha).First();
                return new ReporteVentasPorClienteDto
                {
                    Canal = "Web",
                    ClienteId = g.Key.ClienteEcommerceId ?? g.Key.Invitado,
                    NombreCliente = ultimo.NombreCompletoCliente,
                    NumeroDocumento = ultimo.DocumentoCliente ?? "",
                    TotalCompras = g.Count(),
                    TotalGastado = g.Sum(p => p.Total),
                    TicketPromedio = g.Average(p => p.Total),
                    UltimaFechaCompra = ultimo.Fecha
                };
            });
        return Ok(reporte.Concat(clientesWeb).OrderByDescending(r => r.TotalGastado).ToList());
    }

    // Purchase Reports
    [HttpGet("purchases")]
    public async Task<ActionResult<ReporteComprasDto>> GetReporteCompras(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate)
    {
        var inicio = startDate ?? DateTimeHelper.GetPeruDateTime().AddMonths(-1);
        var fin = FinDelPeriodo(endDate);

        var compras = await _context.Compras
            .Include(p => p.Proveedor)
            .Where(p => p.FechaCompra >= inicio && p.FechaCompra <= fin)
            .OrderByDescending(p => p.FechaCompra)
            .ToListAsync();

        var items = compras.Select(p => new ItemReporteComprasDto
        {
            CompraId = p.Id,
            FechaCompra = p.FechaCompra,
            NombreProveedor = p.Proveedor.RazonSocial,
            DocumentoProveedor = p.Proveedor.NumeroDocumento,
            Total = p.Total,
            CantidadItems = 0,
            Estado = "Completada"
        }).ToList();

        var reporte = new ReporteComprasDto
        {
            FechaInicio = inicio,
            FechaFin = fin,
            Items = items,
            TotalCompras = compras.Sum(p => p.Total),
            TotalTransacciones = compras.Count
        };

        return Ok(reporte);
    }

    [HttpGet("purchases-by-supplier")]
    public async Task<ActionResult<List<ReporteComprasPorProveedorDto>>> GetReporteComprasPorProveedor(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate)
    {
        var inicio = startDate ?? DateTimeHelper.GetPeruDateTime().AddMonths(-1);
        var fin = FinDelPeriodo(endDate);

        var reporte = await _context.Compras
            .Include(p => p.Proveedor)
            .Where(p => p.FechaCompra >= inicio && p.FechaCompra <= fin)
            .GroupBy(p => new { p.ProveedorId, p.Proveedor.RazonSocial, p.Proveedor.NumeroDocumento })
            .Select(g => new ReporteComprasPorProveedorDto
            {
                ProveedorId = g.Key.ProveedorId,
                NombreProveedor = g.Key.RazonSocial,
                NumeroDocumento = g.Key.NumeroDocumento,
                TotalCompras = g.Count(),
                TotalGastado = g.Sum(p => p.Total),
                UltimaFechaCompra = g.Max(p => p.FechaCompra)
            })
            .OrderByDescending(r => r.TotalGastado)
            .ToListAsync();

        return Ok(reporte);
    }

    // Inventory Reports
    [HttpGet("inventory")]
    public async Task<ActionResult<List<ReporteInventarioDto>>> GetReporteInventario([FromQuery] int? categoryId)
    {
        var productos = await ExistenciasAlCosto(categoryId);
        var datosVentas = await VentasConsolidadasQuery.ObtenerDetallesReconocidos(_context)
            .GroupBy(sd => sd.ProductoId)
            .Select(g => new { ProductoId = g.Key, TotalVendido = g.Sum(sd => sd.Cantidad) })
            .ToDictionaryAsync(x => x.ProductoId, x => x.TotalVendido);

        return Ok(productos.Select(p =>
        {
            var vendido = datosVentas.GetValueOrDefault(p.Producto.Id);
            return new ReporteInventarioDto
            {
                ProductoId = p.Producto.Id, NombreProducto = p.Producto.Nombre,
                Marca = p.Producto.Marca, Talla = p.Producto.Talla,
                NombreCategoria = p.Producto.Categoria.Nombre,
                StockActual = p.Unidades, PrecioUnitario = p.Producto.Precio,
                ValorTotal = p.ValorConocido, UnidadesSinCosto = p.UnidadesSinCosto,
                TotalVendido = vendido, TasaRotacion = p.Unidades > 0 ? (decimal)vendido / p.Unidades : 0
            };
        }).OrderByDescending(r => r.ValorTotal).ToList());
    }

    [HttpGet("inventory-valuation")]
    public async Task<ActionResult<ValuacionInventarioDto>> GetValorizacionInventario()
    {
        var productos = await ExistenciasAlCosto(null);
        var porCategoria = productos.GroupBy(p => p.Producto.Categoria.Nombre)
            .Select(g => new ValuacionCategoriaDto
            {
                Categoria = g.Key,
                ValorTotal = g.Sum(p => p.ValorConocido),
                UnidadesSinCosto = g.Sum(p => p.UnidadesSinCosto),
                TotalUnidades = g.Sum(p => p.Unidades),
                Productos = g.Count()
            }).OrderByDescending(c => c.ValorTotal).ToList();

        return Ok(new ValuacionInventarioDto
        {
            ValorTotal = productos.Sum(p => p.ValorConocido),
            UnidadesSinCosto = productos.Sum(p => p.UnidadesSinCosto),
            TotalUnidades = productos.Sum(p => p.Unidades),
            TotalProductos = productos.Count,
            PorCategoria = porCategoria
        });
    }

    private async Task<List<ExistenciaValorizada>> ExistenciasAlCosto(int? categoryId)
    {
        var query = _context.Productos.AsNoTracking()
            .Include(p => p.Categoria).Include(p => p.Variantes).Where(p => p.Activo);
        if (categoryId.HasValue) query = query.Where(p => p.CategoriaId == categoryId.Value);
        var productos = await query.ToListAsync();
        var reservas = await _context.DetallesPedido
            .Where(d => d.Pedido.EstadoReserva == "Activa")
            .GroupBy(d => new { d.ProductoId, d.VarianteId })
            .Select(g => new { g.Key.ProductoId, g.Key.VarianteId, Unidades = g.Sum(d => d.Cantidad) })
            .ToDictionaryAsync(r => (r.ProductoId, r.VarianteId), r => r.Unidades);

        return productos.Select(p =>
        {
            IEnumerable<(int Unidades, decimal? Costo)> existencias = p.Variantes.Count > 0
                ? p.Variantes.Where(v => v.Activo).Select(v =>
                    (v.Stock + reservas.GetValueOrDefault((p.Id, v.Id)), v.CostoPromedio))
                : [(p.Stock + reservas.GetValueOrDefault((p.Id, null)), p.CostoPromedio)];
            var saldo = existencias.ToList();
            return new ExistenciaValorizada(p, saldo.Sum(e => e.Unidades),
                saldo.Where(e => e.Costo.HasValue).Sum(e => e.Unidades * e.Costo!.Value),
                saldo.Where(e => !e.Costo.HasValue).Sum(e => e.Unidades));
        }).ToList();
    }

    private sealed record ExistenciaValorizada(Models.Producto Producto, int Unidades,
        decimal ValorConocido, int UnidadesSinCosto);

    // Profit/Loss Report
    [HttpGet("profit-loss")]
    public async Task<ActionResult<ReporteGananciaPerdidaDto>> GetReporteGananciaPerdida(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate)
    {
        var inicio = startDate ?? DateTimeHelper.GetPeruDateTime().AddMonths(-1);
        var fin = FinDelPeriodo(endDate);

        var totalVentas = await VentasConsolidadasQuery.ObtenerResumenVentasReconocidas(_context, inicio, fin)
            .SumAsync(v => (decimal?)v.Total) ?? 0;
        var detalle = await VentasConsolidadasQuery.ObtenerDetallesReconocidos(_context, inicio, fin)
            .Select(d => new { d.Cantidad, d.Subtotal, d.CostoUnitarioHistorico }).ToListAsync();
        var productosVendidos = detalle.Sum(d => d.Cantidad);
        var costoConocido = detalle.Where(d => d.CostoUnitarioHistorico.HasValue)
            .Sum(d => d.CostoUnitarioHistorico!.Value * d.Cantidad);
        var unidadesSinCosto = detalle.Where(d => !d.CostoUnitarioHistorico.HasValue).Sum(d => d.Cantidad);
        var ingresosMercaderia = detalle.Sum(d => d.Subtotal);

        var compras = await _context.Compras
            .Include(p => p.Detalles)
            .Where(p => p.FechaCompra >= inicio && p.FechaCompra <= fin)
            .ToListAsync();

        var totalCompras = compras.Sum(p => p.Total);
        var productosComprados = compras.SelectMany(p => p.Detalles).Sum(d => d.Cantidad);

        var gananciaBruta = totalVentas - totalCompras;
        var margenGanancia = totalVentas > 0 ? (gananciaBruta / totalVentas) * 100 : 0;

        var reporte = new ReporteGananciaPerdidaDto
        {
            FechaInicio = inicio,
            FechaFin = fin,
            TotalVentas = totalVentas,
            TotalCompras = totalCompras,
            GananciaBruta = gananciaBruta,
            MargenGanancia = margenGanancia,
            ProductosVendidos = productosVendidos,
            CostoVentasConocido = costoConocido,
            UnidadesVendidasSinCosto = unidadesSinCosto,
            MargenMercaderia = detalle.Count > 0 && unidadesSinCosto == 0 ? ingresosMercaderia - costoConocido : null,
            ProductosComprados = productosComprados
        };

        return Ok(reporte);
    }

    // Top Products Report
    [HttpGet("top-products")]
    public async Task<ActionResult<ReporteProductosTopDto>> GetReporteProductosTop(
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] int limit = 10)
    {
        var inicio = startDate ?? DateTimeHelper.GetPeruDateTime().AddMonths(-1);
        var fin = FinDelPeriodo(endDate);

        var datosVentas = await VentasConsolidadasQuery.ObtenerDetallesReconocidos(_context, inicio, fin)
            .GroupBy(sd => new
            {
                Id = sd.ProductoId,
                sd.Nombre,
                sd.Marca,
                sd.NombreCategoria
            })
            .Select(g => new ItemProductoTopDto
            {
                ProductoId = g.Key.Id,
                NombreProducto = g.Key.Nombre,
                Marca = g.Key.Marca,
                NombreCategoria = g.Key.NombreCategoria,
                CantidadVendida = g.Sum(sd => sd.Cantidad),
                Ingresos = g.Sum(sd => sd.Subtotal)
            })
            .ToListAsync();

        var topPorIngresos = datosVentas.OrderByDescending(p => p.Ingresos).Take(limit).ToList();
        var topPorCantidad = datosVentas.OrderByDescending(p => p.CantidadVendida).Take(limit).ToList();

        var reporte = new ReporteProductosTopDto
        {
            FechaInicio = inicio,
            FechaFin = fin,
            TopPorIngresos = topPorIngresos,
            TopPorCantidad = topPorCantidad
        };

        return Ok(reporte);
    }
    private static DateTime FinDelPeriodo(DateTime? fecha)
    {
        if (!fecha.HasValue) return DateTimeHelper.GetPeruDateTime();
        var valor = fecha.Value;
        return valor.TimeOfDay == TimeSpan.Zero && valor.Date < DateTime.MaxValue.Date
            ? valor.Date.AddDays(1).AddTicks(-10) : valor;
    }
}
