# Especificación Técnica y Guía de Implementación — API REST "Ojo Vecino"

**Versión 2 · Sistema de Gestión y Seguimiento de Incidencias Comunitarias**

Documentos que acompañan a este archivo y que el agente debe tener disponibles:

| Archivo | Ubicación sugerida en el repositorio | Rol |
|---|---|---|
| `01_ojo_vecino_ddl.sql` | `database/01_ojo_vecino_ddl.sql` | **Fuente de verdad de la estructura de la base de datos** |
| Este documento | `docs/ESPECIFICACION.md` | Fuente de verdad del **comportamiento** de la API |

---

## 0. Instrucciones de trabajo para el agente

1. **Fuente de verdad.** La estructura (tablas, columnas, restricciones, índices, vista, seeds, permisos) la define el DDL. El comportamiento (endpoints, reglas, seguridad) lo define este documento. **No modifiques el DDL.** Si crees que necesita un cambio, regístralo en `docs/PROPUESTAS_DDL.md` y sigue trabajando con el DDL actual.
2. **No inventes.** Si algo no está cubierto aquí y es relevante, detente y pregunta. Si es un detalle menor, elige la opción más conservadora, regístrala en `docs/SUPUESTOS.md` y continúa.
3. **Trabaja por pasos** (sección 11). Al terminar cada paso: la solución compila, las pruebas pasan, entregas un resumen breve (qué hiciste, qué supusiste) y **esperas confirmación** antes de seguir.
4. **Idioma.** Entidades, propiedades, DTOs y rutas en español, igual que la base de datos (`Incidencia`, `VotosAFavor`, `/puntos-interes`). Sufijos técnicos en inglés (`Service`, `Controller`, `Options`). Mensajes de error al cliente en español.
5. **Las decisiones de producto marcadas con 🔶** están en la sección 10. Impleméntalas tal como están escritas; el autor del proyecto puede cambiarlas después.

---

## 1. Rol y objetivo

