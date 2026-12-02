using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;
using NobleStep.Api.Data;
using NobleStep.Api.DTOs;
using NobleStep.Api.Services;

namespace NobleStep.Api.Controllers;

[ApiController]
[Route("api/shop")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class TiendaController : ControllerBase
{
    private static readonly Regex NombreRegex = new(@"^[A-Za-zÁÉÍÓÚáéíóúÑñÜü' -]{2,100}$", RegexOptions.Compiled);
    private static readonly Regex TelefonoRegex = new(@"^\d{9}$", RegexOptions.Compiled);

    private readonly AppDbContext _context;
    private readonly ILogger<TiendaController> _logger;

    public TiendaController(AppDbContext context, ILogger<TiendaController> logger)
    {
        _context = context;
        _logger = logger;
    }

    // GET: api/shop/products
    [HttpGet("products")]
    [EnableRateLimiting("catalog")]
    public async Task<ActionResult> GetProductos(
        [FromQuery] int? categoryId = null,
        [FromQuery] string? search = null,
        [FromQuery] decimal? minPrice = null,
        [FromQuery] decimal? maxPrice = null,
        [FromQuery] bool? inStock = null,
        [FromQuery] string? brand = null,
        [FromQuery] string? size = null,
        [FromQuery] string sort = "relevancia",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        try
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 1;
            if (pageSize > 100) pageSize = 100;

            var query = _context.Productos
                .AsNoTracking()
                .Include(p => p.Categoria)
                .Where(p => p.Activo && (p.Variantes.Any(v => v.Activo)
                    ? p.Variantes.Any(v => v.Activo && v.Stock > 0) : p.Stock > 0))
                .AsQueryable();

            if (categoryId.HasValue)
                query = query.Where(p => p.CategoriaId == categoryId.Value);

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(p => p.Nombre.Contains(search) || p.Marca.Contains(search));

            if (minPrice.HasValue)
                query = query.Where(p => (p.PrecioOferta > 0 ? p.PrecioOferta : p.Precio) >= minPrice.Value);

            if (maxPrice.HasValue)
                query = query.Where(p => (p.PrecioOferta > 0 ? p.PrecioOferta : p.Precio) <= maxPrice.Value);

            if (!string.IsNullOrWhiteSpace(brand)) query = query.Where(p => p.Marca == brand);
            if (!string.IsNullOrWhiteSpace(size)) query = query.Where(p =>
                p.Variantes.Any(v => v.Activo) ? p.Variantes.Any(v => v.Activo && v.Stock > 0 && v.Talla == size)
                : p.Talla == size && p.Stock > 0);

            query = sort switch
            {
                "precio-asc" => query.OrderBy(p => p.PrecioOferta > 0 ? p.PrecioOferta : p.Precio).ThenBy(p => p.Id),
                "precio-desc" => query.OrderByDescending(p => p.PrecioOferta > 0 ? p.PrecioOferta : p.Precio).ThenBy(p => p.Id),
                "nombre-asc" => query.OrderBy(p => p.Nombre).ThenBy(p => p.Id),
                _ => query.OrderByDescending(p => p.FechaCreacion).ThenByDescending(p => p.Id)
            };

            // Contar total antes de paginar
            var totalItems = await query.CountAsync();

            // Cargar productos con sus variantes activas, paginados en BD
            var rawProductos = await query
                .Include(p => p.Variantes.Where(v => v.Activo))
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var productos = rawProductos.Select(p =>
            {
                var variantesActivas = p.Variantes.Where(v => v.Activo).OrderBy(v => v.Talla).ToList();
                var stockTotal = variantesActivas.Any()
                    ? variantesActivas.Sum(v => v.Stock)
                    : p.Stock;

                return new ProductoTiendaDto
                {
                    Id = p.Id,
                    Codigo = p.Codigo ?? string.Empty,
                    Marca = p.Marca,
                    Talla = p.Talla,
                    Precio = p.Precio,
                    Nombre = p.Nombre,
                    Descripcion = p.Descripcion ?? string.Empty,
                    PrecioVenta = p.PrecioOferta > 0 ? p.PrecioOferta : p.Precio,
                    Stock = stockTotal,
                    CategoriaId = p.CategoriaId,
                    NombreCategoria = p.Categoria != null ? p.Categoria.Nombre : "Sin categoría",
                    UrlImagen = p.UrlImagen,
                    Tallas = variantesActivas.Select(v => new TallaProductoDto
                    {
                        VarianteId = v.Id,
                        Talla = v.Talla,
                        Stock = v.Stock
                    }).ToList()
                };
            })
            .Where(p => p.Stock > 0)
            .ToList();

            var response = new PaginatedResponse<ProductoTiendaDto>
            {
                Items = productos,
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems
            };

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo productos para el catálogo");
            return StatusCode(500, new { message = "Error interno del servidor. Intente nuevamente más tarde." });
        }
    }

    // GET: api/shop/products/{id}
    [HttpGet("filters")]
    [EnableRateLimiting("catalog")]
    public async Task<IActionResult> GetFiltros([FromQuery] int? categoryId, [FromQuery] string? search, CancellationToken ct)
    {
        var query = _context.Productos.AsNoTracking().Where(p => p.Activo);
        if (categoryId.HasValue) query = query.Where(p => p.CategoriaId == categoryId);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(p => p.Nombre.Contains(search) || p.Marca.Contains(search));
        var disponibles = query.Where(p => p.Variantes.Any(v => v.Activo)
            ? p.Variantes.Any(v => v.Activo && v.Stock > 0) : p.Stock > 0);
        var marcas = await disponibles.Select(p => p.Marca).Distinct().OrderBy(m => m).ToListAsync(ct);
        var tallas = await _context.VariantesProducto.Where(v => v.Activo && v.Stock > 0 && disponibles.Any(p => p.Id == v.ProductoId))
            .Select(v => v.Talla).Union(disponibles.Where(p => !p.Variantes.Any(v => v.Activo)).Select(p => p.Talla))
            .Distinct().OrderBy(t => t).ToListAsync(ct);
        return Ok(new { marcas, tallas });
    }

    [HttpGet("products/{id}")]
    [EnableRateLimiting("catalog")]
    public async Task<ActionResult<ProductoTiendaDto>> GetProducto(int id)
    {
        try
        {
            if (id <= 0)
                return BadRequest(new { message = "ID de producto inválido" });

            var p = await _context.Productos
                .AsNoTracking()
                .Include(p => p.Categoria)
                .Include(p => p.Variantes.Where(v => v.Activo))
                .Where(p => p.Id == id && p.Activo)
                .FirstOrDefaultAsync();

            if (p == null)
                return NotFound(new { message = "Producto no encontrado" });

            var variantesActivas = p.Variantes.Where(v => v.Activo).OrderBy(v => v.Talla).ToList();
            var stockTotal = variantesActivas.Any() ? variantesActivas.Sum(v => v.Stock) : p.Stock;

            var producto = new ProductoTiendaDto
            {
                Id = p.Id,
                Codigo = p.Codigo ?? string.Empty,
                Marca = p.Marca,
                Talla = p.Talla,
                Precio = p.Precio,
                Nombre = p.Nombre,
                Descripcion = p.Descripcion ?? string.Empty,
                PrecioVenta = p.PrecioOferta > 0 ? p.PrecioOferta : p.Precio,
                Stock = stockTotal,
                CategoriaId = p.CategoriaId,
                NombreCategoria = p.Categoria != null ? p.Categoria.Nombre : "Sin categoría",
                UrlImagen = p.UrlImagen,
                Tallas = variantesActivas.Select(v => new TallaProductoDto
                {
                    VarianteId = v.Id,
                    Talla = v.Talla,
                    Stock = v.Stock
                }).ToList()
            };

            return Ok(producto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo detalle del producto {ProductoId}", id);
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // GET: api/shop/categories
    [HttpGet("categories")]
    public async Task<ActionResult<IEnumerable<CategoriaTiendaDto>>> GetCategorias()
    {
        try
        {

            var categorias = await _context.Categorias
                .AsNoTracking()
                .Where(c => c.Productos.Any(p => p.Activo && p.Stock > 0))
                .Select(c => new CategoriaTiendaDto
                {
                    Id = c.Id,
                    Nombre = c.Nombre,
                    Descripcion = c.Descripcion,
                    CantidadProductos = c.Productos.Count(p => p.Activo && p.Stock > 0)
                })
                .OrderBy(c => c.Nombre)
                .ToListAsync();

            return Ok(categorias);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo categorías");
            return StatusCode(500, "Error interno del servidor");
        }
    }

    // GET: api/shop/products/featured
    [HttpGet("products/featured")]
    [EnableRateLimiting("catalog")]
    public async Task<ActionResult<IEnumerable<ProductoTiendaDto>>> GetProductosDestacados([FromQuery] int limit = 8)
    {
        try
        {
            if (limit <= 0 || limit > 50) limit = 8;


            var rawDestacados = await _context.Productos
                .AsNoTracking()
                .Include(p => p.Categoria)
                .Include(p => p.Variantes.Where(v => v.Activo))
                .Where(p => p.Activo)
                .OrderByDescending(p => p.FechaCreacion)
                .ToListAsync();

            var productos = rawDestacados
                .Select(p =>
                {
                    var variantesActivas = p.Variantes.Where(v => v.Activo).OrderBy(v => v.Talla).ToList();
                    var stockTotal = variantesActivas.Any() ? variantesActivas.Sum(v => v.Stock) : p.Stock;
                    return new ProductoTiendaDto
                    {
                        Id = p.Id,
                        Codigo = p.Codigo ?? string.Empty,
                        Marca = p.Marca,
                        Talla = p.Talla,
                        Precio = p.Precio,
                        Nombre = p.Nombre,
                        Descripcion = p.Descripcion ?? string.Empty,
                        PrecioVenta = p.PrecioOferta > 0 ? p.PrecioOferta : p.Precio,
                        Stock = stockTotal,
                        CategoriaId = p.CategoriaId,
                        NombreCategoria = p.Categoria != null ? p.Categoria.Nombre : "Sin categoría",
                        UrlImagen = p.UrlImagen,
                        Tallas = variantesActivas.Select(v => new TallaProductoDto
                        {
                            VarianteId = v.Id,
                            Talla = v.Talla,
                            Stock = v.Stock
                        }).ToList()
                    };
                })
                .Where(p => p.Stock > 0)
                .Take(limit)
                .ToList();

            return Ok(productos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo productos destacados");
            return StatusCode(500, new { message = "Error interno del servidor" });
        }
    }

    // POST: api/shop/contact
    [HttpPost("contact")]
    [EnableRateLimiting("atencion")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<ActionResult<AcuseAtencionDto>> EnviarContacto(
        [FromBody] ContactoDto contacto, [FromServices] AtencionService atencion,
        CancellationToken cancellationToken)
    {
        try
        {
            var nombre = contacto.Nombre?.Trim() ?? string.Empty;
            var correo = contacto.Correo?.Trim().ToLowerInvariant() ?? string.Empty;
            var telefono = Regex.Replace(contacto.Telefono ?? string.Empty, @"\D", "");
            var mensaje = contacto.Mensaje?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(nombre))
                return BadRequest(new { message = "El nombre es requerido" });
            if (!NombreRegex.IsMatch(nombre))
                return BadRequest(new { message = "El nombre solo puede contener letras y espacios" });

            if (string.IsNullOrWhiteSpace(correo))
                return BadRequest(new { message = "El email es requerido" });

            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(correo))
                return BadRequest(new { message = "Email inválido" });

            if (!TelefonoRegex.IsMatch(telefono))
                return BadRequest(new { message = "El teléfono debe tener exactamente 9 dígitos" });

            if (string.IsNullOrWhiteSpace(mensaje))
                return BadRequest(new { message = "El mensaje es requerido" });

            var acuse = await atencion.RegistrarAsync("contacto", correo,
                new ContactoDto { Nombre = nombre, Correo = correo, Telefono = telefono, Mensaje = mensaje },
                cancellationToken);
            return StatusCode(StatusCodes.Status201Created, acuse);
        }
        catch (Exception ex)
        {
            _logger.LogError("Error procesando consulta de contacto ({ErrorType}).", ex.GetType().Name);
            return StatusCode(500, new { success = false, message = "Error interno del servidor" });
        }
    }
}
