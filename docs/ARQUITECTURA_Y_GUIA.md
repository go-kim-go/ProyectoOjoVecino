# Ojo Vecino API — Contexto, arquitectura y decisiones

## 1. Contexto

**Ojo Vecino** es una API REST para reportar y dar seguimiento a incidencias comunitarias geolocalizadas (baches, luminarias, basura, etc.).

Capacidades principales:
- Registro/login de usuarios (JWT + refresh token).
- Catálogos y parámetros del sistema.
- Puntos de interés georreferenciados (búsqueda por radio, duplicados, detalle).
- Incidencias por punto (CRUD controlado), máquina de estados e historial.
- Votos a favor/en contra con promoción automática a prioridad urgente.
- Comentarios con evidencias (imágenes) y almacenamiento local abstraído.
- Remoción automática de incidencias pendientes sin votos (worker).
- Seguridad: roles, rate limiting, ProblemDetails, validaciones, privacidad de ubicación del consultante.

Fuentes de verdad:
- **Comportamiento/reglas**: `docs/ESPECIFICACION.md`.
- **Esquema BD**: `database/01_ojo_vecino_ddl.sql` (database-first, no migraciones EF).
- **Supuestos/propuestas DDL**: `docs/SUPUESTOS.md`, `docs/PROPUESTAS_DDL.md`.

## 2. Arquitectura

Solución .NET (`OjoVecino.slnx`) con capas:

```text
src/
  OjoVecino.Domain/         # Entidades, enums, value objects (GeoFactory), reglas de dominio
  OjoVecino.Application/    # Contratos (interfaces), DTOs, validadores, códigos de error
  OjoVecino.Infrastructure/ # EF Core DbContext/configuraciones, servicios, storage, worker, DI
  OjoVecino.API/            # Controllers, auth/JWT, middleware/ProblemDetails, Swagger, Program
tests/
  OjoVecino.UnitTests/
  OjoVecino.IntegrationTests/  # Testcontainers + DDL real
```

Dependencias (dirección):
- API -> Application + Infrastructure
- Infrastructure -> Application + Domain
- Application -> Domain
- Domain no depende de capas externas.

### Persistencia
- EF Core + SQL Server + NetTopologySuite (`Microsoft.EntityFrameworkCore.SqlServer.NetTopologySuite`).
- `OjoVecinoDbContext` con `IEntityTypeConfiguration<T>` por tabla/vista.
- `dbo.PuntoInteres` usa tipo espacial `geography` (SRID 4326) mapeado a `NetTopologySuite.Geometries.Point`.
- `dbo.vw_PuntoInteresResumen` se mapea como entidad de solo lectura (vista).
- El esquema se aplica con el DDL SQL; **no se usan migraciones EF**.

## 3. Decisiones de diseño/código relevantes (y por qué)

### 3.1 Database-first + DDL como verdad
- **Decisión**: no generar migraciones EF; ejecutar `database/01_ojo_vecino_ddl.sql`.
- **Por qué**: el spec lo exige y evita divergencia entre modelo EF y esquema SQL aprobado. Las pruebas de integración aplican el mismo DDL.

### 3.2 Geoespacial correcto (SRID 4326, lon/lat)
- **Decisión**: `GeoFactory.CrearPunto(latitud, longitud)` crea `Point(longitud, latitud) { SRID = 4326 }` y valida rangos / (0,0).
- **Por qué**: SQL Server `geography` y NetTopologySuite esperan coordenada X=longitud, Y=latitud; invertirlas produce distancias incorrectas. Centralizar evita errores repetidos.

### 3.3 Catálogos con sufijo `Catalogo`
- **Decisión**: entidades de tablas catálogo fijas se nombran `RolCatalogo`, `EstadoIncidenciaCatalogo`, etc., mientras los enums se llaman `Rol`, `EstadoIncidencia`, etc.
- **Por qué**: el spec define ambos conceptos; en C# no pueden coexistir con el mismo identificador en el mismo espacio de nombres.

