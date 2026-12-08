# Supuestos

Registro de decisiones menores tomadas durante la implementación cuando la especificación no las cubre.

| Fecha | Paso | Supuesto | Motivo |
|---|---|---|---|
| 2026-12-06 | 0 | El proyecto usa `net10.0` (SDK instalado: 11.0.100) en lugar de .NET 8/9 sugerido por la especificación. | El usuario indicó "no downgrades" y la plantilla previa ya apuntaba a `net10.0`. Es compatible hacia arriba con la especificación. |
| 2026-12-06 | 0 | La raíz del repositorio es `C:\Users\pc\Desktop\Proyecto Ojo Vecino` (opción 1 confirmada por el usuario). | Contiene `database/` y `docs/` y coincide con la estructura de la sección 9. |
| 2026-12-06 | 0 | Se conserva `docs/especificacion_api_ojo_vecino_v2.md` y se crea una copia `docs/ESPECIFICACION.md`. | La especificación pide `docs/ESPECIFICACION.md`; se conserva el original para no perder contexto. |
| 2026-12-06 | 1 | La solución usa `OjoVecino.slnx` en la raíz y la API se movió a `src/OjoVecino.API` conservando archivos de plantilla (`Program.cs`, `appsettings*.json`, `launchSettings.json`, `.csproj`, `.http`). | El usuario pidió trabajar sobre la plantilla creada y conservar esos archivos base. |
| 2026-12-06 | 1 | Se usa Swashbuckle para Swagger UI/JWT y se retiró `Microsoft.AspNetCore.OpenApi` del proyecto API por conflicto del source generator en la configuración actual. | La especificación exige Swagger con soporte JWT; Swashbuckle cumple el requisito. |
| 2026-12-06 | 1 | `/health` queda activo y listo; la verificación de ping a BD se conectó en el Paso 2 cuando existió el `DbContext`. | En Paso 1 aún no se cablea EF Core/DbContext; se evita una dependencia falsa. |
| 2026-12-06 | 2 | Las entidades de catálogos fijos se nombraron `RolCatalogo`, `EstadoIncidenciaCatalogo`, `PrioridadIncidenciaCatalogo`, `TipoComentarioCatalogo`, `TipoEventoHistorialCatalogo` para evitar colisión con los enums del mismo nombre definidos por la especificación. | El spec define enums `Rol/EstadoIncidencia/...` y también tablas con esos nombres; en C# no pueden coexistir en el mismo namespace con el mismo identificador. |
| 2026-12-06 | 2 | Se suprimió `NU1902;NU1903` en `Directory.Build.props` temporalmente por una dependencia transitiva vulnerable (`System.Security.Cryptography.Pkcs`) traída por EF Core 10.0.5. | Evita ruido de build sin cambiar comportamiento; se debe quitar al actualizar EF Core. |
| 2026-12-06 | 3 | `POST /auth/refresh` se dejó anónimo (recibe refresh token en cuerpo) y `POST /auth/logout` requiere autenticación; ambos según la tabla del spec. | Coherente con sección 5 y flujo de rotación/revocación. |
| 2026-12-06 | 6 | El endpoint de cambio de estado devuelve 409 `TRANSICION_INVALIDA` / `COMENTARIO_SIN_EVIDENCIA` / `CONFLICTO_CONCURRENCIA` / `CONFLICTO_ESTADO` según el caso, usando códigos agregados en `ErrorCodes`. | La especificación define esos códigos en secciones de estados/concurrencia. |
| 2026-12-06 | 8 | La URL pública de evidencias se compone con `Storage:PublicBaseUrl` (default `/archivos`) sobre la clave relativa guardada en BD; el root local por defecto es `<ContentRoot>/storage`. | Cumple el spec y permite migrar a Blob/S3 sin cambiar BD. |
| 2026-12-06 | 9 | La lógica de remoción se extrajo a `IRemocionIncidenciasService` y el `BackgroundService` solo orquesta schedule/startup. | Facilita prueba de integración y mantiene el worker idempotente/simple. |
| 2026-12-06 | 10 | Se agregó middleware global para `X-Content-Type-Options: nosniff` y `Referrer-Policy: no-referrer` (además del `nosniff` en static files). | Cierre de checklist de seguridad de sección 8. |
