# 👟 NobleStep — Sistema E-commerce de Calzado

Piloto de gestión de ventas y e-commerce para una tienda de calzado, construido con **.NET 10** y **Angular 22**.

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)
![Angular 22](https://img.shields.io/badge/Angular-22-DD0031?logo=angular)
![MySQL](https://img.shields.io/badge/MySQL-8.0-4479A1?logo=mysql&logoColor=white)
![License](https://img.shields.io/badge/License-MIT-green)

## 📋 Descripción

NobleStep es un sistema integral que incluye:

- **🛒 E-commerce público** — Catálogo con filtros, carrito, checkout, cuentas de usuario
- **⚙️ Panel administrativo** — Gestión de productos, ventas, compras, clientes, reportes y dashboard
- **🔒 API REST** — Backend seguro con JWT, rate limiting, CORS, compresión y logging estructurado

## 🏗️ Arquitectura

```
┌─────────────────┐    ┌─────────────────┐
│  Ecommerce App  │    │    Admin App    │
│  (Angular 22)   │    │  (Angular 22)   │
│   :4201 / :443  │    │   :4200 / :443  │
└────────┬────────┘    └────────┬────────┘
         │                      │
         └──────────┬───────────┘
                    │ HTTP/HTTPS
         ┌──────────▼───────────┐
         │    NobleStep API     │
         │   (.NET 10 / C#)    │
         │     :5000 / :443    │
         └──────────┬───────────┘
                    │
         ┌──────────▼───────────┐
         │      MySQL 8.0      │
         │   noblestep_db      │
         └──────────────────────┘
```

## 🚀 Inicio Rápido

### Prerrequisitos

- SDK .NET 10 fijado en `global.json`
- [Node.js 22.22.3+ (rama 22)](https://nodejs.org/) con npm
- MySQL. Los ensayos del MVP usan MySQL 8.4.
- Angular CLI incluida en las dependencias de `frontend`.

### 1. Base de datos

La tienda y el panel comparten una API y una base MySQL. Crear una base vacía llamada `noblestep_db` y apuntar la cadena `NOBLESTEP_DB_CONNECTION` a esa base. El instalador aplica el esquema y las migraciones en orden.

```bash
bash database/instalar.sh noblestep_db --defaults-extra-file=/ruta/privada.cnf
```

Para una instancia local desechable, cargar opcionalmente `database/desarrollo/datos_demo.sql` con el cliente MySQL. Docker local admite `NOBLESTEP_CARGAR_DEMO=1` durante su primera inicialización. Para actualizar una base con registros, seguir [la guía de migración](docs/migracion-mvp.md).

### 2. Backend (.NET 10)

```bash
cd backend
dotnet restore
dotnet run
# → API disponible en http://localhost:5000
# → Swagger en http://localhost:5000/swagger
```

### 3. Frontend Admin (Angular 22)

```bash
cd frontend
npm install
ng serve noblestep-web --port 4200
# → Panel admin en http://localhost:4200
```

### 4. Frontend Ecommerce (Angular 22)

```bash
cd frontend
ng serve ecommerce --port 4201
# → Tienda en http://localhost:4201
```

## 🧪 Tests

```bash
cd backend/NobleStep.Api.Tests
dotnet test --verbosity normal
```

Incluye pruebas de dominio, aplicación, controladores, seguridad y arquitectura. La evidencia vigente y los ensayos MySQL/navegador se documentan en `docs/estado-mvp.md`. Entre sus áreas:
- Autenticación (login, refresh token, revocación, registro)
- Creación de ventas (descuento stock, stock insuficiente, precio oferta)
- Desactivación de usuarios preservando autoría y protección del último administrador
- Gestión de stock (descuento, negativos, acumulación, productos inactivos)

## 📁 Estructura del Proyecto

```
├── backend/                  # API REST (.NET 10)
│   ├── Controllers/          # 16 controladores
│   ├── Data/                 # Persistencia compilada en Infrastructure
│   ├── NobleStep.Domain/     # Entidades y reglas sin HTTP ni EF
│   ├── NobleStep.Application/ # Casos de uso e interfaces
│   ├── NobleStep.Infrastructure/ # EF y adaptadores
│   ├── DTOs/                 # Data Transfer Objects
│   ├── Helpers/              # JWT, DateTime, OrderStatus
│   ├── Models/               # 13 entidades EF Core
│   ├── Services/             # Auth, Token, Email
│   └── NobleStep.Api.Tests/  # xUnit + FluentAssertions
├── frontend/                 # Monorepo Angular
│   ├── src/app/              # Panel administrativo
│   └── projects/ecommerce/   # Tienda pública
├── database/                 # Base MySQL compartida
│   ├── esquema.sql           # Esquema base sin datos de demostración
│   ├── migrations/           # Cambios aditivos
│   └── instalar.sh           # Instalación sobre una base vacía
├── docker/                   # Infraestructura Docker + deploy
│   ├── Dockerfile
│   ├── docker-compose.yml
│   └── deploy/               # Scripts de deploy (Nginx, systemd, TLS, backup)
└── .github/workflows/        # CI con GitHub Actions
```

## 🔐 Seguridad

| Feature | Estado |
|---------|--------|
| Acceso en memoria 15 min; renovación HttpOnly: personal 8 h, clientes 30 días; familias y CSRF | Validado localmente |
| Contraseñas hasheadas con BCrypt | ✅ |
| Rate Limiting por endpoint | ✅ |
| CORS configurado por ambiente | ✅ |
| Cabeceras de seguridad | Configuradas; validar respuesta del hosting |
| Validación de secretos en producción | ✅ |
| Logging estructurado con Serilog | ✅ |
| Correlation ID por request | ✅ |
| Sin stack traces en producción | ✅ |

## ⚙️ Configuración de Producción

El sistema usa **variables de entorno** para secretos en producción:

| Variable | Descripción |
|----------|-------------|
| `NOBLESTEP_DB_CONNECTION` | Cadena de conexión MySQL completa |
| `NOBLESTEP_JWT_SECRET` | Clave secreta JWT (mín. 32 caracteres) |
| `NOBLESTEP_SMTP_PASSWORD` | Contraseña de app Gmail |
| `NOBLESTEP_API_TOKEN` | Token de ApiConsulta.pe |
| `NOBLESTEP_FRONTEND_URL` | URL del frontend ecommerce |
| `NOBLESTEP_CORS_ORIGINS` | Dominios permitidos (separados por coma) |

Ver [`docker/deploy/ENV_TEMPLATE.md`](docker/deploy/ENV_TEMPLATE.md) para documentación completa.

## 🛠️ Deploy

Scripts incluidos en `docker/deploy/`:

```bash
./docker/deploy/1_install.sh       # Instalar dependencias en Ubuntu 22.04
./docker/deploy/2_deploy.sh        # Compilar y desplegar
./docker/deploy/3_setup_tls.sh     # Configurar TLS con Let's Encrypt
./docker/deploy/4_backup.sh        # Backup MySQL con cron
```

## 🤝 CI/CD

GitHub Actions ejecuta 3 jobs en paralelo:
- **Backend**: `dotnet build` + `dotnet test`
- **Admin Frontend**: `npm ci` + `ng build noblestep-web`
- **Ecommerce Frontend**: `npm ci` + `ng build ecommerce`

## 📄 Licencia

MIT © NobleStep


### Configuración privada y revisión de seguridad

La plantilla `.env.example` no contiene valores. Cópiala a `.env` y completa las variables solo en tu equipo o en el administrador de secretos del alojamiento. `.env` se conserva localmente y está excluido del seguimiento de Git.

Las comprobaciones de estados secundarios, permisos y dependencias, así como el procedimiento de rotación pendiente, están en [docs/seguridad-y-estados.md](docs/seguridad-y-estados.md). Las credenciales antiguas que permanezcan en el historial requieren revocación en los servicios correspondientes. La entrega local todavía no certifica el cierre completo de seguridad de producción.


## Estado real del MVP

La versión actual es un piloto local. Consultar [estado y pendientes](docs/estado-mvp.md), [arquitectura](docs/arquitectura-modular.md), [sesiones persistentes](docs/sesiones-persistentes.md), [pedidos y notificaciones](docs/pedidos-operacion.md), [archivos y respaldos](docs/archivos-operacion.md) y [medición de capacidad](docs/capacidad-local.md). Los datos reales del negocio, la rotación externa y la validación en el hosting siguen pendientes.
