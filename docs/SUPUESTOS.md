# Supuestos

Registro de decisiones menores tomadas durante la implementación cuando la especificación no las cubre.

| Fecha | Paso | Supuesto | Motivo |
|---|---|---|---|
| 2026-12-06 | 0 | El proyecto usa `net10.0` (SDK instalado: 11.0.100) en lugar de .NET 8/9 sugerido por la especificación. | El usuario indicó "no downgrades" y la plantilla previa ya apuntaba a `net10.0`. Es compatible hacia arriba con la especificación. |
| 2026-12-06 | 0 | La raíz del repositorio es `C:\Users\pc\Desktop\Proyecto Ojo Vecino` (opción 1 confirmada por el usuario). | Contiene `database/` y `docs/` y coincide con la estructura de la sección 9. |
| 2026-12-06 | 0 | Se conserva `docs/especificacion_api_ojo_vecino_v2.md` y se crea una copia `docs/ESPECIFICACION.md`. | La especificación pide `docs/ESPECIFICACION.md`; se conserva el original para no perder contexto. |
