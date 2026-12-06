/* =====================================================================
   Ojo Vecino - Community Incident Tracking System
   Physical model (Phase 5) - SQL Server 2019 or later
   ---------------------------------------------------------------------
   Run with sqlcmd or SSMS. The script is idempotent for the database
   creation only: run it against an empty OjoVecino database.

   Sections
     1. Database
     2. Catalogs and configuration
     3. Security (users and tokens)
     4. Core (points of interest and incidents)
     5. Participation and follow-up (votes, comments, evidence, history)
     6. Supporting and spatial indexes
     7. Views
     8. Seed data
     9. Permissions for the API role
   ===================================================================== */

-- Required by filtered and spatial indexes. SSMS sets them by default;
-- sqlcmd does not.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* =====================================================================
   1. Database
   ===================================================================== */
USE master;
GO

IF DB_ID(N'OjoVecino') IS NULL
    CREATE DATABASE OjoVecino COLLATE Modern_Spanish_100_CI_AI;
GO

USE OjoVecino;
GO

/* =====================================================================
   2. Catalogs and configuration
   Catalogs with logic in code use fixed TINYINT ids (no IDENTITY) and
   map to C# enums. Categories are managed by the administrator.
   ===================================================================== */
CREATE TABLE dbo.Rol (
    IdRol   TINYINT      NOT NULL,
    Nombre  NVARCHAR(50) NOT NULL,
    Activo  BIT          NOT NULL CONSTRAINT DF_Rol_Activo DEFAULT (1),
    CONSTRAINT PK_Rol PRIMARY KEY CLUSTERED (IdRol),
    CONSTRAINT UQ_Rol_Nombre UNIQUE (Nombre)
);
GO

CREATE TABLE dbo.EstadoIncidencia (
    IdEstado TINYINT      NOT NULL,
    Nombre   NVARCHAR(50) NOT NULL,
    Activo   BIT          NOT NULL CONSTRAINT DF_EstadoIncidencia_Activo DEFAULT (1),
    CONSTRAINT PK_EstadoIncidencia PRIMARY KEY CLUSTERED (IdEstado),
    CONSTRAINT UQ_EstadoIncidencia_Nombre UNIQUE (Nombre)
);
GO

CREATE TABLE dbo.PrioridadIncidencia (
    IdPrioridad TINYINT      NOT NULL,
    Nombre      NVARCHAR(50) NOT NULL,
    Activo      BIT          NOT NULL CONSTRAINT DF_PrioridadIncidencia_Activo DEFAULT (1),
    CONSTRAINT PK_PrioridadIncidencia PRIMARY KEY CLUSTERED (IdPrioridad),
    CONSTRAINT UQ_PrioridadIncidencia_Nombre UNIQUE (Nombre)
);
GO

CREATE TABLE dbo.TipoComentario (
    IdTipoComentario TINYINT      NOT NULL,
    Nombre           NVARCHAR(50) NOT NULL,
    Activo           BIT          NOT NULL CONSTRAINT DF_TipoComentario_Activo DEFAULT (1),
    CONSTRAINT PK_TipoComentario PRIMARY KEY CLUSTERED (IdTipoComentario),
    CONSTRAINT UQ_TipoComentario_Nombre UNIQUE (Nombre)
);
GO

CREATE TABLE dbo.TipoEventoHistorial (
    IdTipoEvento TINYINT      NOT NULL,
    Nombre       NVARCHAR(50) NOT NULL,
    Activo       BIT          NOT NULL CONSTRAINT DF_TipoEventoHistorial_Activo DEFAULT (1),
    CONSTRAINT PK_TipoEventoHistorial PRIMARY KEY CLUSTERED (IdTipoEvento),
    CONSTRAINT UQ_TipoEventoHistorial_Nombre UNIQUE (Nombre)
);
GO

CREATE TABLE dbo.CategoriaIncidencia (
    IdCategoria SMALLINT IDENTITY(1, 1) NOT NULL,
    Nombre      NVARCHAR(100) NOT NULL,
    Activo      BIT           NOT NULL CONSTRAINT DF_CategoriaIncidencia_Activo DEFAULT (1),
    CONSTRAINT PK_CategoriaIncidencia PRIMARY KEY CLUSTERED (IdCategoria),
    CONSTRAINT UQ_CategoriaIncidencia_Nombre UNIQUE (Nombre)
);
GO

