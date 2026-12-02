using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using NobleStep.Api.Data;
using NobleStep.Api.Helpers;
using NobleStep.Api.Services;
using Serilog;
using Serilog.Events;

// ── Bootstrap logger (captura errores antes de que DI esté listo) ─────────────
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
Log.Information("Iniciando NobleStep API...");

var builder = WebApplication.CreateBuilder(args);

// ── Serilog — configuración desde appsettings + enriquecedores ───────────────
builder.Host.UseSerilog((ctx, services, configuration) => configuration
    .ReadFrom.Configuration(ctx.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithThreadId()
    .Enrich.WithProperty("Application", "NobleStepAPI")
    .Enrich.WithProperty("Environment", ctx.HostingEnvironment.EnvironmentName));

// ── Variables de entorno (sobreescriben appsettings en producción) ────────────
// En producción, configurar estas variables de entorno en el servidor/VPS:
//   NOBLESTEP_DB_CONNECTION   → cadena de conexión MySQL completa
//   NOBLESTEP_JWT_SECRET      → clave secreta JWT (mínimo 32 caracteres)
//   NOBLESTEP_SMTP_PASSWORD   → contraseña de app Gmail
//   NOBLESTEP_API_TOKEN       → token de ApiConsulta.pe
//   NOBLESTEP_FRONTEND_URL    → URL del frontend ecommerce (ej: https://tudominio.com)
//   NOBLESTEP_CORS_ORIGINS    → dominios permitidos separados por coma
var isDev = builder.Environment.IsDevelopment();
var trustedProxy = builder.Configuration["Proxy:TrustedAddress"];
if (!string.IsNullOrWhiteSpace(trustedProxy))
{
    if (!System.Net.IPAddress.TryParse(trustedProxy, out var address))
        throw new InvalidOperationException("Proxy:TrustedAddress debe ser una dirección IP.");

    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        options.KnownProxies.Add(address);
    });
}

// Sobreescribir cadena de conexión si existe la variable de entorno
var envDbConnection = Environment.GetEnvironmentVariable("NOBLESTEP_DB_CONNECTION");
if (!string.IsNullOrWhiteSpace(envDbConnection))
    builder.Configuration["ConnectionStrings:DefaultConnection"] = envDbConnection;

// Sobreescribir JWT SecretKey
var envJwtSecret = Environment.GetEnvironmentVariable("NOBLESTEP_JWT_SECRET");
if (!string.IsNullOrWhiteSpace(envJwtSecret))
    builder.Configuration["JwtSettings:SecretKey"] = envJwtSecret;

// Sobreescribir SMTP Password
var envSmtpPassword = Environment.GetEnvironmentVariable("NOBLESTEP_SMTP_PASSWORD");
if (!string.IsNullOrWhiteSpace(envSmtpPassword))
    builder.Configuration["Email:SmtpPassword"] = envSmtpPassword;

// Sobreescribir token de ApiConsulta
var envApiToken = Environment.GetEnvironmentVariable("NOBLESTEP_API_TOKEN");
if (!string.IsNullOrWhiteSpace(envApiToken))
    builder.Configuration["ApiConsulta:Token"] = envApiToken;

// Sobreescribir FrontendUrl
var envFrontendUrl = Environment.GetEnvironmentVariable("NOBLESTEP_FRONTEND_URL");
if (!string.IsNullOrWhiteSpace(envFrontendUrl))
    builder.Configuration["App:FrontendUrl"] = envFrontendUrl;

// Sobreescribir CORS origins
var envCorsOrigins = Environment.GetEnvironmentVariable("NOBLESTEP_CORS_ORIGINS");
if (!string.IsNullOrWhiteSpace(envCorsOrigins))
    builder.Configuration["Cors:AllowedOrigins"] = envCorsOrigins;

// Sobreescribir AllowedHosts en producción (si se define dominio explícito)
var envAllowedHosts = Environment.GetEnvironmentVariable("NOBLESTEP_ALLOWED_HOSTS");
if (!string.IsNullOrWhiteSpace(envAllowedHosts))
    builder.Configuration["AllowedHosts"] = envAllowedHosts;

