using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Controllers;
using NobleStep.Api.Models;
using NobleStep.Api.Tests.Helpers;
using SkiaSharp;
namespace NobleStep.Api.Tests;
public class ReembolsoEvidenciaTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reembolso_ExigeEvidenciaYConservaMovimientoAuditoria(bool archivoValido)
    {
        await using var db = TestDbContextFactory.Create();
        var pedido = new NobleStep.Api.Models.Pedido { EstadoPedido="Cancelado", EstadoPago="ReembolsoPendiente", Total=50, MetodoPago="transfer" };
        db.Pedidos.Add(pedido); await db.SaveChangesAsync();
        db.MovimientosPagoPedido.Add(new MovimientoPagoPedido { PedidoId=pedido.Id, Tipo="Cobro", Metodo="transfer", Referencia="COBRO", Importe=50, UsuarioId=1 });
        await db.SaveChangesAsync();
        var controller = new PagosPedidoController(db) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,"1"),new Claim(ClaimTypes.Role,"Administrador")},"test")) } } };
        using var bitmap = new SKBitmap(2,2); bitmap.Erase(SKColors.White);
        using var image = SKImage.FromBitmap(bitmap); using var encoded = image.Encode(SKEncodedImageFormat.Png,100);
        using var stream = new MemoryStream(archivoValido ? encoded.ToArray() : new byte[]{1,2,3});
        var dto = new PagosPedidoController.DatosReembolso { Referencia="REFUND-ONE", Importe=50, Archivo=new FormFile(stream,0,stream.Length,"Archivo","prueba.png") };
        var result = await controller.RegistrarReembolsoConEvidencia(pedido.Id,dto,default);
        if (!archivoValido) { Assert.IsType<BadRequestObjectResult>(result); Assert.Equal("ReembolsoPendiente",pedido.EstadoPago); Assert.Equal(1,await db.MovimientosPagoPedido.CountAsync()); return; }
        Assert.IsType<NoContentResult>(result);
        var movement = await db.MovimientosPagoPedido.SingleAsync(x=>x.Tipo=="Reembolso");
        Assert.NotEmpty(movement.EvidenciaContenido!); Assert.Equal(64,movement.EvidenciaSha256!.Length);
        Assert.Equal("Reembolsado",pedido.EstadoPago);
        var download = Assert.IsType<FileContentResult>(await controller.DescargarEvidenciaReembolso(pedido.Id,default));
        Assert.Equal(movement.EvidenciaContenido,download.FileContents);
        Assert.Contains("no-store",controller.Response.Headers.CacheControl.ToString());
        Assert.True(await db.AuditLogs.AnyAsync(x=>x.Accion=="ConsultarEvidenciaReembolso"));
    }
}
