# Smoke manual (levantar BD, API y probar endpoints)

Guía práctica para levantar Ojo Vecino localmente y hacer una prueba manual rápida de los endpoints.

## Prerrequisitos

- .NET SDK 10+ (el proyecto compila en `net10.0`).
- Docker Desktop.
- `sqlcmd` (opcional, pero recomendado) o SSMS/Azure Data Studio.

## 1. Levantar la base de datos (SQL Server en Docker)

Desde la raíz del repo:

```powershell
cd "C:\Users\pc\Desktop\Proyecto Ojo Vecino"
docker compose up -d
```

Esto levanta SQL Server 2022 en `localhost:14333` (credenciales de desarrollo definidas en `docker-compose.yml`).

Para verificar:

```powershell
docker ps
```

## 2. Crear la base de datos y aplicar el DDL

El esquema es **database-first**: se crea solo con el script DDL (no migraciones EF).

```powershell
sqlcmd -S localhost,14333 -U sa -P "OjoVecino_Dev2026!" -Q "CREATE DATABASE OjoVecino;"
sqlcmd -S localhost,14333 -U sa -P "OjoVecino_Dev2026!" -d OjoVecino -i "database/01_ojo_vecino_ddl.sql"
```

Si la BD ya existe, omite el `CREATE DATABASE` y ejecuta solo el script DDL sobre la BD deseada.

> Alternativa: abrir `database/01_ojo_vecino_ddl.sql` en SSMS/Azure Data Studio y ejecutarlo contra la BD.

## 3. Configurar variables de entorno

En la **misma terminal** donde ejecutarás la API:

```powershell
$env:ConnectionStrings__OjoVecinoDb = "Server=localhost,14333;Database=OjoVecino;User Id=sa;Password=OjoVecino_Dev2026!;TrustServerCertificate=True;Encrypt=True"
$env:Jwt__Key = "CLAVE_LOCAL_DE_PRUEBA_MINIMO_32_BYTES_123456"
$env:Jwt__Issuer = "OjoVecino"
$env:Jwt__Audience = "OjoVecino.Clientes"
$env:Seed__AdminEmail = "admin@ojo-vecino.local"
$env:Seed__AdminPassword = "Admin12345!"
```

Notas:
- Para smoke local se puede usar `sa`; en entorno real la app debe usar un login mapeado a `rol_api` (ver comentario al final del DDL), nunca `sa`/`dbo`.
- `Jwt__Key` debe ser >= 32 bytes y no debe commitearse.
- El admin semilla se crea al arrancar si `Seed:AdminPassword` está configurado.

## 4. Levantar la API

```powershell
dotnet restore .\OjoVecino.slnx
dotnet build .\OjoVecino.slnx -c Debug
dotnet run --project .\src\OjoVecino.API\OjoVecino.API.csproj --launch-profile https
```

URLs por defecto (`src/OjoVecino.API/Properties/launchSettings.json`):
- HTTPS: `https://localhost:7008`
- HTTP: `http://localhost:5265`
- Swagger (Dev/Staging): `https://localhost:7008/swagger`
- Health: `https://localhost:7008/health`

## 5. Smoke manual en Swagger

Abre Swagger y prueba este flujo:

### 5.1 Salud
- `GET /health` → `Healthy`.

### 5.2 Auth / usuario
- `POST /api/v1/auth/registro` (ciudadano)
  ```json
  {
    "nombre": "Juan",
    "apellido": "Perez",
    "email": "juan@test.local",
    "password": "Pass12345!"
  }
  ```
- `POST /api/v1/auth/login`
  ```json
  { "email": "juan@test.local", "password": "Pass12345!" }
  ```
- Copia `accessToken` y en Swagger usa **Authorize** con:
  ```text
  Bearer <accessToken>
  ```
- `GET /api/v1/usuarios/me` → perfil del usuario autenticado.

### 5.3 Catálogos
- `GET /api/v1/catalogos` (anónimo).

### 5.4 Puntos e incidencias
- `POST /api/v1/puntos-interes` (Ciudadano)
  ```json
  {
    "nombre": "Bache calle 1",
    "descripcion": "Bache grande",
    "direccion": "Calle 1",
    "latitud": 18.4861,
    "longitud": -69.9312,
    "incidencia": {
      "titulo": "Bache profundo",
      "descripcion": "Peligroso para vehículos",
      "idCategoria": 1
    }
  }
  ```
- `POST /api/v1/puntos-interes/buscar`
  ```json
  {
    "latitud": 18.4861,
    "longitud": -69.9312,
    "radioMetros": 500,
    "soloAbiertos": true,
    "pagina": 1,
    "tamanoPagina": 20
  }
  ```
- `POST /api/v1/puntos-interes/duplicados` con `{ "latitud": 18.4861, "longitud": -69.9312 }`.
- `GET /api/v1/puntos-interes/{id}`.
- `POST /api/v1/puntos-interes/{id}/incidencias` para crear otra incidencia.

### 5.5 Votos
- Registra/loguea **otro** usuario ciudadano (el autor no puede votar su incidencia).
- `PUT /api/v1/incidencias/{id}/voto` body: `{ "esAFavor": true }`.
- `DELETE /api/v1/incidencias/{id}/voto` para retirar.

### 5.6 Comentarios y evidencias
- `POST /api/v1/incidencias/{id}/comentarios` (multipart/form-data).
  - Campos: `IdTipoComentario` (1=General, 2=Avance, 3=PropuestaResolucion), `Contenido`.
  - Archivos: adjuntar imagen JPEG/PNG/WebP real.
- `GET /api/v1/incidencias/{id}/comentarios`.

### 5.7 Estados / historial
- `PUT /api/v1/incidencias/{id}/estado` (autor).
  - Ejemplo a En Proceso: `{ "idEstadoNuevo": 2, "idComentarioResolucion": null }`
  - Para Resuelta (`3`) se requiere `idComentarioResolucion` de un comentario con evidencia.
- `GET /api/v1/incidencias/{id}/historial`.

### 5.8 Admin
- Login con admin semilla (`admin@ojo-vecino.local` / `Admin12345!`).
- `GET /api/v1/admin/usuarios`
- `PATCH /api/v1/admin/usuarios/{id}/rol` / `/activo`
- `GET/POST/PUT /api/v1/admin/categorias`
- `GET/PUT /api/v1/admin/parametros`

## 6. Pruebas automatizadas (integración)

Requieren Docker (Testcontainers levanta SQL Server y aplica el DDL):

```powershell
dotnet test .\OjoVecino.slnx -c Debug
```

## 7. Apagar / limpiar

```powershell
docker compose down
# Para borrar también datos:
docker compose down -v
```

## Problemas comunes

- **401/403**: token faltante/expirado o rol incorrecto. Rehacer login y revisar `Authorize`.
- **Error de conexión a BD**: confirmar contenedor arriba (`docker ps`) y cadena `ConnectionStrings__OjoVecinoDb`.
- **Swagger no visible**: solo está habilitado en `Development`/`Staging`.
- **Fallo en tests de integración**: Docker Desktop debe estar corriendo.
- **409 en transición/voto/comentario**: revisar reglas de negocio (estado actual, autor, evidencia para resolver, etc.); el `ProblemDetails` incluye `code`.