### 3.4 Errores uniformes con ProblemDetails
- **Decisión**: middleware global devuelve `application/problem+json` con `code` y `traceId`; validaciones devuelven 400 con `errors`.
- **Por qué**: contrato consistente para web/móvil, facilita manejo de errores y diagnóstico sin filtrar detalles internos.

### 3.5 Auth JWT + refresh token con rotación
- **Decisión**: access token JWT corto (15 min, claims `sub/nameidentifier`, `role`, `jti`); refresh token aleatorio (256-bit), solo hash SHA-256 en BD, rotación en cada refresh y revocación de tokens activos ante reutilización.
- **Por qué**: reduce ventana de exposición del access token y permite detectar robo de refresh token. No se guardan refresh tokens en texto plano.

### 3.6 Autorización por rol y reglas de autoría
- **Decisión**: políticas/roles (`Ciudadano`, `Autoridad`, `Administrador`) en controllers; reglas de autoría en servicios (solo autor edita/cambia estado/valida resolución; admin puede respaldar T1-T4 si autor inactivo).
- **Por qué**: separa autenticación (quién eres) de autorización/reglas de negocio (qué puedes hacer sobre qué recurso).

### 3.7 Concurrencia y votos atómicos en SQL
- **Decisión**: votos usan SQL atómico (`UPDATE ... SET VotosAFavor = VotosAFavor + @delta`) y promoción a Urgente se hace con condición atómica + inserción de evento `CambioPrioridad` (una sola vez). Conflictos de unicidad (2601/2627) se reintentan como actualización.
- **Por qué**: evita lost updates bajo concurrencia y cumple el requisito de contador exacto / único evento de promoción.

### 3.8 Máquina de estados con historial
- **Decisión**: transiciones válidas según R5; `Resuelta` exige comentario con evidencia; reapertura limpia `FechaResolucion`; cambio de estado y fechas en operación consistente; se registra `IncidenciaHistorial`.
- **Por qué**: trazabilidad y consistencia de negocio (además de los CHECKs del DDL).

### 3.9 Evidencias seguras
- **Decisión**: no confiar en extensión/Content-Type; validar magic bytes (JPEG/PNG/WebP), re-encodear con ImageSharp eliminando EXIF/GPS/metadatos, limitar dimensiones, calcular SHA-256/bytes sobre contenido final, nombre en disco generado (`evidencias/{yyyy}/{MM}/{guid}.{ext}`).
- **Por qué**: previene archivos disfrazados, reduce riesgo de payloads maliciosos en metadatos y protege privacidad (GPS en EXIF).

### 3.10 Almacenamiento abstraído + compensación
- **Decisión**: `IFileStorageService` (implementación local en disco) guarda por clave relativa; BD guarda clave; URL pública se compone al responder. Si falla la BD tras guardar archivo, se compensa borrando archivos.
- **Por qué**: permite migrar a Blob/S3 sin cambiar BD y evita huérfanos archivo/BD.

### 3.11 Parámetros de sistema con caché
- **Decisión**: `IParametroSistemaProvider` con `IMemoryCache` (TTL 60s), validación al arranque e invalidación al actualizar parámetro.
- **Por qué**: parámetros afectan reglas (radio, umbral votos, límites de evidencia, etc.) y deben leerse rápido pero reflejar cambios administrativos.

### 3.12 Worker de remoción
- **Decisión**: `RemocionIncidenciasWorker` (BackgroundService) ejecuta al arrancar (catch-up) y diariamente a las 06:00 UTC; lógica en `IRemocionIncidenciasService` con SQL transaccional/idempotente.
- **Por qué**: cumple R9, evita carreras con votos y facilita probar la lógica sin depender del reloj del host.

