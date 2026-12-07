/* =========================================================
   GIMNASIO - Objetos adicionales requeridos por la API
   ---------------------------------------------------------
   Este script NO modifica ninguna tabla, columna ni relacion
   del script original del docente (script-bdgym.sql).
   Unicamente AGREGA objetos nuevos:

     1) dbo.RefreshTokens            -> soporte de refresco de JWT
     2) dbo.usp_MembresiasPorVencer  -> procedimiento almacenado
     3) dbo.usp_ResumenAsistenciasPorSocio -> procedimiento almacenado
     4) dbo.SocioEntrenador          -> solo si el script original no pudo crearla

   Orden de ejecucion:
     1. script-bdgym.sql        (script oficial del docente)
     2. script-extension-api.sql (este archivo)

   El script es idempotente: puede ejecutarse varias veces.
   ========================================================= */

USE GimnasioDB;
GO

/* =========================================================
   1) TABLA DE REFRESH TOKENS
   ---------------------------------------------------------
   Justificacion: la rubrica exige "refresco de tokens". Un
   refresh token debe poder revocarse, por lo que necesita
   persistencia; el JWT de acceso sigue siendo stateless.
   Se guarda SOLO el hash SHA-256 del token, nunca el valor
   en claro, de modo que una lectura de la tabla no permite
   suplantar a ningun usuario.
   ========================================================= */