CREATE TABLE dbo.ParametroSistema (
    IdParametro SMALLINT IDENTITY(1, 1) NOT NULL,
    Clave       VARCHAR(100)  NOT NULL,
    Valor       NVARCHAR(200) NOT NULL,
    Descripcion NVARCHAR(500) NULL,
    CONSTRAINT PK_ParametroSistema PRIMARY KEY CLUSTERED (IdParametro),
    CONSTRAINT UQ_ParametroSistema_Clave UNIQUE (Clave)
);
GO

/* =====================================================================
   3. Security
   ===================================================================== */
CREATE TABLE dbo.Usuario (
    IdUsuario     INT IDENTITY(1, 1) NOT NULL,
    IdRol         TINYINT       NOT NULL CONSTRAINT DF_Usuario_IdRol DEFAULT (1),
    Nombre        NVARCHAR(100) NOT NULL,
    Apellido      NVARCHAR(100) NOT NULL,
    Email         NVARCHAR(256) NOT NULL,
    Telefono      NVARCHAR(20)  NULL,
    PasswordHash  VARCHAR(256)  NOT NULL,
    Activo        BIT           NOT NULL CONSTRAINT DF_Usuario_Activo DEFAULT (1),
    FechaRegistro DATETIME2(0)  NOT NULL CONSTRAINT DF_Usuario_FechaRegistro DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Usuario PRIMARY KEY CLUSTERED (IdUsuario),
    CONSTRAINT UQ_Usuario_Email UNIQUE (Email),
    CONSTRAINT FK_Usuario_Rol FOREIGN KEY (IdRol) REFERENCES dbo.Rol (IdRol)
);
GO

CREATE TABLE dbo.TokenRefresco (
    IdTokenRefresco BIGINT IDENTITY(1, 1) NOT NULL,
    IdUsuario       INT          NOT NULL,
    TokenHash       CHAR(64)     NOT NULL,
    FechaExpiracion DATETIME2(0) NOT NULL,
    FechaRevocacion DATETIME2(0) NULL,
    CONSTRAINT PK_TokenRefresco PRIMARY KEY CLUSTERED (IdTokenRefresco),
    CONSTRAINT UQ_TokenRefresco_TokenHash UNIQUE (TokenHash),
    CONSTRAINT FK_TokenRefresco_Usuario FOREIGN KEY (IdUsuario) REFERENCES dbo.Usuario (IdUsuario),
    CONSTRAINT CK_TokenRefresco_Fechas CHECK (FechaRevocacion IS NULL OR FechaRevocacion <= FechaExpiracion)
);
GO

/* =====================================================================
   4. Core
   PuntoInteres is system-versioned: SQL Server keeps every previous
   version in dbo.PuntoInteresHistorial (RN-07).
   ===================================================================== */
CREATE TABLE dbo.PuntoInteres (
    IdPuntoInteres INT IDENTITY(1, 1) NOT NULL,
    IdUsuarioAutor INT           NOT NULL,
    Nombre         NVARCHAR(150) NOT NULL,
    Descripcion    NVARCHAR(500) NOT NULL,
    Direccion      NVARCHAR(250) NULL,
    Ubicacion      GEOGRAPHY     NOT NULL,
    FechaRegistro  DATETIME2(0)  NOT NULL CONSTRAINT DF_PuntoInteres_FechaRegistro DEFAULT (SYSUTCDATETIME()),
    Activo         BIT           NOT NULL CONSTRAINT DF_PuntoInteres_Activo DEFAULT (1),
    ValidoDesde    DATETIME2(7) GENERATED ALWAYS AS ROW START HIDDEN NOT NULL,
    ValidoHasta    DATETIME2(7) GENERATED ALWAYS AS ROW END   HIDDEN NOT NULL,
    PERIOD FOR SYSTEM_TIME (ValidoDesde, ValidoHasta),
    CONSTRAINT PK_PuntoInteres PRIMARY KEY CLUSTERED (IdPuntoInteres),
    CONSTRAINT FK_PuntoInteres_Usuario FOREIGN KEY (IdUsuarioAutor) REFERENCES dbo.Usuario (IdUsuario),
    CONSTRAINT CK_PuntoInteres_Ubicacion CHECK (Ubicacion.STSrid = 4326 AND Ubicacion.STGeometryType() = 'Point')
)
WITH (SYSTEM_VERSIONING = ON (HISTORY_TABLE = dbo.PuntoInteresHistorial));
GO