### 3.13 Privacidad de ubicación del consultante
- **Decisión**: búsqueda por radio y duplicados son `POST` con coordenadas en body; no se logran cuerpos de esas rutas; no se persiste ubicación del consultante.
- **Por qué**: la ubicación del usuario consultante es sensible; la ubicación del `PuntoInteres` sí es dato del dominio.

### 3.14 Pruebas de integración realistas
- **Decisión**: Testcontainers + SQL Server real + ejecución del DDL real; `WebApplicationFactory` para pruebas HTTP.
- **Por qué**: valida comportamiento real (constraints, vistas, tipos `geography`, concurrencia SQL) mejor que mocks.

### 3.15 Transiciones de estado de incidencias

La gestión de incidencias contempla los estados `Pendiente`, `EnProceso`, `Resuelta` y `Removida`. Las transiciones permitidas son:

- `Pendiente` → `EnProceso`: el autor inicia la atención de la incidencia.
- `Pendiente` → `Resuelta`: requiere un comentario de validación con al menos una evidencia.
- `EnProceso` → `Resuelta`: requiere igualmente un comentario con evidencia.
- `Resuelta` → `EnProceso`: permite reabrir la incidencia cuando sea necesario.

El estado `Removida` solo puede ser asignado por el proceso automático del sistema y es definitivo. No se permiten otras transiciones ni cambios hacia el mismo estado actual.

## 4. Guía breve para implementar una app web + base de datos

### 4.1 Backend (este repo)
1. Levantar SQL Server (Docker) y aplicar `database/01_ojo_vecino_ddl.sql`.
2. Configurar env vars (connection string, JWT, seed admin, storage).
3. Ejecutar `OjoVecino.API`.
4. Exponer HTTPS detrás de reverse proxy (Nginx/IIS/Azure App Service) en producción.

### 4.2 Base de datos
- Usar SQL Server 2022+.
- Aplicar el DDL en una BD vacía.
- Crear login de app con permisos mínimos (rol `rol_api` indicado al final del DDL); no usar `sa`.
- Respaldos: BD + carpeta/blob de evidencias (las evidencias se referencian por clave en BD).

### 4.3 App web (frontend)
Stack sugerido: React/Next.js/Angular/Blazor WebAssembly.

Flujo recomendado:
1. **Auth**: pantalla registro/login. Guardar `accessToken` en memoria (o almacenamiento seguro según estrategia) y refresh token según política de cliente. Manejar 401 con refresh + reintento único.
2. **Mapa/listado**: usar `POST /api/v1/puntos-interes/buscar` con lat/lon/radio. Mostrar puntos y estado derivado.
3. **Detalle de punto**: `GET /api/v1/puntos-interes/{id}` + `GET /api/v1/puntos-interes/{id}/incidencias`.
4. **Crear reporte**: formulario que crea punto+incidencia inicial (`POST /puntos-interes`) o incidencia en punto existente.
5. **Interacción**: votos (`PUT/DELETE /incidencias/{id}/voto`), comentarios y evidencias (`POST /incidencias/{id}/comentarios` multipart).
6. **Gestión**: vista “mis incidencias”, cambio de estado, historial.
7. **Admin**: panel para usuarios/categorías/parámetros.

Consideraciones frontend:
- Manejar `ProblemDetails` (`code`, `errors`, `traceId`) para mensajes claros.
- Respetar paginación.
- Para mapa, enviar coordenadas en body (no en querystring) como pide la API.
- No exponer ubicación del usuario en logs/analytics innecesarios.
- Mostrar estados/prioridades con los catálogos de `/api/v1/catalogos`.

### 4.4 Producción (mínimo)
- Secretos en Key Vault/variables de entorno.
- HTTPS, HSTS, CORS restringido al dominio web.
- Swagger deshabilitado.
- Storage de evidencias en disco persistente o Blob/S3 (implementando `IFileStorageService`).
- Observabilidad: logs estructurados + métricas/health checks.