// ── Validar secretos críticos en producción ───────────────────────────────────
if (!isDev)
{
    var jwtSecretCheck = builder.Configuration["JwtSettings:SecretKey"];
    if (string.IsNullOrWhiteSpace(jwtSecretCheck) || jwtSecretCheck.Length < 32)
        throw new InvalidOperationException("NOBLESTEP_JWT_SECRET debe tener al menos 32 caracteres en producción.");

    var dbCheck = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(dbCheck))
        throw new InvalidOperationException("NOBLESTEP_DB_CONNECTION no está configurado en producción.");
}

// Configurar zona horaria peruana
Environment.SetEnvironmentVariable("TZ", "America/Lima");

// ── Compresión GZIP/Brotli ────────────────────────────────────────────────────
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProvider>();
    options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
    options.MimeTypes = Microsoft.AspNetCore.ResponseCompression.ResponseCompressionDefaults.MimeTypes.Concat(
        new[] { "application/json", "text/plain", "text/html" });
});
builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProviderOptions>(o =>
    o.Level = System.IO.Compression.CompressionLevel.Fastest);
builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProviderOptions>(o =>
    o.Level = System.IO.Compression.CompressionLevel.Fastest);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddScoped<BrowserSessionFilter>();
builder.Services.AddScoped<BrowserSessionSecurity>();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-NobleStep-CSRF";
    options.Cookie.Name = isDev ? "ns-csrf-dev" : "__Host-ns-csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.Path = "/";
    options.Cookie.SecurePolicy = isDev ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.Cookie.SameSite = isDev ? SameSiteMode.Lax : SameSiteMode.None;
});
builder.Services.AddHttpClient("DniApi", client =>
{
    client.BaseAddress = new Uri("https://api.apiconsulta.pe/");
    client.Timeout = TimeSpan.FromSeconds(10);
});

// Configure Database
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

// Configure JWT Settings
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("JwtSettings"));

// Configure JWT Authentication
var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>();
if (jwtSettings is null || Encoding.UTF8.GetByteCount(jwtSettings.SecretKey ?? "") < 32)
    throw new InvalidOperationException("Configura NOBLESTEP_JWT_SECRET con al menos 32 bytes.");

var key = Encoding.UTF8.GetBytes(jwtSettings.SecretKey ?? "");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ClockSkew = TimeSpan.Zero
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var principal = context.Principal!;
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var cancellationToken = context.HttpContext.RequestAborted;
            if (!int.TryParse(principal.FindFirst("sessionVersion")?.Value, out var versionSesion))
            {
                context.Fail("La sesión debe renovarse.");
                return;
            }
            var family = principal.FindFirst("sessionFamily")?.Value;
            if (!string.IsNullOrEmpty(family))
            {
                var customer = principal.HasClaim("type", "ecommerce");
                var idValue = principal.FindFirst(customer ? "customerId" : System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(idValue, out var holderId) ||
                    !await new SesionesService(db).FamiliaActivaAsync(family, customer, holderId, versionSesion, cancellationToken))
                { context.Fail("Familia de sesión revocada o vencida."); return; }
            }
            if (principal.HasClaim("type", "ecommerce"))
            {
                if (!int.TryParse(principal.FindFirst("customerId")?.Value, out var clienteId) ||
                    !await db.ClientesEcommerce.AnyAsync(c => c.Id == clienteId && c.Activo && c.VersionSesion == versionSesion, cancellationToken))
                    context.Fail("Cuenta de cliente inactiva o inexistente.");
                return;
            }

            var role = principal.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            if (!int.TryParse(principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var usuarioId) ||
                !await db.Usuarios.AnyAsync(u => u.Id == usuarioId && u.Activo && u.Rol == role && u.VersionSesion == versionSesion, cancellationToken))
                context.Fail("Cuenta interna inactiva o permisos modificados.");
        }
    };
});

builder.Services.AddAuthorization();