CREATE TABLE dbo.Incidencia (
    IdIncidencia    INT IDENTITY(1, 1) NOT NULL,
    IdPuntoInteres  INT            NOT NULL,
    IdCategoria     SMALLINT       NOT NULL,
    IdEstado        TINYINT        NOT NULL CONSTRAINT DF_Incidencia_IdEstado DEFAULT (1),
    IdPrioridad     TINYINT        NOT NULL CONSTRAINT DF_Incidencia_IdPrioridad DEFAULT (1),
    IdUsuarioAutor  INT            NOT NULL,
    Titulo          NVARCHAR(200)  NOT NULL,
    Descripcion     NVARCHAR(2000) NOT NULL,
    VotosAFavor     INT            NOT NULL CONSTRAINT DF_Incidencia_VotosAFavor DEFAULT (0),
    VotosEnContra   INT            NOT NULL CONSTRAINT DF_Incidencia_VotosEnContra DEFAULT (0),
    FechaRegistro   DATETIME2(0)   NOT NULL CONSTRAINT DF_Incidencia_FechaRegistro DEFAULT (SYSUTCDATETIME()),
    FechaResolucion DATETIME2(0)   NULL,
    FechaRemocion   DATETIME2(0)   NULL,
    RowVersion      ROWVERSION     NOT NULL,
    CONSTRAINT PK_Incidencia PRIMARY KEY CLUSTERED (IdIncidencia),
    CONSTRAINT FK_Incidencia_PuntoInteres FOREIGN KEY (IdPuntoInteres) REFERENCES dbo.PuntoInteres (IdPuntoInteres),
    CONSTRAINT FK_Incidencia_CategoriaIncidencia FOREIGN KEY (IdCategoria) REFERENCES dbo.CategoriaIncidencia (IdCategoria),
    CONSTRAINT FK_Incidencia_EstadoIncidencia FOREIGN KEY (IdEstado) REFERENCES dbo.EstadoIncidencia (IdEstado),
    CONSTRAINT FK_Incidencia_PrioridadIncidencia FOREIGN KEY (IdPrioridad) REFERENCES dbo.PrioridadIncidencia (IdPrioridad),
    CONSTRAINT FK_Incidencia_Usuario FOREIGN KEY (IdUsuarioAutor) REFERENCES dbo.Usuario (IdUsuario),
    CONSTRAINT CK_Incidencia_Votos CHECK (VotosAFavor >= 0 AND VotosEnContra >= 0),
    CONSTRAINT CK_Incidencia_Resolucion CHECK (
        (IdEstado = 3 AND FechaResolucion IS NOT NULL) OR (IdEstado <> 3 AND FechaResolucion IS NULL)),
    CONSTRAINT CK_Incidencia_Remocion CHECK (
        (IdEstado = 4 AND FechaRemocion IS NOT NULL) OR (IdEstado <> 4 AND FechaRemocion IS NULL))
);
GO

/* =====================================================================
   5. Participation and follow-up
   ===================================================================== */
CREATE TABLE dbo.VotoIncidencia (
    IdVoto            BIGINT IDENTITY(1, 1) NOT NULL,
    IdIncidencia      INT          NOT NULL,
    IdUsuario         INT          NOT NULL,
    EsAFavor          BIT          NOT NULL,
    FechaVoto         DATETIME2(0) NOT NULL CONSTRAINT DF_VotoIncidencia_FechaVoto DEFAULT (SYSUTCDATETIME()),
    FechaModificacion DATETIME2(0) NULL,
    CONSTRAINT PK_VotoIncidencia PRIMARY KEY CLUSTERED (IdVoto),
    CONSTRAINT UQ_VotoIncidencia_Incidencia_Usuario UNIQUE (IdIncidencia, IdUsuario),
    CONSTRAINT FK_VotoIncidencia_Incidencia FOREIGN KEY (IdIncidencia) REFERENCES dbo.Incidencia (IdIncidencia),
    CONSTRAINT FK_VotoIncidencia_Usuario FOREIGN KEY (IdUsuario) REFERENCES dbo.Usuario (IdUsuario)
);
GO

