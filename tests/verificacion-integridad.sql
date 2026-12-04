/* =========================================================
   Verificacion de integridad de los datos
   ---------------------------------------------------------
   Comprueba, directamente contra SQL Server, que las reglas
   que la API aplica dentro de transacciones se cumplen en la
   base de datos. Todas las consultas deben devolver 0 filas
   salvo la primera, que devuelve unicamente al usuario admin
   (es la unica cuenta que, por diseño, no tiene perfil de
   socio ni de entrenador).

   Uso:
     sqlcmd -S localhost -E -C -d GimnasioDB -i tests/verificacion-integridad.sql
   ========================================================= */

USE GimnasioDB;
GO

PRINT '== 1) Cuentas sin perfil de socio ni de entrenador ==';
PRINT '   (solo debe aparecer admin; cualquier otra fila indicaria';
PRINT '    que el alta se interrumpio sin revertirse)';
SELECT u.UserId, u.UserName, u.Email
FROM dbo.Users u
    LEFT JOIN dbo.Socios s       ON s.UserId = u.UserId
    LEFT JOIN dbo.Entrenadores e ON e.UserId = u.UserId
WHERE s.SocioId IS NULL
  AND e.EntrenadorId IS NULL;
GO

PRINT '';
PRINT '== 2) Cuentas sin ningun rol asignado ==';
PRINT '   (debe devolver 0 filas: el rol se inserta en la misma';
PRINT '    transaccion que la cuenta)';
SELECT u.UserId, u.UserName
FROM dbo.Users u
    LEFT JOIN dbo.UserRoles ur ON ur.UserId = u.UserId
WHERE ur.UserId IS NULL;
GO

PRINT '';
PRINT '== 3) Socios con mas de una membresia en estado ACTIVA ==';
PRINT '   (debe devolver 0 filas: al contratar un plan nuevo, la API';
PRINT '    vence el anterior dentro de la misma transaccion)';
SELECT SocioId, COUNT(*) AS MembresiasActivas
FROM dbo.SocioMembresia
WHERE Estado = 'ACTIVA'
GROUP BY SocioId
HAVING COUNT(*) > 1;
GO

PRINT '';
PRINT '== 4) Socios con mas de una rutina activa ==';
PRINT '   (debe devolver 0 filas: al crear un plan nuevo se cierran';
PRINT '    los anteriores en la misma transaccion)';
SELECT SocioId, COUNT(*) AS RutinasActivas
FROM dbo.Rutinas
WHERE Activa = 1
GROUP BY SocioId
HAVING COUNT(*) > 1;
GO

PRINT '';
PRINT '== 5) Asistencias con salida anterior a la entrada ==';
PRINT '   (debe devolver 0 filas: lo impide el CHECK CK_Asistencias_Rango';
PRINT '    y tambien la validacion del servicio)';
SELECT AsistenciaId, SocioId, FechaHoraEntrada, FechaHoraSalida
FROM dbo.Asistencias
WHERE FechaHoraSalida IS NOT NULL
  AND FechaHoraSalida < FechaHoraEntrada;
GO

PRINT '';
PRINT '== 6) Mas de una asistencia por socio y dia ==';
PRINT '   (debe devolver 0 filas: regla de negocio contra duplicados)';
SELECT SocioId, CONVERT(date, FechaHoraEntrada) AS Dia, COUNT(*) AS Visitas
FROM dbo.Asistencias
GROUP BY SocioId, CONVERT(date, FechaHoraEntrada)
HAVING COUNT(*) > 1;
GO

PRINT '';
PRINT '== 7) Contraseñas sin procesar ==';
PRINT '   (debe devolver 0 filas: ninguna cuenta puede quedar con el';
PRINT '    marcador **HASH** del script ni con la clave en texto plano)';
SELECT UserId, UserName
FROM dbo.Users
WHERE PasswordHash = N'**HASH**'
   OR LEN(PasswordHash) < 40;
GO

PRINT '';
PRINT '== 8) Refresh tokens almacenados en claro ==';
PRINT '   (debe devolver 0 filas: solo se guarda el SHA-256 en';
PRINT '    hexadecimal, es decir 64 caracteres)';
SELECT RefreshTokenId, UserId, LEN(TokenHash) AS LargoHash
FROM dbo.RefreshTokens
WHERE LEN(TokenHash) <> 64;
GO

PRINT '';
PRINT '== 9) Membresias contratadas con un estado fuera del CHECK ==';
PRINT '   (debe devolver 0 filas)';
SELECT SocioMembresiaId, Estado
FROM dbo.SocioMembresia
WHERE Estado NOT IN ('ACTIVA', 'VENCIDA', 'PAUSADA', 'CANCELADA');
GO

PRINT '';
PRINT '== 10) Resumen de filas por tabla ==';
SELECT 'Users' AS Tabla, COUNT(*) AS Filas FROM dbo.Users
UNION ALL SELECT 'Roles',            COUNT(*) FROM dbo.Roles
UNION ALL SELECT 'UserRoles',        COUNT(*) FROM dbo.UserRoles
UNION ALL SELECT 'Socios',           COUNT(*) FROM dbo.Socios
UNION ALL SELECT 'Entrenadores',     COUNT(*) FROM dbo.Entrenadores
UNION ALL SELECT 'SocioEntrenador',  COUNT(*) FROM dbo.SocioEntrenador
UNION ALL SELECT 'Membresias',       COUNT(*) FROM dbo.Membresias
UNION ALL SELECT 'SocioMembresia',   COUNT(*) FROM dbo.SocioMembresia
UNION ALL SELECT 'Asistencias',      COUNT(*) FROM dbo.Asistencias
UNION ALL SELECT 'Ejercicios',       COUNT(*) FROM dbo.Ejercicios
UNION ALL SELECT 'Rutinas',          COUNT(*) FROM dbo.Rutinas
UNION ALL SELECT 'RutinaEjercicios', COUNT(*) FROM dbo.RutinaEjercicios
UNION ALL SELECT 'RefreshTokens',    COUNT(*) FROM dbo.RefreshTokens
ORDER BY Tabla;
GO
