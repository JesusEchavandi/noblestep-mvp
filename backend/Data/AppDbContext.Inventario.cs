using Microsoft.EntityFrameworkCore;
using NobleStep.Api.Models;

namespace NobleStep.Api.Data;

public partial class AppDbContext
{
    public DbSet<MovimientoInventario> MovimientosInventario => Set<MovimientoInventario>();
}
