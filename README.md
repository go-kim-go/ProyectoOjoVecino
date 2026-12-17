# Ojo Vecino API

API REST de **Ojo Vecino** (ASP.NET Core, SQL Server, database-first). La fuente de verdad del comportamiento es `docs/ESPECIFICACION.md` y la del esquema es `database/01_ojo_vecino_ddl.sql`.

## Requisitos

- .NET SDK 10+ (el proyecto compila en `net10.0`; ver `global.json`).
- Docker Desktop (para SQL Server local y para tests de integración con Testcontainers).
- SQL Server 2022 (local por Docker o instancia existente).

## Estructura

```text
OjoVecino/
├─ database/01_ojo_vecino_ddl.sql
├─ docs/ (ESPECIFICACION.md, SUPUESTOS.md, PROPUESTAS_DDL.md)
├─ docker-compose.yml
├─ src/
│  ├─ OjoVecino.Domain/
│  ├─ OjoVecino.Application/
│  ├─ OjoVecino.Infrastructure/
│  └─ OjoVecino.API/
└─ tests/
   ├─ OjoVecino.UnitTests/
   └─ OjoVecino.IntegrationTests/
```
## Responsabilidad de los módulos

La solución utiliza una arquitectura por capas para separar las responsabilidades:

- **OjoVecino.Domain:** contiene las entidades, enumeraciones, objetos de valor y reglas principales del dominio.
- **OjoVecino.Application:** define los contratos, DTOs, validadores y códigos de error utilizados por los casos de uso.
- **OjoVecino.Infrastructure:** implementa el acceso a datos mediante Entity Framework Core, los servicios externos, el almacenamiento de evidencias y los procesos en segundo plano.
- **OjoVecino.API:** expone los endpoints REST, administra la autenticación JWT, el middleware y la configuración de la aplicación.

Las dependencias siguen una dirección controlada: API → Application e Infrastructure; Infrastructure → Application y Domain; Application → Domain. Domain permanece independiente de las capas externas.

## 1) Levantar SQL Server (Docker)

```powershell
docker compose up -d
```

El `docker-compose.yml` expone SQL Server en `localhost:14333` (usuario `sa`, password de desarrollo definida en el compose).

## 2) Crear base de datos y aplicar DDL

Ejecuta el script **tal cual** (no modificar):

```powershell
sqlcmd -S localhost,14333 -U sa -P "OjoVecino_Dev2026!" -Q "CREATE DATABASE OjoVecino;"
sqlcmd -S localhost,14333 -U sa -P "OjoVecino_Dev2026!" -d OjoVecino -i "database/01_ojo_vecino_ddl.sql"
```

> También puedes usar SSMS/Azure Data Studio. El script crea esquema, tablas, vista, índices y datos semilla.

## 3) Configurar variables de entorno / secretos

No uses `sa` para la app. Crea un login mapeado al rol `rol_api` (ver comentario al final del DDL) y configura la cadena de conexión.

Ejemplo (PowerShell):

```powershell
$env:ConnectionStrings__OjoVecinoDb = "Server=localhost,14333;Database=OjoVecino;User Id=ojo_vecino_app;Password=<TU_PASSWORD>;TrustServerCertificate=True;Encrypt=True"
$env:Jwt__Key = "<CLAVE_MINIMO_32_BYTES>"
$env:Jwt__Issuer = "OjoVecino"
$env:Jwt__Audience = "OjoVecino.Clientes"
$env:Seed__AdminEmail = "admin@ojo-vecino.local"
$env:Seed__AdminPassword = "<PASSWORD_ADMIN_SEGURA>"
```

Notas:
- `Jwt:Key` debe tener >= 32 bytes y **no** debe commitearse.
- En Producción, Swagger está deshabilitado; CORS usa `Cors:AllowedOrigins`.
- Almacenamiento local de evidencias: `Storage:RootPath` (default `<ContentRoot>/storage`) y `Storage:PublicBaseUrl` (default `/archivos`).

## 4) Ejecutar la API

```powershell
dotnet restore .\OjoVecino.slnx
dotnet build .\OjoVecino.slnx -c Debug
dotnet run --project .\src\OjoVecino.API\OjoVecino.API.csproj
```

- Swagger (Dev/Staging): `/swagger`
- Health: `/health`

## 5) Pruebas

Las pruebas de integración usan **Testcontainers** (levantan SQL Server en Docker y aplican el DDL real).

```powershell
dotnet test .\OjoVecino.slnx -c Debug
```

## Seguridad (checklist sección 8)

- HTTPS + HSTS + redirección HTTPS.
- Cabeceras: `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer`.
- JWT con validación de issuer/audience/firma/expiración y `ClockSkew` 30s.
- Refresh tokens aleatorios (256-bit), guardados como hash SHA-256; rotación y revocación por reutilización.
- Rate limiting por políticas (login/registro/voto/creación/comentarios/lectura).
- CORS por orígenes configurados (sin `*` con credenciales).
- No se logran cuerpos en `/puntos-interes/buscar` y `/puntos-interes/duplicados`; sin body logging global.
- Evidencias: validación por magic bytes, re-encode sin EXIF/GPS, nombre en disco seguro.
- DB con login de aplicación mapeado a `rol_api` (nunca `sa`/`dbo`).

## Documentos

- `docs/ESPECIFICACION.md`: comportamiento esperado.
- `docs/SUPUESTOS.md`: supuestos menores.
- `docs/PROPUESTAS_DDL.md`: propuestas de cambio al DDL (no aplicadas).