// Separate request budgets by policy and client address.
builder.Services.AddRateLimiter(options =>
{
    AddPolicy("login", 5, 1);
    AddPolicy("refresh", 60, 1);
    AddPolicy("forgot-password", 10, 5);
    AddPolicy("guest-access", 10, 5);
    AddPolicy("create-order", 10, 1);
    AddPolicy("verify-guest-checkout", 30, 10);
    AddPolicy("catalog", 60, 1);
    AddPolicy("register", 20, 10);
    AddPolicy("atencion", 5, 10);
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) => {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
            context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retry.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await context.HttpContext.Response.WriteAsJsonAsync(new { code = "rate_limit_exceeded", message = "Demasiados intentos. Espera unos minutos antes de volver a intentarlo." }, cancellationToken);
    };

    void AddPolicy(string name, int limit, int minutes)
    {
        options.AddPolicy(name, context => {
            return RateLimitPartition.GetFixedWindowLimiter(
                name + ":" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown"),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limit,
                    Window = TimeSpan.FromMinutes(minutes),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
        });
    }
});

// ── Caché en memoria para catálogo público ────────────────────────────────────
// Usado por ShopController para reducir queries a la BD en endpoints de alta lectura.
// En producción considerar IDistributedCache (Redis) cuando escale a múltiples instancias.
builder.Services.AddMemoryCache();

// ── Response Cache (cabeceras Cache-Control) ──────────────────────────────────
builder.Services.AddResponseCaching();

// Register Services
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("NobleStep");
var directorioClaves = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(directorioClaves))
    dataProtection.PersistKeysToFileSystem(Directory.CreateDirectory(directorioClaves));
builder.Services.AddSingleton<CotizacionCheckout>();
builder.Services.AddScoped<VerificacionCheckoutService>();
builder.Services.AddSingleton<AccesoPedidoInvitado>();
builder.Services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, AutenticacionPedidoInvitado>(
    AccesoPedidoInvitado.Esquema, _ => { });
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<NobleStep.Application.Operations.IOperationHealth, NobleStep.Infrastructure.Operations.EfOperationHealth>();
builder.Services.Configure<LoginIdentityLimitOptions>(builder.Configuration.GetSection(LoginIdentityLimitOptions.Section));
builder.Services.AddSingleton<LoginIdentityLimiter>();
builder.Services.AddScoped<LoginIdentityFilter>();
builder.Services.AddScoped<NobleStep.Application.Inventory.AdjustInventory>();
builder.Services.AddScoped<NobleStep.Application.Inventory.IInventoryAdjustments, NobleStep.Infrastructure.Inventory.EfInventoryAdjustments>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddAtencion();
builder.Services.AddHostedService<VencimientoReservasWorker>();
builder.Services.AddHostedService<NotificacionesPedidoWorker>();
builder.Services.AddHostedService<SesionesCorreoWorker>();
builder.Services.AddSingleton<ServicioCorreo>();
builder.Services.AddSingleton<IServicioCorreo>(sp => sp.GetRequiredService<ServicioCorreo>());

// Configure CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular", policy =>
    {
        if (isDev)
        {
            // Development: permitir localhost en cualquier puerto
            policy.SetIsOriginAllowed(origin =>
            {
                if (string.IsNullOrEmpty(origin)) return false;
                var uri = new Uri(origin);
                return uri.Host == "localhost" || uri.Host == "127.0.0.1";
            })
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
              .WithExposedHeaders("X-Total-Count", "X-Page", "X-Page-Size")
            .SetPreflightMaxAge(TimeSpan.FromMinutes(10));
        }
        else
        {
            // Producción: solo dominios explícitos definidos en NOBLESTEP_CORS_ORIGINS
            // Ejemplo: "https://noblestep.com,https://admin.noblestep.com"
            var allowedOriginsRaw = builder.Configuration["Cors:AllowedOrigins"] ?? "";
            var allowedOrigins = allowedOriginsRaw
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(o => !string.IsNullOrWhiteSpace(o))
                .ToArray();

            if (allowedOrigins.Length == 0)
                throw new InvalidOperationException("NOBLESTEP_CORS_ORIGINS no está configurado en producción.");

            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials()
              .WithExposedHeaders("X-Total-Count", "X-Page", "X-Page-Size")
                .SetPreflightMaxAge(TimeSpan.FromMinutes(10));
        }
    });
});

// Configure Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "NobleStep API",
        Version = "v1",
        Description = "API del Sistema de Gestión de Ventas de Calzado",
        Contact = new OpenApiContact
        {
            Name = "NobleStep",
            Email = "support@noblestep.com"
        }
    });

    // Add JWT Authentication to Swagger
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Encabezado de autorización JWT usando el esquema Bearer. Ingrese 'Bearer' [espacio] y luego su token.",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();
if (!string.IsNullOrWhiteSpace(trustedProxy))
    app.UseForwardedHeaders();