IF OBJECT_ID(N'dbo.RefreshTokens', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RefreshTokens (
        RefreshTokenId      INT IDENTITY(1,1) PRIMARY KEY,
        UserId              INT NOT NULL,
        TokenHash           NVARCHAR(128) NOT NULL,  -- SHA-256 en hexadecimal
        JwtId               NVARCHAR(64)  NOT NULL,  -- claim jti del access token emitido
        ExpiresAt           DATETIME2(0)  NOT NULL,
        CreatedAt           DATETIME2(0)  NOT NULL
                            CONSTRAINT DF_RefreshTokens_CreatedAt DEFAULT(SYSUTCDATETIME()),
        CreatedByIp         NVARCHAR(45)  NULL,
        RevokedAt           DATETIME2(0)  NULL,
        RevokedReason       NVARCHAR(200) NULL,
        ReplacedByTokenHash NVARCHAR(128) NULL,
        CONSTRAINT UQ_RefreshTokens_TokenHash UNIQUE (TokenHash),
        CONSTRAINT FK_RefreshTokens_User FOREIGN KEY (UserId)
            REFERENCES dbo.Users(UserId) ON DELETE CASCADE
    );

    CREATE INDEX IX_RefreshTokens_UserId_ExpiresAt
        ON dbo.RefreshTokens(UserId, ExpiresAt);
END
GO

/* =========================================================
   2) PROCEDIMIENTO: MEMBRESIAS POR VENCER
   ---------------------------------------------------------
   Lista las membresias ACTIVAS que vencen dentro de los
   proximos @DiasAnticipacion dias. Resuelve una consulta con
   varios JOIN y calculo de dias restantes del lado del motor.
   Lo usa el endpoint GET /api/membresias/por-vencer (ADMIN).
   ========================================================= */

CREATE OR ALTER PROCEDURE dbo.usp_MembresiasPorVencer
    @DiasAnticipacion INT = 7
AS
BEGIN
    SET NOCOUNT ON;

    IF @DiasAnticipacion < 0
        THROW 50001, N'El numero de dias de anticipacion no puede ser negativo.', 1;

    DECLARE @Hoy DATE = CONVERT(date, SYSDATETIME());

    SELECT
        sm.SocioMembresiaId,
        sm.SocioId,
        u.UserName                         AS Socio,
        u.Email                            AS Correo,
        m.Nombre                           AS Membresia,
        sm.FechaInicio,
        sm.FechaFin,
        DATEDIFF(DAY, @Hoy, sm.FechaFin)   AS DiasRestantes,
        sm.Estado,
        sm.MontoPagado
    FROM dbo.SocioMembresia sm
        INNER JOIN dbo.Socios     s ON s.SocioId     = sm.SocioId
        INNER JOIN dbo.Users      u ON u.UserId      = s.UserId
        INNER JOIN dbo.Membresias m ON m.MembresiaId = sm.MembresiaId
    WHERE sm.Estado = 'ACTIVA'
      AND sm.FechaFin >= @Hoy
      AND sm.FechaFin <= DATEADD(DAY, @DiasAnticipacion, @Hoy)
    ORDER BY sm.FechaFin ASC;
END
GO

/* =========================================================
   3) PROCEDIMIENTO: RESUMEN DE ASISTENCIAS POR SOCIO
   ---------------------------------------------------------
   Devuelve indicadores agregados de asistencia de un socio en
   un rango de fechas. La agregacion se hace en el motor para
   no traer todo el historial a memoria.
   Lo usan GET /api/asistencias/resumen/{socioId} (ADMIN,
   ENTRENADOR) y GET /api/asistencias/mi-resumen (SOCIO).
   ========================================================= */

CREATE OR ALTER PROCEDURE dbo.usp_ResumenAsistenciasPorSocio
    @SocioId     INT,
    @FechaInicio DATE = NULL,
    @FechaFin    DATE = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Socios WHERE SocioId = @SocioId)
        THROW 50002, N'El socio indicado no existe.', 1;

    -- Rango por defecto: ultimos 30 dias
    SET @FechaFin    = ISNULL(@FechaFin, CONVERT(date, SYSDATETIME()));
    SET @FechaInicio = ISNULL(@FechaInicio, DATEADD(DAY, -30, @FechaFin));

    IF @FechaInicio > @FechaFin
        THROW 50003, N'La fecha de inicio no puede ser posterior a la fecha de fin.', 1;

    SELECT
        @SocioId                                        AS SocioId,
        @FechaInicio                                    AS FechaInicio,
        @FechaFin                                       AS FechaFin,
        COUNT(*)                                        AS TotalVisitas,
        COUNT(a.FechaHoraSalida)                        AS VisitasCerradas,
        ISNULL(SUM(CASE WHEN a.FechaHoraSalida IS NULL THEN 1 ELSE 0 END), 0) AS VisitasSinSalida,
        CAST(ISNULL(AVG(CASE
                WHEN a.FechaHoraSalida IS NOT NULL
                THEN DATEDIFF(MINUTE, a.FechaHoraEntrada, a.FechaHoraSalida)
            END), 0) AS DECIMAL(10,2))                  AS PromedioMinutos,
        MIN(a.FechaHoraEntrada)                         AS PrimeraVisita,
        MAX(a.FechaHoraEntrada)                         AS UltimaVisita,
        COUNT(DISTINCT CONVERT(date, a.FechaHoraEntrada)) AS DiasDistintos
    FROM dbo.Asistencias a
    WHERE a.SocioId = @SocioId
      AND a.FechaHoraEntrada >= CAST(@FechaInicio AS DATETIME2(0))
      AND a.FechaHoraEntrada <  DATEADD(DAY, 1, CAST(@FechaFin AS DATETIME2(0)));
END
GO

/* =========================================================
   4) TABLA SocioEntrenador
   ---------------------------------------------------------
   El script original no logra crearla porque SQL Server no
   admite multiples rutas de borrado en cascada (error 1785).
   Se crea igual, sin ON DELETE CASCADE hacia Entrenadores.
   ========================================================= */

IF OBJECT_ID(N'dbo.SocioEntrenador', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SocioEntrenador (
        SocioId          INT NOT NULL,
        EntrenadorId     INT NOT NULL,
        FechaAsignacion  DATE NOT NULL CONSTRAINT DF_SocioEntrenador_FechaAsign DEFAULT(CONVERT(date, SYSDATETIME())),
        Activo           BIT NOT NULL CONSTRAINT DF_SocioEntrenador_Activo DEFAULT(1),
        PRIMARY KEY (SocioId, EntrenadorId),
        CONSTRAINT FK_SocioEntrenador_Socio FOREIGN KEY (SocioId)
            REFERENCES dbo.Socios(SocioId) ON DELETE CASCADE,
        CONSTRAINT FK_SocioEntrenador_Entr FOREIGN KEY (EntrenadorId)
            REFERENCES dbo.Entrenadores(EntrenadorId)
    );
END
GO

PRINT 'Objetos adicionales de la API creados correctamente.';
GO
