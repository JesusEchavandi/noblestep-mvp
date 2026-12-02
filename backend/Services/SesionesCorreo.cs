using Microsoft.AspNetCore.DataProtection;
using NobleStep.Api.Data;
using NobleStep.Api.Models;

namespace NobleStep.Api.Services;

public static class SesionesCorreo
{
    public const string Proposito = "NobleStep.Identity.ResetMail.v1";
    public static void Bienvenida(AppDbContext db, ClienteEcommerce cliente)
        => db.SesionesCorreo.Add(Nueva(cliente, "Bienvenida"));

    public static void Recuperacion(AppDbContext db, ClienteEcommerce cliente, string token, IDataProtectionProvider protector)
    {
        var item = Nueva(cliente, "Recuperacion");
        item.TokenProtegido = protector.CreateProtector(Proposito).Protect(token);
        item.TokenHash = cliente.TokenRecuperacion;
        item.VenceUtc = cliente.ExpiracionRecuperacion;
        db.SesionesCorreo.Add(item);
    }

    private static SesionCorreo Nueva(ClienteEcommerce cliente, string tipo) => new()
    {
        Cliente = cliente, ClienteId = cliente.Id, Tipo = tipo, Correo = cliente.Correo,
        Nombre = cliente.NombreCompleto, CreadaUtc = DateTime.UtcNow, DisponibleUtc = DateTime.UtcNow
    };
}
