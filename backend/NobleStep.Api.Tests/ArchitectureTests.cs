using NobleStep.Api.Models;
using NobleStep.Api.Data;
using NobleStep.Application.Inventory;
namespace NobleStep.Api.Tests;
public class ArchitectureTests
{
    [Fact]
    public void DomainAndApplication_DoNotReferenceHttpOrPersistence()
    {
        foreach (var assembly in new[] { typeof(Producto).Assembly, typeof(AdjustInventory).Assembly })
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), reference => reference.Name == "NobleStep.Api" ||
                reference.Name!.Contains("Infrastructure") || reference.Name.Contains("EntityFramework") || reference.Name.StartsWith("Microsoft.AspNetCore"));
        Assert.Equal("NobleStep.Domain", typeof(Producto).Assembly.GetName().Name);
        Assert.Equal("NobleStep.Infrastructure", typeof(AppDbContext).Assembly.GetName().Name);
    }
    [Fact]
    public void Infrastructure_DoesNotReferenceApi()
        => Assert.DoesNotContain(typeof(AppDbContext).Assembly.GetReferencedAssemblies(), reference => reference.Name == "NobleStep.Api");
    [Fact]
    public void InventoryAdjustmentController_ReceivesOnlyItsApplicationUseCase()
        => Assert.Equal(typeof(AdjustInventory), Assert.Single(typeof(NobleStep.Api.Controllers.AjustesInventarioController).GetConstructors()).GetParameters()[0].ParameterType);
}