Actúa como **Arquitecto de Software Senior y Desarrollador Backend especializado en .NET (C#)**. Construye desde cero la API REST centralizada de **Ojo Vecino**, respetando las reglas de negocio, el DDL entregado, las políticas de seguridad y los flujos transaccionales de este documento.

La API sirve simultáneamente a una aplicación web (React + Vite) y a una aplicación móvil (React Native). Debe ser modular, segura, tolerante a concurrencia y **sin triggers** en la base de datos.

---

## 2. Dominio, roles y permisos

**Ojo Vecino** es una plataforma cívica georreferenciada: los ciudadanos reportan, votan y dan seguimiento a problemas urbanos, y la información sirve de consulta pública para autoridades locales.

### Distinción fundamental

1. **Punto de Interés (`PuntoInteres`):** lugar físico georreferenciado (*Parque Duarte*, *Esquina Calle Sánchez con Independencia*). Solo describe el lugar. Está versionado con una tabla temporal de SQL Server (RN-07) y **no tiene estado propio**: su estado se deriva en la vista `vw_PuntoInteresResumen` a partir de sus incidencias vigentes (RN-11).
2. **Incidencia (`Incidencia`):** problema concreto en un punto (*Luminaria apagada*, *Filtrante obstruido*). Estados, prioridad, votos, comentarios, evidencias e historial cuelgan de la incidencia. Un punto nace siempre con al menos una incidencia, en la misma transacción.

### Matriz de permisos

| Acción | Anónimo | Ciudadano (1) | Autoridad (2) | Administrador (3) |
|---|:--:|:--:|:--:|:--:|
| Consultar puntos, incidencias vigentes, votos, comentarios y evidencias | ✔ | ✔ | ✔ | ✔ |
| Registrar punto de interés / incidencia | – | ✔ | – | – |
| Editar datos del punto | – | solo su autor | – | – |
| Editar incidencia (solo `Pendiente`) | – | solo su autor | – | – |
| Cambiar estado / validar resolución | – | solo su autor | – | 🔶 respaldo si el autor está inactivo |
| Votar | – | ✔ (no el autor) | – | – |
| Comentar y adjuntar evidencias | – | ✔ (tipos 1, 2, 3) | 🔶 ✔ (tipos 1, 2) | – |
| Gestionar categorías y parámetros | – | – | – | ✔ |
| Gestionar usuarios (rol, activo) | – | – | – | ✔ |

---

## 3. Stack y arquitectura

| Aspecto | Decisión |
|---|---|
| Framework | ASP.NET Core Web API, .NET 8 o 9 |
| Arquitectura | Limpia pragmática **sin DDD**: `Domain`, `Application` (servicios, DTOs, validadores), `Infrastructure`, `API`. Inyección de dependencias nativa por servicios |
| Base de datos | SQL Server (el DDL es compatible con 2019+; objetivo de desarrollo y producción: 2022). Collation `Modern_Spanish_100_CI_AI` |
| Acceso a datos | EF Core + `Microsoft.EntityFrameworkCore.SqlServer.NetTopologySuite`. **Database-first: no uses migraciones de EF Core.** El esquema se crea solo con el script DDL. Para operaciones atómicas críticas (votos, remoción) usa SQL parametrizado (`ExecuteSqlInterpolatedAsync` / `FromSql`) |
| Validación | FluentValidation |
| Mapeo | Manual o Mapperly (generador en compilación). **No uses AutoMapper ni MediatR** (licenciamiento comercial) |
| Autenticación | JWT Bearer de corta duración + refresh tokens revocables (`TokenRefresco`, hash SHA-256) |
| Hash de contraseñas | BCrypt (`BCrypt.Net-Next`, work factor 12) |
| Imágenes | Librería de procesamiento de imágenes para re-codificar y quitar metadatos (ImageSharp —revisar su licencia— o Magick.NET) |
| Archivos | Interfaz `IFileStorageService`: disco local en desarrollo, Azure Blob o S3 en producción. **Nunca binarios en SQL Server** |
| Segundo plano | `BackgroundService` nativo. Sin SQL Agent ni triggers |
| Límite de peticiones | `Microsoft.AspNetCore.RateLimiting` nativo |
| Contrato | OpenAPI/Swagger con soporte JWT (solo habilitado en Desarrollo y Staging) |
| Pruebas | xUnit, `WebApplicationFactory`, **Testcontainers para SQL Server** (EF InMemory y SQLite no soportan `geography`, tablas temporales ni `ROWVERSION`) |

---

## 4. Base de datos

### 4.1 Resumen del DDL (`01_ojo_vecino_ddl.sql`)

El script es de ejecución única sobre una base `OjoVecino` vacía. Crea 15 tablas de negocio, la tabla de historial temporal `PuntoInteresHistorial`, una vista, seeds y el rol `rol_api`.

| Tabla | Notas relevantes |
|---|---|
| `Rol`, `EstadoIncidencia`, `PrioridadIncidencia`, `TipoComentario`, `TipoEventoHistorial` | Catálogos fijos: `TINYINT` **sin** `IDENTITY`, mapeados a `enum : byte`. `rol_api` tiene `INSERT/UPDATE/DELETE` denegado |
| `CategoriaIncidencia` | `SMALLINT IDENTITY`, `Nombre` único, `Activo`. Catálogo dinámico gestionado por el administrador |
| `ParametroSistema` | `Clave` única, `Valor NVARCHAR(200)`, `Descripcion` |
| `Usuario` | `Email` **NOT NULL y único** (identificador de login), `Telefono` opcional y no único, `PasswordHash VARCHAR(256)`, `IdRol` (default 1), `Activo` |
| `TokenRefresco` | `BIGINT IDENTITY`, `TokenHash CHAR(64)` único, `FechaExpiracion`, `FechaRevocacion` |
| `PuntoInteres` | **Tabla temporal** (`ValidoDesde`/`ValidoHasta` ocultas, `DATETIME2(7)`). `Ubicacion GEOGRAPHY NOT NULL` con CHECK (`SRID 4326`, tipo `Point`). `IdUsuarioAutor`, `Activo`. Índice espacial `SIX_PuntoInteres_Ubicacion` |
| `Incidencia` | `IdPuntoInteres`, `IdCategoria`, `IdEstado` (default 1), `IdPrioridad` (default 1), `IdUsuarioAutor`, `Titulo` (200), `Descripcion` (2000), `VotosAFavor`, `VotosEnContra`, `FechaRegistro`, `FechaResolucion`, `FechaRemocion`, `RowVersion`. CHECK: votos ≥ 0; `FechaResolucion` no nula **si y solo si** estado = 3; `FechaRemocion` no nula **si y solo si** estado = 4 |
| `VotoIncidencia` | `UNIQUE (IdIncidencia, IdUsuario)`, `EsAFavor`, `FechaVoto`, `FechaModificacion` |
| `Comentario` | `IdTipoComentario`, `Contenido NVARCHAR(2000)`, `Fecha` |
| `Evidencia` | Siempre ligada a un **comentario** (`IdComentario`). `UrlArchivo NVARCHAR(500)`, `NombreOriginal`, `TipoMime`, `Bytes INT > 0`, `HashSha256 CHAR(64)`, `FechaCarga` |
| `IncidenciaHistorial` | **Solo inserción** (`rol_api` tiene `UPDATE/DELETE` denegado). `IdUsuario NULL` = acción del sistema. Incluye `IdComentario` (comentario que validó la resolución), estados/prioridades/categorías anterior y nueva, `Detalle NVARCHAR(500)` |
| `vw_PuntoInteresResumen` | Puntos activos con al menos una incidencia no `Removida`. Expone `Ubicacion`, conteos (`IncidenciasVigentes`, `IncidenciasAbiertas`, `IncidenciasUrgentes`), `VotosAFavor`, `VotosEnContra` y `EstadoDerivado` (`Con incidencias abiertas` / `Atendido`) |

### 4.2 Convenciones

* Esquema `dbo`, tablas en `PascalCase` singular.
* Fechas `DATETIME2(0)` en **UTC**. En C#, usa `DateTime.UtcNow`; en SQL, `SYSUTCDATETIME()`.
* **Cero borrados físicos** en entidades de negocio (se usa `Activo = 0` o estado `Removida`). Excepciones: `VotoIncidencia` (retiro de voto) y `TokenRefresco` (limpieza de tokens vencidos, opcional).
* `IncidenciaHistorial` es append-only.

Enums en C# (`enum : byte`), con los mismos IDs que los seeds:

```csharp
enum Rol                 : byte { Ciudadano = 1, Autoridad = 2, Administrador = 3 }
enum EstadoIncidencia    : byte { Pendiente = 1, EnProceso = 2, Resuelta = 3, Removida = 4 }
enum PrioridadIncidencia : byte { Normal = 1, Urgente = 2 }
enum TipoComentario      : byte { General = 1, Avance = 2, PropuestaResolucion = 3 }
enum TipoEventoHistorial : byte { Creacion = 1, CambioEstado = 2, CambioPrioridad = 3,
                                  CambioCategoria = 4, Edicion = 5, Remocion = 6 }
```

### 4.3 Mapeo en EF Core (database-first)

* `PuntoInteres`: `ToTable("PuntoInteres", t => t.IsTemporal(p => { p.UseHistoryTable("PuntoInteresHistorial", "dbo"); p.HasPeriodStart("ValidoDesde"); p.HasPeriodEnd("ValidoHasta"); }))`.
* `Ubicacion`: propiedad `Point` con `HasColumnType("geography")`. Usa una `GeometryFactory` con `SRID = 4326`.
* `Incidencia.RowVersion`: `.IsRowVersion()`.
* Columnas con default en BD (`FechaRegistro`, `Fecha`, `FechaCarga`, `FechaVoto`, `FechaEvento`): `.HasDefaultValueSql("SYSUTCDATETIME()")` y `ValueGeneratedOnAdd()`.
* `PuntoInteresResumen`: entidad de solo lectura (`HasNoKey().ToView("vw_PuntoInteresResumen")`) que **incluye `Ubicacion` como `Point`**, para poder usar `IsWithinDistance` y `Distance`.
* Todas las FK con `DeleteBehavior.NoAction`.
* **Fechas con `Kind`:** EF Core devuelve `DateTime` con `Kind = Unspecified`. Registra un `ValueConverter` global que marque `Kind = Utc` al leer, para que se serialicen con `Z`.

### 4.4 Parámetros del sistema

Se leen mediante `IParametroSistemaProvider` con `IMemoryCache` (TTL de 60 s, invalidado al actualizar un parámetro). **Al iniciar la API se validan todas las claves**: si falta alguna o no se puede interpretar, la aplicación falla al arrancar.

| Clave | Valor inicial | Tipo y validación al actualizar |
|---|---|---|
| `UmbralVotosUrgente` | `20` | entero ≥ 1. Se pasa a Urgente cuando `VotosAFavor` **supera** este valor |
| `DiasSinVotosRemocion` | `30` | entero ≥ 1 |
| `RadioDuplicadosMetros` | `50` | entero ≥ 1 |
| `TamanoMaximoEvidenciaMB` | `10` | entero ≥ 1 |
| `TiposMimePermitidos` | `image/jpeg,image/png,image/webp` | lista separada por comas; solo valores que el sistema sabe validar y re-codificar |
| `MaxEvidenciasPorComentario` | `5` | entero ≥ 1 |
| `RadioBusquedaPorDefectoMetros` | `1000` | entero ≥ 1 y ≤ `RadioBusquedaMaximoMetros` |
| `RadioBusquedaMaximoMetros` | `10000` | entero ≥ `RadioBusquedaPorDefectoMetros` |
| `MaxResultadosBusqueda` | `200` | entero ≥ 1 |

### 4.5 Limitaciones del DDL a tener en cuenta (no las corrijas; solo respétalas)

1. `IncidenciaHistorial.Detalle` mide 500 caracteres y `Incidencia.Descripcion` 2000: **el texto anterior de una descripción editada no se puede conservar** (ver R6). Mejora posible: hacer `Incidencia` temporal o ampliar `Detalle`.
2. `rol_api` tiene `DELETE` sobre casi todo el esquema. La regla de "cero borrados físicos" se cumple solo desde la aplicación. Mejora posible: `DENY DELETE` en `Usuario`, `PuntoInteres`, `Incidencia`, `Comentario`, `Evidencia` y `CategoriaIncidencia`.
3. `Usuario` no tiene columnas para bloqueo por intentos fallidos. Se resuelve con *rate limiting* (sección 8).

---

## 5. Convenciones de la API

* **Base:** `/api/v1`. JSON en `camelCase`. Enums expuestos como `idEstado` (número) más `estado` (nombre).
* **Fechas:** ISO 8601 en UTC con sufijo `Z` (`2026-12-06T14:30:00Z`).
* **Coordenadas:** `{ "latitud": 18.4663, "longitud": -69.2995 }`. Ver R1.
* **Paginación:** parámetros `pagina` (≥ 1, por defecto 1) y `tamanoPagina` (por defecto 20, máximo 50). Respuesta: `{ "items": [], "pagina": 1, "tamanoPagina": 20, "totalItems": 0, "totalPaginas": 0 }`.
* **Errores:** siempre `ProblemDetails` (RFC 7807) con dos extensiones: `code` (cadena estable, legible por máquina, p. ej. `TRANSICION_INVALIDA`) y, en errores de validación, `errors` por campo. Mensajes en español.

| HTTP | Cuándo |
|---|---|
| 400 | Datos mal formados o que no cumplen validación (FluentValidation), coordenadas inválidas, radio fuera de rango |
| 401 | Sin token, token inválido o credenciales incorrectas |
| 403 | Autenticado pero sin permiso o sin ser el autor (incluye "el autor no puede votar su propia incidencia") |
| 404 | El recurso no existe **o no es visible para quien consulta** (p. ej. incidencia `Removida` para un anónimo) |
| 409 | Conflicto de estado: transición inválida, incidencia no votable, duplicado (email, nombre de categoría), conflicto de concurrencia |
| 429 | Límite de peticiones excedido (incluye `Retry-After`) |

* **Privacidad en las respuestas:** nunca se exponen `Email`, `Telefono` ni `PasswordHash` de otros usuarios. El autor público se muestra como `{ idUsuario, nombre, inicialApellido }`. Usa DTOs de entrada y salida separados de las entidades (nada de *mass assignment*).
* `PUT` y `DELETE` son idempotentes.
* Los parámetros de ruta de id se restringen (`{id:int}`) para evitar choques con rutas como `/incidencias/mias`.

---

## 6. Catálogo de endpoints

### Autenticación y usuario

| Método | Ruta | Acceso | Descripción | Respuestas |
|---|---|---|---|---|
| POST | `/auth/registro` | Anónimo | Crea usuario con rol Ciudadano. Email recortado y en minúsculas | 201, 400, 409 `EMAIL_DUPLICADO`, 429 |
| POST | `/auth/login` | Anónimo | Email + contraseña → access token + refresh token. Mensaje genérico ante fallo (no revela si el email existe) | 200, 401, 429 |
| POST | `/auth/refresh` | Anónimo | Rota el refresh token (ver sección 8) | 200, 401 |
| POST | `/auth/logout` | Autenticado | Revoca el refresh token enviado | 204 |
| GET | `/usuarios/me` | Autenticado | Perfil propio (incluye email y teléfono) | 200 |

### Administración

| Método | Ruta | Acceso | Descripción | Respuestas |
|---|---|---|---|---|
| GET | `/admin/usuarios` | Admin | Lista paginada; filtro opcional por email | 200 |
| PUT | `/admin/usuarios/{id}/rol` | Admin | Body `{ idRol }`. No permitido sobre uno mismo | 204, 403, 404, 409 |
| PUT | `/admin/usuarios/{id}/activo` | Admin | Body `{ activo }`. Desactivar revoca todos sus refresh tokens. No permitido sobre uno mismo | 204, 403, 404 |
| GET | `/admin/categorias` | Admin | Todas, incluidas inactivas | 200 |
| POST | `/admin/categorias` | Admin | Body `{ nombre }` | 201, 400, 409 |
| PUT | `/admin/categorias/{id}` | Admin | Body `{ nombre, activo }`. Sin `DELETE`. Desactivar una categoría en uso es válido: las incidencias existentes la conservan, las nuevas no pueden usarla | 204, 404, 409 |
| GET | `/admin/parametros` | Admin | Lista de parámetros | 200 |
| PUT | `/admin/parametros/{clave}` | Admin | Body `{ valor }`. Valida tipo y rango según 4.4 e invalida la caché | 204, 400, 404 |

### Catálogos y salud

| Método | Ruta | Acceso | Descripción | Respuestas |
|---|---|---|---|---|
| GET | `/catalogos` | Anónimo | Estados, prioridades, tipos de comentario y categorías **activas** en una sola respuesta | 200 |
| GET | `/health` | Anónimo | Liveness/readiness (incluye ping a la BD). Fuera de `/api/v1` | 200, 503 |

### Puntos de interés

| Método | Ruta | Acceso | Descripción | Respuestas |
|---|---|---|---|---|
| POST | `/puntos-interes/buscar` | Anónimo | 🔶 Búsqueda por radio sobre `vw_PuntoInteresResumen`. Body: `{ latitud, longitud, radioMetros?, soloAbiertos?, pagina, tamanoPagina }`. Ordenado por distancia, con `distanciaMetros` en cada ítem | 200, 400 |
| POST | `/puntos-interes/duplicados` | Ciudadano | 🔶 Body `{ latitud, longitud }`. Consulta la **tabla** `PuntoInteres` (`Activo = 1`, no la vista) dentro de `RadioDuplicadosMetros`. Máximo 10, con distancia, nombre, descripción y dirección | 200, 400 |
| POST | `/puntos-interes` | Ciudadano | Crea punto + incidencia inicial + historial en una transacción (R2) | 201, 400 |
| GET | `/puntos-interes/{id}` | Anónimo | Detalle desde la vista. 404 si no tiene incidencias vigentes | 200, 404 |
| PUT | `/puntos-interes/{id}` | Autor del punto | Body `{ nombre, descripcion, direccion? }`. 🔶 La ubicación no es editable | 200, 400, 403, 404 |

### Incidencias

| Método | Ruta | Acceso | Descripción | Respuestas |
|---|---|---|---|---|
| POST | `/puntos-interes/{id}/incidencias` | Ciudadano | Nueva incidencia en un punto existente y activo. Genera evento `Creacion` | 201, 400, 404 |
| GET | `/puntos-interes/{id}/incidencias` | Anónimo | Incidencias vigentes (no `Removida`). Filtros `idEstado`, `idPrioridad`; orden por fecha o votos | 200, 404 |
| GET | `/incidencias/mias` | Ciudadano | Incidencias propias, **incluidas** las `Removida` | 200 |
| GET | `/incidencias/{id}` | Anónimo | Detalle con conteos. Si hay sesión incluye `miVoto` (`null`/`true`/`false`) y `esAutor`. `Removida`: solo autor y Admin; para el resto, 404 | 200, 404 |
| GET | `/incidencias/{id}/historial` | Anónimo | Línea de tiempo (`IncidenciaHistorial`) | 200, 404 |
| PUT | `/incidencias/{id}` | Autor | Body `{ titulo, descripcion, idCategoria }`. Solo en `Pendiente` (R6) | 200, 400, 403, 404, 409 |
| PUT | `/incidencias/{id}/estado` | Autor (🔶 o Admin si el autor está inactivo) | Body `{ idEstado, idComentario? }`. Máquina de estados (R5) | 200, 400, 403, 404, 409 |
| PUT | `/incidencias/{id}/voto` | Ciudadano no autor | Body `{ esAFavor }`. Crea o cambia el voto (R4) | 200, 403, 404, 409 |
| DELETE | `/incidencias/{id}/voto` | Ciudadano | Retira el voto (si no existe, 204 igualmente) | 204, 404, 409 |

### Comentarios y evidencias

| Método | Ruta | Acceso | Descripción | Respuestas |
|---|---|---|---|---|
| GET | `/incidencias/{id}/comentarios` | Anónimo | Paginado, del más antiguo al más reciente. Cada comentario incluye sus evidencias (`id`, `url`, `nombreOriginal`, `tipoMime`, `bytes`) | 200, 404 |
| POST | `/incidencias/{id}/comentarios` | Ciudadano / Autoridad | `multipart/form-data`: `idTipoComentario`, `contenido`, `archivos[]` (0 a `MaxEvidenciasPorComentario`) | 201, 400, 403, 404, 409 |

**Ejemplos de cuerpo**

`POST /api/v1/puntos-interes`

```json
{
  "nombre": "Parque Duarte",
  "descripcion": "Parque central del sector, junto a la iglesia.",
  "direccion": "Calle Duarte esq. Independencia",
  "latitud": 18.4663,
  "longitud": -69.2995,
  "incidencia": {
    "titulo": "Luminaria apagada",
    "descripcion": "La luminaria del lado norte lleva una semana sin funcionar.",
    "idCategoria": 2
  }
}
```

`PUT /api/v1/incidencias/42/estado`

```json
{ "idEstado": 3, "idComentario": 118 }
```

---

## 7. Reglas de negocio

### R1. Coordenadas
* En JSON se usan siempre `latitud` y `longitud` explícitas.
* Validar `latitud ∈ [-90, 90]`, `longitud ∈ [-180, 180]` y rechazar `(0, 0)` con 400.
* **Cuidado:** `NetTopologySuite.Geometries.Point` recibe `(X, Y) = (longitud, latitud)`, con `SRID = 4326`. Centraliza la construcción de puntos en un único método (`GeoFactory.CrearPunto(latitud, longitud)`) y no construyas `Point` en ningún otro lugar.

### R2. Alta de punto de interés (RF-01, D-07)
* El endpoint `duplicados` es **orientativo**: el cliente decide si crea el punto o reutiliza uno existente. La API no bloquea la creación por cercanía.
* `POST /puntos-interes` ejecuta en **una sola transacción** (`BeginTransactionAsync`): inserta `PuntoInteres` (autor = usuario actual), inserta la primera `Incidencia` (`Pendiente`, `Normal`, autor = usuario actual) e inserta el evento `Creacion` en `IncidenciaHistorial` (`IdUsuario` = usuario actual, `IdEstadoNuevo = 1`, `IdPrioridadNueva = 1`, `IdCategoriaNueva`). Si algo falla, no queda nada.
* La categoría debe estar `Activo = 1`.
* `POST /puntos-interes/{id}/incidencias` hace lo mismo para la incidencia y su evento `Creacion`; el punto debe tener `Activo = 1`.

### R3. Búsqueda por radio (RF-05)
* Usa `vw_PuntoInteresResumen` con `IsWithinDistance` y ordena con `Distance` (metros, geografía).
* Si `radioMetros` no viene, usa `RadioBusquedaPorDefectoMetros`. Si supera `RadioBusquedaMaximoMetros`, responde 400.
* El conjunto de resultados se limita a `MaxResultadosBusqueda` **antes** de paginar.
* Verifica con un plan de ejecución que la consulta aprovecha `SIX_PuntoInteres_Ubicacion`.

### R4. Votación y prioridad automática (RN-08)
* Un voto por usuario e incidencia (`UNIQUE (IdIncidencia, IdUsuario)`). Solo vota el rol Ciudadano. **El autor no puede votar su incidencia: 403** (`code: AUTOR_NO_PUEDE_VOTAR`). Solo se vota si `IdEstado IN (1, 2)`; en otro caso, 409.
* `PUT .../voto` es idempotente: si el voto ya existe con el mismo sentido, responde 200 sin tocar contadores. Si cambia de sentido, ajusta **ambos** contadores. `DELETE .../voto` borra la fila y descuenta.
* Todo en **una transacción**. Los contadores se actualizan con SQL atómico (no leas el valor, lo incrementes en memoria y lo guardes):

```sql
-- Alta de voto a favor (delta: @DeltaFavor, @DeltaContra ∈ {-1, 0, 1})
UPDATE dbo.Incidencia
SET    VotosAFavor   = VotosAFavor   + @DeltaFavor,
       VotosEnContra = VotosEnContra + @DeltaContra
WHERE  IdIncidencia = @IdIncidencia AND IdEstado IN (1, 2);
-- 0 filas afectadas → incidencia inexistente o no votable → revertir y responder 404/409

-- Promoción automática: condicional y atómica
UPDATE dbo.Incidencia
SET    IdPrioridad = 2
WHERE  IdIncidencia = @IdIncidencia AND IdPrioridad = 1 AND VotosAFavor > @UmbralVotosUrgente;
-- Si @@ROWCOUNT = 1 → insertar evento CambioPrioridad en IncidenciaHistorial
--   (IdUsuario = NULL, IdPrioridadAnterior = 1, IdPrioridadNueva = 2,
--    Detalle = N'Promoción automática por votos')
```

* Promover cuando `VotosAFavor > UmbralVotosUrgente` (con 20 de umbral, el voto n.º 21). **Nunca vuelve a Normal automáticamente**, aunque se retiren votos.
* La condición `IdPrioridad = 1` dentro del `UPDATE` garantiza que, con votos concurrentes, el evento `CambioPrioridad` se inserte **una sola vez**.
* Si dos peticiones del mismo usuario chocan en el índice único (errores SQL **2627 y 2601**), captura la excepción y reintenta **una vez** la operación completa como actualización.
* La respuesta devuelve los contadores y `miVoto` actualizados.

### R5. Máquina de estados (RF-06, RF-07)

| ID | Desde | Hacia | Quién | Condiciones y efectos |
|---|---|---|---|---|
| T1 | Pendiente (1) | EnProceso (2) | Autor | Evento `CambioEstado` |
| T2 | EnProceso (2) | Resuelta (3) | Autor | Requiere `idComentario` (R5.1). `FechaResolucion = UTC ahora`. Evento `CambioEstado` con `IdComentario` |
| T3 | Pendiente (1) | Resuelta (3) | Autor | Igual que T2 |
| T4 | Resuelta (3) | EnProceso (2) | Autor | Reapertura. `FechaResolucion = NULL`. Evento `CambioEstado` |
| T5 | Pendiente (1) | Removida (4) | **Solo el sistema** | Ver R9. Estado final |

* **Cualquier otra combinación devuelve 409** (`code: TRANSICION_INVALIDA`): incluye `EnProceso → Pendiente`, `Resuelta → Pendiente`, cualquier salida desde `Removida`, pedir `Removida` por la API, o pedir el mismo estado actual.
* **R5.1 Comentario de validación:** si falta `idComentario` en T2/T3 → 400. Si el comentario no pertenece a esa incidencia o no tiene al menos una `Evidencia` → 409 (`code: COMENTARIO_SIN_EVIDENCIA`). 🔶 Puede ser de cualquier tipo y de cualquier autor.
* El cambio de estado y de `FechaResolucion` ocurren **en la misma sentencia `UPDATE`**; de lo contrario se viola `CK_Incidencia_Resolucion`. Lo mismo aplica a `FechaRemocion` y `CK_Incidencia_Remocion`.
* Usa actualización con guarda de estado: `UPDATE ... WHERE IdIncidencia = @id AND IdEstado = @estadoActual`. Si afecta 0 filas, 409 (`code: CONFLICTO_CONCURRENCIA`).

### R6. Edición y trazabilidad (RN-06)
* Solo el autor, y solo en `Pendiente` (el `UPDATE` incluye `AND IdEstado = 1`). Campos editables: `titulo`, `descripcion`, `idCategoria` (activa).
* Si no hay cambios reales, responde 200 sin crear eventos.
* Si cambian título o descripción → un evento `Edicion` cuyo `Detalle` lista los campos modificados. Para el título guarda `anterior → nuevo`; para la descripción solo "Descripción modificada" (el texto anterior no cabe en 500 caracteres; ver 4.5). Trunca `Detalle` a 500.
* Si cambia la categoría → un evento `CambioCategoria` con `IdCategoriaAnterior` e `IdCategoriaNueva`.
* Los comentarios son **inmutables**: no existen endpoints para editarlos ni borrarlos.
* La edición del punto de interés no genera eventos de incidencia; el versionado lo hace la tabla temporal (RN-07).

### R7. Comentarios
* Permitidos cuando la incidencia está en `Pendiente`, `EnProceso` o `Resuelta`; en `Removida`, 409.
* Tipos por rol: Ciudadano 1, 2 y 3; Autoridad 1 y 2. Otro caso, 403.
* `contenido`: texto plano, recortado, de 1 a 2000 caracteres. **Se almacena sin HTML**; los clientes deben mostrarlo como texto.

### R8. Evidencias (RN-10)
Siempre se suben ligadas a un comentario. Flujo en `POST /incidencias/{id}/comentarios`:

1. Validar cantidad (`MaxEvidenciasPorComentario`) y tamaño por archivo (`TamanoMaximoEvidenciaMB`). Configurar el límite de tamaño de la petición en Kestrel/`RequestSizeLimit` acorde a esos valores.
2. **No confiar en `Content-Type` ni en la extensión.** Detectar el tipo real por *magic bytes* (JPEG `FF D8 FF`, PNG `89 50 4E 47 0D 0A 1A 0A`, WebP `RIFF....WEBP`) y compararlo con `TiposMimePermitidos`.
3. Decodificar la imagen (límite de dimensiones, p. ej. 12 000 × 12 000 px, contra imágenes "bomba"), aplicar la orientación y **volver a codificarla sin metadatos EXIF** (las fotos de celular traen coordenadas GPS; conservarlas contradice RNF-07). Validar de nuevo que el tamaño final no exceda el máximo.
4. Calcular `SHA-256` (hexadecimal en minúsculas, 64 caracteres) y `Bytes` sobre los **bytes finales** que se almacenan.
5. Guardar con `IFileStorageService`. Nombre en disco: `evidencias/{yyyy}/{MM}/{guid}.{ext}` con la extensión derivada del tipo detectado, **nunca** del nombre del usuario. En `UrlArchivo` se guarda esta **clave relativa**; la URL absoluta se compone al responder con `Storage:PublicBaseUrl` (así cambiar de disco a Blob no exige migrar datos).
6. En una transacción de BD: insertar `Comentario` y sus filas `Evidencia`. Si falla, **borrar los archivos ya guardados** (compensación) y registrar el error.
7. `NombreOriginal`: solo el nombre (sin ruta), sin caracteres de control, máximo 255. Nunca se usa para construir rutas.

🔶 Las evidencias son públicas (misma visibilidad que el comentario). Si se sirven desde disco, usar `X-Content-Type-Options: nosniff` y `Cache-Control` adecuado.

### R9. Proceso programado de remoción (RN-09)
* `RemocionIncidenciasWorker : BackgroundService`. Se ejecuta **todos los días a las 06:00 UTC** (02:00 en República Dominicana) y, además, **una vez al arrancar la aplicación** (catch-up si estuvo caída a esa hora). Es idempotente, así que ejecutarlo de más no causa daño.
* Lee `DiasSinVotosRemocion` en cada ejecución y corre este bloque en una transacción:

```sql
DECLARE @ahora DATETIME2(0) = SYSUTCDATETIME();
DECLARE @removidas TABLE (IdIncidencia INT);

UPDATE dbo.Incidencia
SET    IdEstado = 4, FechaRemocion = @ahora
OUTPUT inserted.IdIncidencia INTO @removidas
WHERE  IdEstado = 1 AND VotosAFavor = 0
  AND  FechaRegistro <= DATEADD(DAY, -@Dias, @ahora);

INSERT INTO dbo.IncidenciaHistorial
       (IdIncidencia, IdTipoEvento, IdUsuario, IdEstadoAnterior, IdEstadoNuevo, Detalle, FechaEvento)
SELECT IdIncidencia, 6, NULL, 1, 4, N'Remoción automática por inactividad', @ahora
FROM   @removidas;
```

* El predicado coincide con el índice filtrado `IX_Incidencia_Remocion`. Registrar en log solo la cantidad de incidencias removidas.
* No hay carrera con los votos: el voto exige `IdEstado IN (1, 2)` y la remoción exige `VotosAFavor = 0`, ambos dentro de la misma sentencia atómica.

### R10. Concurrencia
* `Incidencia.RowVersion` cambia **con cada voto**, porque los contadores están en la misma fila. Por eso:
  * Los votos y la remoción usan SQL directo (no pasan por el seguimiento de cambios de EF).
  * **No se expone `RowVersion` al cliente.** Las operaciones del autor (editar, cambiar estado) leen y escriben dentro de una misma petición; si EF lanza `DbUpdateConcurrencyException`, reintenta **una vez** releyendo y revalidando las reglas, y si vuelve a fallar responde 409 `CONFLICTO_CONCURRENCIA`.
* Los contadores nunca se calculan en memoria; siempre `columna = columna + delta` en SQL.

### R11. Visibilidad pública (RF-03, RN-11)
* Un anónimo (y cualquier usuario) ve puntos solo si `Activo = 1` y tienen al menos una incidencia no `Removida` (es lo que ya filtra la vista).
* Las incidencias `Removida` solo las ven su autor y los administradores.
* Comentarios y evidencias de una incidencia visible son públicos.

### R12. Autoría y respaldo del administrador
* Solo el autor del punto edita el punto. Solo el autor de la incidencia la edita, cambia su estado y valida su resolución.
* 🔶 Si el autor de la incidencia tiene `Activo = 0`, un Administrador puede ejecutar T1–T4 en su nombre; el evento queda con el `IdUsuario` del administrador.
* Un usuario desactivado no puede iniciar sesión, sus refresh tokens se revocan y su contenido sigue visible.

---

## 8. Seguridad y privacidad

### Autenticación
* **Contraseñas:** mínimo 8 y máximo 72 bytes UTF-8 (límite de BCrypt), rechazo de una lista embebida de contraseñas comunes; sin reglas de composición artificiales.
* **JWT de acceso:** 15 minutos. Validar emisor, audiencia, firma y expiración; `ClockSkew` de 30 s. Claims mínimos: `sub`, `role`, `jti`. La clave de firma (≥ 32 bytes) viene de variables de entorno o Key Vault, **nunca del repositorio**.
* **Refresh token:** 256 bits aleatorios (`RandomNumberGenerator`), codificado en Base64Url; en BD solo su SHA-256 en hexadecimal (`CHAR(64)`). Vigencia de 14 días.
* **Rotación con detección de reutilización:** cada `refresh` revoca el token usado y emite uno nuevo. Si se presenta un token ya revocado (señal de robo), **se revocan todos los refresh tokens activos de ese usuario** y se responde 401.
* 🔶 Los tokens se entregan en el cuerpo JSON tanto a web como a móvil.

### Límite de peticiones (429 con `Retry-After`; valores configurables en `appsettings`)

| Política | Partición | Límite inicial |
|---|---|---|
| Login | IP + email | 5 por minuto (y 20 por minuto por IP) |
| Registro | IP | 5 por hora |
| Voto | Usuario | 30 por minuto |
| Crear punto o incidencia | Usuario | 10 por hora |
| Comentarios con archivos | Usuario | 30 por hora |
| Lectura pública | IP | 120 por minuto |

### Transporte y configuración
* HTTPS obligatorio, HSTS, redirección a HTTPS. Cabeceras: `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer`.
* CORS con orígenes permitidos por entorno (`Cors:AllowedOrigins`); nunca `*` combinado con credenciales. La app móvil no usa CORS.
* Cadena de conexión con un login mapeado a `rol_api`; **nunca** `sa` ni `dbo`.
* Swagger deshabilitado en Producción.

### Privacidad (RNF-07)
* **No se guarda ni se registra la ubicación GPS de quien consulta.** Por eso la búsqueda por radio y la detección de duplicados son `POST` con las coordenadas en el cuerpo: así no quedan en querystrings que registran servidores, proxies y Azure.
* No registrar cuerpos de petición en las rutas `/puntos-interes/buscar` y `/puntos-interes/duplicados`; no activar *HTTP logging* de cuerpos en toda la API.
* Los logs son estructurados y sin datos personales (sin email, teléfono, contraseñas ni tokens).
* Las coordenadas de un `PuntoInteres` (el lugar del problema) sí se guardan: son dato público del dominio, no la posición del usuario.
* Los archivos subidos pierden sus metadatos EXIF (R8).

---

## 9. Estructura de la solución

```
OjoVecino/
├─ database/01_ojo_vecino_ddl.sql
├─ docs/ESPECIFICACION.md, SUPUESTOS.md, PROPUESTAS_DDL.md
├─ docker-compose.yml               # SQL Server 2022 para desarrollo
├─ src/
│  ├─ OjoVecino.Domain/             # Entidades, enums, excepciones de dominio
│  ├─ OjoVecino.Application/        # Interfaces, servicios, DTOs, validadores FluentValidation, mapeos
│  ├─ OjoVecino.Infrastructure/     # DbContext, configuraciones EF, almacenamiento, worker, parámetros
│  └─ OjoVecino.API/                # Controllers, middleware ProblemDetails, JWT, Swagger, CORS, rate limiting
└─ tests/
   ├─ OjoVecino.UnitTests/
   └─ OjoVecino.IntegrationTests/   # Testcontainers + DDL real
```

---

## 10. Decisiones de producto adoptadas (🔶)

Están implementadas tal como se describen arriba. Si alguna cambia, hay que ajustar la sección indicada.

| # | Decisión | Dónde |
|---|---|---|
| D1 | La **Autoridad** consulta y comenta (tipos General y Avance); no vota ni cambia estados | §2, R7 |
| D2 | Si el autor de una incidencia está inactivo, un **Administrador** puede ejecutar T1–T4 | R12 |
| D3 | La **ubicación** de un punto de interés no es editable | §6 |
| D4 | No se adjuntan evidencias al crear la incidencia: se suben como **primer comentario** (segunda llamada) | R8 |
| D5 | Se comenta en incidencias `Pendiente`, `EnProceso` y `Resuelta`; no en `Removida` | R7 |
| D6 | El comentario que valida una resolución puede ser de **cualquier tipo y autor**, con al menos una evidencia | R5.1 |
| D7 | Solo el rol **Ciudadano** vota; el autor no puede votar su incidencia (403) | R4 |
| D8 | Búsqueda por radio y duplicados por **POST** (privacidad de coordenadas) | §8 |
| D9 | Tokens en el **cuerpo JSON** para web y móvil | §8 |
| D10 | Las evidencias son **públicas** | R8 |
| D11 | Las incidencias `Removida` solo las ven su autor y los administradores | R11 |
| D12 | Los roles Autoridad y Administrador los asigna un Administrador; el **primer Administrador** se crea con un *seeder* de arranque que lee email y contraseña de variables de entorno, solo si no existe ningún administrador | Paso 3 |
| D13 | El texto anterior de una descripción editada **no se conserva** (límite del DDL) | R6, §4.5 |

---

## 11. Plan de construcción paso a paso

Para cada paso: compila, las pruebas pasan, resumen breve y espera de confirmación.

### Paso 0 — Repositorio
Estructura de la sección 9, `.editorconfig`, `Directory.Build.props` (nullable habilitado), `global.json`, `docker-compose.yml` con SQL Server 2022, y copia del DDL en `database/`.

### Paso 1 — Solución y configuración base
1. Proyectos de la sección 9 con las referencias correctas entre capas.
2. `Program.cs` limpio: JSON `camelCase`, fechas UTC con `Z`, versionado `/api/v1`, Swagger con JWT, CORS por configuración, *rate limiting*, `/health`.
3. Middleware global de excepciones que produce `ProblemDetails` con `code`; manejo de validación FluentValidation → 400 con `errors`.
4. Logging estructurado sin datos personales (R: sección 8).

**Hecho cuando:** la API arranca, `/health` responde y Swagger carga (en Desarrollo); existe una prueba de integración que levanta la app.

### Paso 2 — Dominio y persistencia
1. Enums y las 15 entidades más `PuntoInteresResumen`, según el DDL (sección 4).
2. `OjoVecinoDbContext` con `UseNetTopologySuite()` y una `IEntityTypeConfiguration<T>` por tabla (sección 4.3).
3. Infraestructura de pruebas: Testcontainers que levanta SQL Server y **ejecuta el DDL** (dividiendo por `GO`).

**Hecho cuando:** una prueba inserta y lee un `PuntoInteres` con `Point`, comprueba que la tabla temporal registra la versión anterior tras un `UPDATE` y que la vista devuelve el resumen esperado.

### Paso 3 — Autenticación, autorización y usuarios
1. `AuthService`: registro, login, refresh con rotación y detección de reutilización, logout (sección 8).
2. Políticas de autorización por rol y verificación de autoría en los servicios.
3. Endpoints `/admin/usuarios` y `/usuarios/me`; *seeder* del primer administrador (D12).

**Hecho cuando:** pruebas de registro, login, refresh, reutilización de token revocado, logout y usuario inactivo.

### Paso 4 — Parámetros y catálogos
1. `IParametroSistemaProvider` con caché y validación al arrancar (4.4).
2. `/catalogos`, `/admin/categorias`, `/admin/parametros`.

**Hecho cuando:** pruebas de CRUD de categorías (sin borrado), validación de parámetros y que un cambio de parámetro se refleja tras invalidar la caché.

### Paso 5 — Módulo geoespacial y puntos de interés
`PuntoInteresService`: búsqueda por radio, duplicados, creación transaccional (R1–R3), detalle y edición por el autor.

**Hecho cuando:** pruebas de distancias con `(longitud, latitud)` correcto, rechazo de `(0, 0)`, radio fuera de rango, atomicidad de la creación y edición solo por el autor.

### Paso 6 — Incidencias, máquina de estados e historial
`IncidenciaService`: creación en punto existente, edición (R6), transiciones (R5), consulta de detalle e historial, "mis incidencias", reglas de visibilidad (R11) y respaldo del administrador (R12).

**Hecho cuando:** pruebas de toda la matriz de transiciones (válidas e inválidas), validación del comentario con evidencia y reapertura que limpia `FechaResolucion`.

### Paso 7 — Votación y prioridad automática
`VotoService` según R4: alta, cambio, retiro, promoción, idempotencia y reintento ante 2627/2601.

**Hecho cuando:** las pruebas de concurrencia de la sección 12 pasan.

### Paso 8 — Comentarios, evidencias y almacenamiento
`IFileStorageService` (disco local configurable; interfaz lista para Blob/S3), `ComentarioService` y la canalización de imágenes de R8.

**Hecho cuando:** pruebas de MIME falso, tamaño, cantidad, eliminación de EXIF, hash y compensación ante falla de BD.

### Paso 9 — Worker de remoción
`RemocionIncidenciasWorker` según R9.

**Hecho cuando:** pruebas de elegibilidad, idempotencia, límites de fecha y evento de historial.

### Paso 10 — Cierre
README con instrucciones de ejecución (Docker + DDL + variables de entorno), revisión de la lista de seguridad (sección 8), revisión de `docs/SUPUESTOS.md` y `docs/PROPUESTAS_DDL.md`.

---

## 12. Pruebas requeridas

**Votación**
* Rechazo del voto del propio autor (403) y de roles que no son Ciudadano.
* Promoción exacta en el voto n.º 21 (`> 20`); retirar votos **no** degrada la prioridad.
* Cambiar el sentido de un voto ajusta ambos contadores; repetir el mismo voto es idempotente.
* 50 votos concurrentes de usuarios distintos → contador exacto y **un solo** evento `CambioPrioridad`.
* Doble envío concurrente del mismo usuario → un único voto.
* Votar en `Resuelta` o `Removida` → 409.

**Estados y edición**
* Matriz completa de transiciones; `Resuelta` sin `idComentario` (400), con comentario ajeno o sin evidencia (409).
* La reapertura limpia `FechaResolucion`; nadie puede pedir `Removida` por la API.
* Edición solo del autor y solo en `Pendiente`; el historial refleja cada cambio.
* Respaldo del administrador cuando el autor está inactivo.

**Geoespacial**
* Distancias correctas con `(longitud, latitud)`; `(0, 0)` y rangos inválidos rechazados; radio mayor al máximo → 400; límite de `MaxResultadosBusqueda`.

**Evidencias**
* Archivo con extensión de imagen y contenido que no lo es → rechazado; tamaño y cantidad excedidos → 400.
* La imagen guardada **no conserva EXIF/GPS**; el hash y `Bytes` coinciden con el archivo guardado.
* Si la BD falla después de guardar archivos, los archivos se eliminan.

**Worker**
* Remueve solo `Pendiente` con 0 votos a favor y antigüedad suficiente (incluido el límite exacto); no toca `EnProceso` ni incidencias con votos.
* Segunda ejecución → 0 filas; genera evento `Remocion` con `IdUsuario = NULL`.

**Autenticación y seguridad**
* Rotación del refresh token; reutilización de uno revocado revoca todos los del usuario; logout; usuario inactivo.
* *Rate limiting* devuelve 429 con `Retry-After`.
* Respuestas de error en formato `ProblemDetails` con `code`.

**Visibilidad y privacidad**
* Un anónimo no ve incidencias `Removida` (404) ni puntos sin incidencias vigentes; el autor sí ve las suyas `Removida` en `/incidencias/mias`.
* Ningún DTO público expone email, teléfono ni hash.
* Los logs capturados durante búsquedas **no contienen coordenadas**.
* Las fechas se serializan en UTC con `Z`.

---

## 13. Fuera de alcance de esta versión

Recuperación de contraseña, verificación de email, notificaciones (push o email), moderación de contenido y reporte de abuso, internacionalización de mensajes, eliminación o exportación de cuenta, métricas y trazas avanzadas (solo logging estructurado básico), y panel específico para autoridades más allá de lo descrito en la matriz de permisos.
