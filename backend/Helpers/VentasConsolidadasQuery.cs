using NobleStep.Api.Data;

namespace NobleStep.Api.Helpers;

/// <summary>
/// Fuente única de verdad para consolidar ventas presenciales completadas
/// y pedidos web entregados/pagados en reportes y panel de control.
/// </summary>
public static class VentasConsolidadasQuery
{
    public static IQueryable<VentaResumenConsolidado> ObtenerResumenVentasReconocidas(
        AppDbContext db,
        DateTime? inicio = null,
        DateTime? fin = null)
    {
        var ventas = db.Ventas.Where(s => s.Estado == "Completada");
        if (inicio.HasValue) ventas = ventas.Where(s => s.FechaVenta >= inicio.Value);
        if (fin.HasValue) ventas = ventas.Where(s => s.FechaVenta <= fin.Value);

        var presenciales = ventas.Select(s => new VentaResumenConsolidado
        {
            FechaVenta = s.FechaVenta,
            Total = s.Total
        });

        var pedidos = db.Pedidos.Where(p =>
            p.EstadoPedido == EstadoPedido.Entregado &&
            p.EstadoPago == EstadoPago.Pagado &&
            p.FechaEntregado.HasValue);
        if (inicio.HasValue) pedidos = pedidos.Where(p => p.FechaEntregado >= inicio.Value);
        if (fin.HasValue) pedidos = pedidos.Where(p => p.FechaEntregado <= fin.Value);

        var web = pedidos.Select(p => new VentaResumenConsolidado
        {
            FechaVenta = p.FechaEntregado!.Value,
            Total = p.Total
        });

        return presenciales.Concat(web);
    }

    public static IQueryable<VentaConsolidadaItem> ObtenerVentasReconocidas(
        AppDbContext db,
        DateTime? inicio = null,
        DateTime? fin = null)
    {
        var ventas = db.Ventas.Where(s => s.Estado == "Completada");
        if (inicio.HasValue) ventas = ventas.Where(s => s.FechaVenta >= inicio.Value);
        if (fin.HasValue) ventas = ventas.Where(s => s.FechaVenta <= fin.Value);

        var presenciales = ventas.Select(s => new VentaConsolidadaItem
        {
            OrigenId = s.Id,
            Canal = "Presencial",
            Referencia = "",
            FechaVenta = s.FechaVenta,
            Total = s.Total,
            Envio = 0m,
            NombreCliente = s.Cliente.NombreCompleto,
            DocumentoCliente = s.Cliente.NumeroDocumento,
            CantidadItems = s.DetallesVenta.Count,
            Estado = s.Estado,
            NombreUsuario = s.Usuario.NombreCompleto,
            ClienteEcommerceId = null
        });

        var pedidos = db.Pedidos.Where(p =>
            p.EstadoPedido == EstadoPedido.Entregado &&
            p.EstadoPago == EstadoPago.Pagado &&
            p.FechaEntregado.HasValue);
        if (inicio.HasValue) pedidos = pedidos.Where(p => p.FechaEntregado >= inicio.Value);
        if (fin.HasValue) pedidos = pedidos.Where(p => p.FechaEntregado <= fin.Value);

        var web = pedidos.Select(p => new VentaConsolidadaItem
        {
            OrigenId = p.Id,
            Canal = "Web",
            Referencia = p.NumeroPedido,
            FechaVenta = p.FechaEntregado!.Value,
            Total = p.Total,
            Envio = p.CostoEnvio,
            NombreCliente = p.NombreCompletoCliente,
            DocumentoCliente = p.DocumentoCliente ?? "",
            CantidadItems = p.DetallesPedido.Count,
            Estado = p.EstadoPedido,
            NombreUsuario = "Tienda web",
            ClienteEcommerceId = p.ClienteEcommerceId
        });

        return presenciales.Concat(web);
    }

    public static IQueryable<DetalleVentaConsolidado> ObtenerDetallesReconocidos(
        AppDbContext db,
        DateTime? inicio = null,
        DateTime? fin = null,
        bool soloProductosActivos = false)
    {
        var venta = db.DetallesVenta.Where(d => d.Venta.Estado == "Completada");
        if (soloProductosActivos) venta = venta.Where(d => d.Producto.Activo);
        if (inicio.HasValue) venta = venta.Where(d => d.Venta.FechaVenta >= inicio.Value);
        if (fin.HasValue) venta = venta.Where(d => d.Venta.FechaVenta <= fin.Value);

        var presencial = venta.Select(d => new DetalleVentaConsolidado
        {
            ProductoId = d.ProductoId,
            Nombre = d.Producto.Nombre,
            Marca = d.Producto.Marca,
            CategoriaId = d.Producto.CategoriaId,
            NombreCategoria = d.Producto.Categoria.Nombre,
            Cantidad = d.Cantidad,
            Subtotal = d.Subtotal,
            PrecioUnitario = d.PrecioUnitario,
            CostoUnitarioHistorico = d.CostoUnitarioHistorico
        });

        var pedidoDetalle = db.DetallesPedido.Where(d =>
            d.Pedido.EstadoPedido == EstadoPedido.Entregado &&
            d.Pedido.EstadoPago == EstadoPago.Pagado &&
            d.Pedido.FechaEntregado.HasValue);
        if (soloProductosActivos) pedidoDetalle = pedidoDetalle.Where(d => d.Producto.Activo);
        if (inicio.HasValue) pedidoDetalle = pedidoDetalle.Where(d => d.Pedido.FechaEntregado >= inicio.Value);
        if (fin.HasValue) pedidoDetalle = pedidoDetalle.Where(d => d.Pedido.FechaEntregado <= fin.Value);

        var web = pedidoDetalle.Select(d => new DetalleVentaConsolidado
        {
            ProductoId = d.ProductoId,
            Nombre = d.Producto.Nombre,
            Marca = d.Producto.Marca,
            CategoriaId = d.Producto.CategoriaId,
            NombreCategoria = d.Producto.Categoria.Nombre,
            Cantidad = d.Cantidad,
            Subtotal = d.Subtotal,
            PrecioUnitario = d.PrecioUnitario,
            CostoUnitarioHistorico = d.CostoUnitarioHistorico
        });

        return presencial.Concat(web);
    }
}

public sealed class VentaResumenConsolidado
{
    public DateTime FechaVenta { get; init; }
    public decimal Total { get; init; }
}

public sealed class VentaConsolidadaItem
{
    public int OrigenId { get; init; }
    public string Canal { get; init; } = "";
    public string Referencia { get; init; } = "";
    public DateTime FechaVenta { get; init; }
    public decimal Total { get; init; }
    public decimal Envio { get; init; }
    public string NombreCliente { get; init; } = "";
    public string DocumentoCliente { get; init; } = "";
    public int CantidadItems { get; init; }
    public string Estado { get; init; } = "";
    public string NombreUsuario { get; init; } = "";
    public int? ClienteEcommerceId { get; init; }
}

public sealed class DetalleVentaConsolidado
{
    public int ProductoId { get; init; }
    public string Nombre { get; init; } = "";
    public string Marca { get; init; } = "";
    public int CategoriaId { get; init; }
    public string NombreCategoria { get; init; } = "";
    public int Cantidad { get; init; }
    public decimal Subtotal { get; init; }
    public decimal PrecioUnitario { get; init; }
    public decimal? CostoUnitarioHistorico { get; init; }
}
