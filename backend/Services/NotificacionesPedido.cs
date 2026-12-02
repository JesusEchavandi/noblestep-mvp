using System.Text.Json;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Models;

namespace NobleStep.Api.Services;

public static class NotificacionesPedido
{
    public static void Encolar(AppDbContext db, Pedido pedido, bool creado = false)
    {
        var now = DateTime.UtcNow;
        db.NotificacionesPedido.Add(new NotificacionPedido
        {
            PedidoId = pedido.Id,
            Clave = creado ? $"pedido:{pedido.Id}:creado" : Guid.NewGuid().ToString("D"),
            Tipo = creado ? "Creado" : "Estado",
            Correo = pedido.CorreoCliente,
            Nombre = pedido.NombreCompletoCliente,
            NumeroPedido = pedido.NumeroPedido,
            EstadoPedido = pedido.EstadoPedido,
            Total = pedido.Total,
            ItemsJson = creado ? JsonSerializer.Serialize(pedido.DetallesPedido.Select(item => new RespuestaDetallePedidoDto
            {
                Id = item.Id, ProductoId = item.ProductoId, NombreProducto = item.NombreProducto,
                CodigoProducto = item.CodigoProducto, TallaProducto = item.TallaProducto,
                Cantidad = item.Cantidad, PrecioUnitario = item.PrecioUnitario, Subtotal = item.Subtotal
            })) : "[]",
            CreadaUtc = now,
            DisponibleUtc = now
        });
    }
}
