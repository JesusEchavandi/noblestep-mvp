using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.Helpers;
using NobleStep.Api.Models;

namespace NobleStep.Api.Services;

public static class ReservasPedido
{
    public const string Activa = "Activa";
    private const string Liberada = "Liberada";
    private const string Consumida = "Consumida";
    private const string Repuesta = "Repuesta";

    public static void Iniciar(Pedido pedido, DateTime ahora)
    {
        pedido.EstadoReserva = Activa;
        pedido.ReservaHastaUtc = ahora.AddHours(pedido.MetodoPago == "efectivo" ? 24 : 2);
    }

    public static bool EsVencida(Pedido pedido) =>
        pedido.EstadoReserva == Activa && pedido.EstadoPago != EstadoPago.Pagado &&
        pedido.ReservaHastaUtc <= DateTime.UtcNow;

    public static bool PermiteComprobante(Pedido pedido) => !EsVencida(pedido) &&
        pedido.MetodoPago is "yape" or "transfer" &&
        pedido.EstadoPedido is EstadoPedido.Pendiente or EstadoPedido.Confirmado or EstadoPedido.EnPreparacion or EstadoPedido.EnProceso &&
        pedido.EstadoPago is "Pendiente" or "Fallido" or "Rechazado";

    public static void AmpliarPorComprobante(Pedido pedido)
    {
        if (pedido.EstadoReserva != Activa || pedido.ReservaComprobanteUtc.HasValue) return;
        pedido.ReservaComprobanteUtc = DateTime.UtcNow;
        pedido.ReservaHastaUtc = pedido.ReservaComprobanteUtc.Value.AddHours(24);
    }

    public static void RegistrarReserva(AppDbContext db, Pedido pedido)
    {
        foreach (var item in pedido.DetallesPedido)
            Registrar(db, item, pedido.Id, null, "ReservaPedido", -item.Cantidad, item.Cantidad);
    }

    // SaveChanges commits state, stock and movement together. The order and stock
    // concurrency checks prevent a competing request from applying the movement twice.
    public static async Task CambiarEstadoAsync(
        AppDbContext db, Pedido pedido, string destino, int? usuarioId,
        bool reponerDevueltos = true, CancellationToken ct = default)
    {
        if (pedido.EstadoPedido == destino) return;

        var liberar = pedido.EstadoReserva == Activa && destino is EstadoPedido.Cancelado or EstadoPedido.Vencido;
        var consumir = pedido.EstadoReserva == Activa && destino == EstadoPedido.Enviado;
        var devolver = pedido.EstadoReserva == Consumida && destino == EstadoPedido.Devuelto;
        if (liberar || consumir || devolver)
        {
            var detalles = await db.DetallesPedido.Where(d => d.PedidoId == pedido.Id).ToListAsync(ct);
            if (liberar || (devolver && reponerDevueltos))
                await ReponerAsync(db, detalles, ct);
            if (consumir)
                await FijarCostoDespachoAsync(db, detalles, ct);
            foreach (var item in detalles)
                Registrar(db, item, pedido.Id, usuarioId, destino,
                    liberar || (devolver && reponerDevueltos) ? item.Cantidad : 0,
                    liberar || consumir ? -item.Cantidad : 0);
            pedido.EstadoReserva = liberar ? Liberada : consumir ? Consumida : Repuesta;
            pedido.ReservaHastaUtc = null;
        }
        pedido.EstadoPedido = destino;
        if (destino is EstadoPedido.Cancelado or EstadoPedido.Devuelto && pedido.EstadoPago == EstadoPago.Pagado)
            pedido.EstadoPago = "ReembolsoPendiente";
        pedido.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
    }

    private static async Task FijarCostoDespachoAsync(AppDbContext db, List<DetallePedido> detalles, CancellationToken ct)
    {
        var productoIds = detalles.Select(d => d.ProductoId).Distinct().ToArray();
        var varianteIds = detalles.Where(d => d.VarianteId.HasValue).Select(d => d.VarianteId!.Value).Distinct().ToArray();
        var productos = await db.Productos.Where(p => productoIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.CostoPromedio, ct);
        var variantes = await db.VariantesProducto.Where(v => varianteIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, v => v.CostoPromedio, ct);
        foreach (var detalle in detalles)
            detalle.CostoUnitarioHistorico = detalle.VarianteId is int varianteId
                ? variantes.GetValueOrDefault(varianteId)
                : productos.GetValueOrDefault(detalle.ProductoId);
    }

    private static async Task ReponerAsync(AppDbContext db, List<DetallePedido> detalles, CancellationToken ct)
    {
        var ids = detalles.Select(d => d.ProductoId).Distinct().ToArray();
        var productos = await db.Productos.Include(p => p.Variantes)
            .Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        foreach (var detalle in detalles.OrderBy(d => d.ProductoId))
        {
            var producto = productos[detalle.ProductoId];
            var variante = producto.Variantes.FirstOrDefault(v => v.Id == detalle.VarianteId);
            if (variante != null)
            {
                variante.Stock = checked(variante.Stock + detalle.Cantidad);
                variante.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
                producto.Stock = checked((int)producto.CalcularStockDeVariantesActivas());
            }
            else if (!detalle.VarianteId.HasValue && !producto.Variantes.Any(v => v.Activo))
                producto.Stock = checked(producto.Stock + detalle.Cantidad);
            else
                throw new InvalidOperationException("La ubicación de stock cambió durante la reserva.");
            producto.FechaActualizacion = DateTimeHelper.GetPeruDateTime();
        }
    }

    public static void Registrar(
        AppDbContext db, DetallePedido item, int? pedidoId, int? usuarioId,
        string motivo, int disponible, int reservado) =>
        Registrar(db, item.ProductoId, item.VarianteId, pedidoId, usuarioId, motivo, disponible, reservado);

    public static void Registrar(
        AppDbContext db, int productoId, int? varianteId, int? pedidoId, int? usuarioId,
        string motivo, int disponible, int reservado, string? detalleMotivo = null)
    {
        db.Set<MovimientoInventario>().Add(new MovimientoInventario
        {
            ProductoId = productoId, VarianteId = varianteId, PedidoId = pedidoId,
            UsuarioId = usuarioId, Motivo = motivo, DetalleMotivo = detalleMotivo, FechaUtc = DateTime.UtcNow,
            CambioDisponible = disponible, CambioReservado = reservado
        });
    }
}
