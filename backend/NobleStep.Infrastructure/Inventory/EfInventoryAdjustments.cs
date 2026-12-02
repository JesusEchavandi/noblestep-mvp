using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Data;
using NobleStep.Api.Models;
using NobleStep.Application.Inventory;
using NobleStep.Domain.Inventory;

namespace NobleStep.Infrastructure.Inventory;
public sealed class EfInventoryAdjustments(AppDbContext db) : IInventoryAdjustments
{
    public async Task<AdjustmentResult> ApplyAsync(AdjustmentRequest request, CancellationToken ct)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(request))));
        var previous = await db.AjustesInventario.AsNoTracking().SingleOrDefaultAsync(x => x.Clave == request.Key, ct);
        if (previous != null) return previous.HashSolicitud == hash
            ? new("ok", previous.DisponibleAnterior, previous.DisponibleNuevo, previous.Reservado) : new("idempotency_conflict");
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
        if (transaction != null)
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM productos WHERE id = {request.ProductId} FOR UPDATE", ct);
        var product = await db.Productos.Include(x => x.Variantes).SingleOrDefaultAsync(x => x.Id == request.ProductId && x.Activo, ct);
        var variant = product?.Variantes.SingleOrDefault(x => x.Id == request.VariantId && x.Activo);
        if (variant == null || product == null) return new("not_found");
        if (variant.Stock != request.ExpectedAvailable) return new("stock_conflict");
        var reserved = await db.DetallesPedido.Where(x => x.VarianteId == request.VariantId && x.Pedido.EstadoReserva == "Activa")
            .SumAsync(x => x.Cantidad, ct);
        int available;
        try { available = InventoryAdjustment.AvailableAfterCount(request.PhysicalCount, reserved); }
        catch (ArgumentException) { return new("reserved_conflict"); }
        var old = variant.Stock;
        var total = product.Variantes.Where(x => x.Activo && x.Id != variant.Id).Sum(x => (long)x.Stock) + available;
        if (total > int.MaxValue) return new("stock_overflow");
        variant.Stock = available;
        variant.FechaActualizacion = DateTime.UtcNow.AddHours(-5);
        product.Stock = (int)total;
        product.FechaActualizacion = variant.FechaActualizacion;
        db.AjustesInventario.Add(new AjusteInventario { Clave = request.Key, HashSolicitud = hash,
            ProductoId = product.Id, VarianteId = variant.Id, UsuarioId = request.UserId,
            DisponibleAnterior = old, DisponibleNuevo = available, Reservado = reserved, CreadoUtc = DateTime.UtcNow });
        db.MovimientosInventario.Add(new MovimientoInventario { ProductoId = product.Id, VarianteId = variant.Id,
            UsuarioId = request.UserId, Motivo = "AjusteFisico", DetalleMotivo = request.Reason,
            CambioDisponible = available - old, CambioReservado = 0, FechaUtc = DateTime.UtcNow });
        db.AuditLogs.Add(new AuditLog { UsuarioId = request.UserId, Accion = "AjusteFisico", Entidad = "Variante",
            EntidadId = variant.Id, Descripcion = request.Reason, DatosAdicionales = JsonSerializer.Serialize(new { old, available, reserved }) });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            if (transaction != null) await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            previous = await db.AjustesInventario.AsNoTracking().SingleOrDefaultAsync(x => x.Clave == request.Key, ct);
            if (previous != null && previous.HashSolicitud == hash)
                return new("ok", previous.DisponibleAnterior, previous.DisponibleNuevo, previous.Reservado);
            return new("stock_conflict");
        }
        if (transaction != null) await transaction.CommitAsync(ct);
        return new("ok", old, available, reserved);
    }
}