CREATE TABLE dbo.Comentario (
    IdComentario     INT IDENTITY(1, 1) NOT NULL,
    IdIncidencia     INT            NOT NULL,
    IdUsuario        INT            NOT NULL,
    IdTipoComentario TINYINT        NOT NULL CONSTRAINT DF_Comentario_IdTipoComentario DEFAULT (1),
    Contenido        NVARCHAR(2000) NOT NULL,
    Fecha            DATETIME2(0)   NOT NULL CONSTRAINT DF_Comentario_Fecha DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Comentario PRIMARY KEY CLUSTERED (IdComentario),
    CONSTRAINT FK_Comentario_Incidencia FOREIGN KEY (IdIncidencia) REFERENCES dbo.Incidencia (IdIncidencia),
    CONSTRAINT FK_Comentario_Usuario FOREIGN KEY (IdUsuario) REFERENCES dbo.Usuario (IdUsuario),
    CONSTRAINT FK_Comentario_TipoComentario FOREIGN KEY (IdTipoComentario) REFERENCES dbo.TipoComentario (IdTipoComentario)
);
GO

CREATE TABLE dbo.Evidencia (
    IdEvidencia    INT IDENTITY(1, 1) NOT NULL,
    IdComentario   INT           NOT NULL,
    UrlArchivo     NVARCHAR(500) NOT NULL,
    NombreOriginal NVARCHAR(255) NOT NULL,
    TipoMime       VARCHAR(100)  NOT NULL,
    Bytes          INT           NOT NULL,
    HashSha256     CHAR(64)      NOT NULL,
    FechaCarga     DATETIME2(0)  NOT NULL CONSTRAINT DF_Evidencia_FechaCarga DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Evidencia PRIMARY KEY CLUSTERED (IdEvidencia),
    CONSTRAINT FK_Evidencia_Comentario FOREIGN KEY (IdComentario) REFERENCES dbo.Comentario (IdComentario),
    CONSTRAINT CK_Evidencia_Bytes CHECK (Bytes > 0)
);
GO

-- Insert-only: the API role has no UPDATE or DELETE on this table (section 9).
CREATE TABLE dbo.IncidenciaHistorial (
    IdHistorial         BIGINT IDENTITY(1, 1) NOT NULL,
    IdIncidencia        INT           NOT NULL,
    IdTipoEvento        TINYINT       NOT NULL,
    IdUsuario           INT           NULL,  -- NULL = system action
    IdComentario        INT           NULL,  -- comment validated as resolution (RF-07)
    IdEstadoAnterior    TINYINT       NULL,
    IdEstadoNuevo       TINYINT       NULL,
    IdPrioridadAnterior TINYINT       NULL,
    IdPrioridadNueva    TINYINT       NULL,
    IdCategoriaAnterior SMALLINT      NULL,
    IdCategoriaNueva    SMALLINT      NULL,
    Detalle             NVARCHAR(500) NULL,
    FechaEvento         DATETIME2(0)  NOT NULL CONSTRAINT DF_IncidenciaHistorial_FechaEvento DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_IncidenciaHistorial PRIMARY KEY CLUSTERED (IdHistorial),
    CONSTRAINT FK_IncidenciaHistorial_Incidencia FOREIGN KEY (IdIncidencia) REFERENCES dbo.Incidencia (IdIncidencia),
    CONSTRAINT FK_IncidenciaHistorial_TipoEventoHistorial FOREIGN KEY (IdTipoEvento) REFERENCES dbo.TipoEventoHistorial (IdTipoEvento),
    CONSTRAINT FK_IncidenciaHistorial_Usuario FOREIGN KEY (IdUsuario) REFERENCES dbo.Usuario (IdUsuario),
    CONSTRAINT FK_IncidenciaHistorial_Comentario FOREIGN KEY (IdComentario) REFERENCES dbo.Comentario (IdComentario),
    CONSTRAINT FK_IncidenciaHistorial_EstadoAnterior FOREIGN KEY (IdEstadoAnterior) REFERENCES dbo.EstadoIncidencia (IdEstado),
    CONSTRAINT FK_IncidenciaHistorial_EstadoNuevo FOREIGN KEY (IdEstadoNuevo) REFERENCES dbo.EstadoIncidencia (IdEstado),
    CONSTRAINT FK_IncidenciaHistorial_PrioridadAnterior FOREIGN KEY (IdPrioridadAnterior) REFERENCES dbo.PrioridadIncidencia (IdPrioridad),
    CONSTRAINT FK_IncidenciaHistorial_PrioridadNueva FOREIGN KEY (IdPrioridadNueva) REFERENCES dbo.PrioridadIncidencia (IdPrioridad),
    CONSTRAINT FK_IncidenciaHistorial_CategoriaAnterior FOREIGN KEY (IdCategoriaAnterior) REFERENCES dbo.CategoriaIncidencia (IdCategoria),
    CONSTRAINT FK_IncidenciaHistorial_CategoriaNueva FOREIGN KEY (IdCategoriaNueva) REFERENCES dbo.CategoriaIncidencia (IdCategoria)
);
GO