// ── Middleware de Correlation ID ──────────────────────────────────────────────
// Genera un ID único por request, lo adjunta a la respuesta y al scope de log.
// Permite correlacionar logs de un mismo request distribuido.
app.Use(async (ctx, next) =>
{
    var correlationId = ctx.Request.Headers["X-Correlation-Id"].FirstOrDefault()
                        ?? Guid.NewGuid().ToString("N");
    ctx.Response.Headers["X-Correlation-Id"] = correlationId;
    ctx.Items["CorrelationId"] = correlationId;

    var logger = ctx.RequestServices.GetRequiredService<ILogger<Program>>();
    using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
    {
        await next();
    }
});

// ── Manejo global de excepciones ──────────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    // Producción: log estructurado + respuesta genérica sin detalles internos
    app.UseExceptionHandler(errApp => errApp.Run(async ctx =>
    {
        var correlationId = ctx.Items["CorrelationId"]?.ToString() ?? "unknown";
        var logger = ctx.RequestServices.GetRequiredService<ILogger<Program>>();
        var exceptionFeature = ctx.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>();
        if (exceptionFeature?.Error is not null)
        {
            logger.LogError(
                exceptionFeature.Error,
                "Unhandled exception. CorrelationId={CorrelationId} Path={Path} Method={Method}",
                correlationId,
                ctx.Request.Path,
                ctx.Request.Method);
        }
        ctx.Response.StatusCode = 500;
        ctx.Response.ContentType = "application/json";
        await ctx.Response.WriteAsJsonAsync(new
        {
            message = "Error interno del servidor",
            correlationId
        });
    }));
}

// ── Serilog request logging estructurado ─────────────────────────────────────
app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value);
        diagnosticContext.Set("RequestScheme", httpContext.Request.Scheme);
        diagnosticContext.Set("UserAgent", httpContext.Request.Headers["User-Agent"].FirstOrDefault() ?? "");
        var correlationId = httpContext.Items["CorrelationId"]?.ToString() ?? "";
        diagnosticContext.Set("CorrelationId", correlationId);
    };
});

// ── Compresión — debe ir antes de CORS y rutas ────────────────────────────────
app.UseResponseCompression();

// ── Cabeceras de seguridad HTTP ───────────────────────────────────────────────
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    ctx.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline'; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
        "font-src 'self' https://fonts.gstatic.com; " +
        "img-src 'self' data: https:; " +
        "connect-src 'self'; " +
        "frame-ancestors 'none';";
    await next();
});

// ── HTTPS y HSTS (solo producción con dominio/SSL) ───────────────────────────
// Deshabilitado: el VPS usa HTTP puro con IP (sin SSL por ahora).
// Cuando se agregue un dominio con certificado SSL, descomentar estas líneas:
// if (!app.Environment.IsDevelopment())
// {
//     app.UseHttpsRedirection();
//     app.UseHsts();
// }

// Swagger solo disponible en Development
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "NobleStep API v1");
        c.RoutePrefix = "swagger";
    });
}

// ── Health check endpoint (protegido: solo localhost en producción) ───────────
app.MapGet("/api/health", (HttpContext ctx) =>
{
    var isLocal = ctx.Connection.RemoteIpAddress != null &&
                  (ctx.Connection.RemoteIpAddress.ToString() == "127.0.0.1" ||
                   ctx.Connection.RemoteIpAddress.ToString() == "::1");

    if (!app.Environment.IsDevelopment() && !isLocal)
        return Results.StatusCode(404);

    return Results.Ok(new {
        status = "healthy",
        timestamp = DateTime.UtcNow,
        environment = app.Environment.EnvironmentName,
        version = "1.0.0"
    });
}).ExcludeFromDescription();

// ── Response Caching middleware ───────────────────────────────────────────────
app.UseResponseCaching();

// CORS must be before authentication and authorization
app.UseCors("AllowAngular");

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/api/ready", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { status = "ready" })
        : Results.Json(new { status = "unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable))
    .ExcludeFromDescription();
app.Run();

} // end try
catch (Exception ex)
{
    Log.Fatal(ex, "La aplicación falló durante el inicio.");
}
finally
{
    Log.CloseAndFlush();
}