/* =====================================================================
   6. Supporting and spatial indexes
   SQL Server does not index foreign keys automatically.
   ===================================================================== */
CREATE INDEX IX_TokenRefresco_IdUsuario ON dbo.TokenRefresco (IdUsuario);
CREATE INDEX IX_PuntoInteres_IdUsuarioAutor ON dbo.PuntoInteres (IdUsuarioAutor);

-- Feeds vw_PuntoInteresResumen without touching the clustered index.
CREATE INDEX IX_Incidencia_IdPuntoInteres ON dbo.Incidencia (IdPuntoInteres)
    INCLUDE (IdEstado, IdPrioridad, VotosAFavor, VotosEnContra);
CREATE INDEX IX_Incidencia_IdUsuarioAutor ON dbo.Incidencia (IdUsuarioAutor);

-- Only the candidates for the daily removal job (RN-09).
CREATE INDEX IX_Incidencia_Remocion ON dbo.Incidencia (FechaRegistro)
    WHERE IdEstado = 1 AND VotosAFavor = 0;

-- UQ_VotoIncidencia_Incidencia_Usuario already covers lookups by incident.
CREATE INDEX IX_VotoIncidencia_IdUsuario ON dbo.VotoIncidencia (IdUsuario);
CREATE INDEX IX_Comentario_IdIncidencia ON dbo.Comentario (IdIncidencia, Fecha);
CREATE INDEX IX_Comentario_IdUsuario ON dbo.Comentario (IdUsuario);
CREATE INDEX IX_Evidencia_IdComentario ON dbo.Evidencia (IdComentario);
CREATE INDEX IX_IncidenciaHistorial_IdIncidencia ON dbo.IncidenciaHistorial (IdIncidencia, FechaEvento);
GO

-- Radius search (RF-05) and duplicate detection (D-07).
CREATE SPATIAL INDEX SIX_PuntoInteres_Ubicacion
    ON dbo.PuntoInteres (Ubicacion)
    USING GEOGRAPHY_AUTO_GRID;
GO

/* =====================================================================
   7. Views
   Public query source (RF-03). Excludes removed incidents and points
   without current incidents; computes the derived state (RN-11).
   Counts are aggregated in a subquery because GROUP BY is not allowed
   on a geography column.
   ===================================================================== */
CREATE VIEW dbo.vw_PuntoInteresResumen
AS
SELECT p.IdPuntoInteres, p.Nombre, p.Descripcion, p.Direccion, p.Ubicacion,
       r.IncidenciasVigentes, r.IncidenciasAbiertas, r.IncidenciasUrgentes,
       r.VotosAFavor, r.VotosEnContra,
       CASE WHEN r.IncidenciasAbiertas > 0 THEN N'Con incidencias abiertas'
            ELSE N'Atendido' END AS EstadoDerivado
FROM dbo.PuntoInteres AS p
JOIN (
    SELECT IdPuntoInteres,
           COUNT(*) AS IncidenciasVigentes,
           SUM(CASE WHEN IdEstado IN (1, 2) THEN 1 ELSE 0 END) AS IncidenciasAbiertas,
           SUM(CASE WHEN IdEstado IN (1, 2) AND IdPrioridad = 2 THEN 1 ELSE 0 END) AS IncidenciasUrgentes,
           SUM(VotosAFavor) AS VotosAFavor,
           SUM(VotosEnContra) AS VotosEnContra
    FROM dbo.Incidencia
    WHERE IdEstado <> 4
    GROUP BY IdPuntoInteres
) AS r ON r.IdPuntoInteres = p.IdPuntoInteres
WHERE p.Activo = 1;
GO

/* =====================================================================
   8. Seed data
   ===================================================================== */
INSERT INTO dbo.Rol (IdRol, Nombre) VALUES
    (1, N'Ciudadano'), (2, N'Autoridad'), (3, N'Administrador');

INSERT INTO dbo.EstadoIncidencia (IdEstado, Nombre) VALUES
    (1, N'Pendiente'), (2, N'En proceso'), (3, N'Resuelta'), (4, N'Removida');

INSERT INTO dbo.PrioridadIncidencia (IdPrioridad, Nombre) VALUES
    (1, N'Normal'), (2, N'Urgente');

INSERT INTO dbo.TipoComentario (IdTipoComentario, Nombre) VALUES
    (1, N'General'), (2, N'Avance'), (3, N'Propuesta de resolución');

INSERT INTO dbo.TipoEventoHistorial (IdTipoEvento, Nombre) VALUES
    (1, N'Creación'), (2, N'Cambio de estado'), (3, N'Cambio de prioridad'),
    (4, N'Cambio de categoría'), (5, N'Edición'), (6, N'Remoción');

INSERT INTO dbo.CategoriaIncidencia (Nombre) VALUES
    (N'Alcantarillado y drenaje'),
    (N'Alumbrado público'),
    (N'Calles y aceras'),
    (N'Residuos sólidos'),
    (N'Parques y espacios recreativos'),
    (N'Jardines, bancos y mobiliario urbano');

INSERT INTO dbo.ParametroSistema (Clave, Valor, Descripcion) VALUES
    ('UmbralVotosUrgente',            N'20',    N'Votos a favor que se deben superar para pasar a prioridad Urgente (RN-08)'),
    ('DiasSinVotosRemocion',          N'30',    N'Días desde el registro sin votos a favor para remover una incidencia Pendiente (RN-09)'),
    ('RadioDuplicadosMetros',         N'50',    N'Radio para sugerir puntos existentes al registrar uno nuevo (D-07)'),
    ('TamanoMaximoEvidenciaMB',       N'10',    N'Tamaño máximo por archivo de evidencia'),
    ('TiposMimePermitidos',           N'image/jpeg,image/png,image/webp', N'Tipos de archivo aceptados como evidencia'),
    ('MaxEvidenciasPorComentario',    N'5',     N'Cantidad máxima de archivos por comentario'),
    ('RadioBusquedaPorDefectoMetros', N'1000',  N'Radio inicial de la búsqueda por proximidad (RF-05)'),
    ('RadioBusquedaMaximoMetros',     N'10000', N'Radio máximo que acepta la búsqueda por proximidad (RF-05)'),
    ('MaxResultadosBusqueda',         N'200',   N'Cantidad máxima de puntos devueltos por la búsqueda (RF-05)');
GO

/* =====================================================================
   9. Permissions for the API role
   Map the API's login/user to this role. History is insert-only.
   ===================================================================== */
CREATE ROLE rol_api;
GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::dbo TO rol_api;
DENY UPDATE, DELETE ON dbo.IncidenciaHistorial TO rol_api;
DENY INSERT, UPDATE, DELETE ON dbo.Rol TO rol_api;
DENY INSERT, UPDATE, DELETE ON dbo.EstadoIncidencia TO rol_api;
DENY INSERT, UPDATE, DELETE ON dbo.PrioridadIncidencia TO rol_api;
DENY INSERT, UPDATE, DELETE ON dbo.TipoComentario TO rol_api;
DENY INSERT, UPDATE, DELETE ON dbo.TipoEventoHistorial TO rol_api;
GO
