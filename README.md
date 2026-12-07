# API Gimnasio — Proyecto final de Desarrollo de Servicios Web

API RESTful para la administración de un gimnasio deportivo, desarrollada con **C#**,
**ASP.NET Core 10**, **Entity Framework Core 10** y **SQL Server**. Permite registrar socios,
entrenadores y membresías, controlar las asistencias y gestionar los planes de entrenamiento,
con autenticación sin estado mediante **JWT** y autorización por los roles **ADMIN**,
**ENTRENADOR** y **SOCIO**.

> **Instituto:** Zegel — Escuela de Tecnología
> **Unidad didáctica:** Desarrollo de Servicios Web
> **Base de datos:** la del archivo `script-bdgym.sql` entregado por el docente, sin modificar.

---

## Tabla de contenido

1. [Qué hace el sistema](#1-qué-hace-el-sistema)
2. [Tecnologías](#2-tecnologías)
3. [Estructura del proyecto](#3-estructura-del-proyecto)
4. [Instalación paso a paso](#4-instalación-paso-a-paso)
5. [Cuentas de prueba](#5-cuentas-de-prueba)
6. [Cómo autenticarse](#6-cómo-autenticarse)
7. [Catálogo de endpoints](#7-catálogo-de-endpoints)
8. [Matriz de permisos por rol](#8-matriz-de-permisos-por-rol)
9. [Ejemplos de uso](#9-ejemplos-de-uso)
10. [Comportamiento de la API](#10-comportamiento-de-la-api)
11. [Pruebas](#11-pruebas)
12. [Decisiones técnicas](#12-decisiones-técnicas)
13. [Solución de problemas](#13-solución-de-problemas)

---

## 1. Qué hace el sistema

El gimnasio llevaba la inscripción de socios y el control de asistencias a mano o en hojas de
cálculo, lo que provocaba pérdida de información y registros duplicados. Esta API cubre esas
necesidades:

| Módulo | Qué resuelve |
|---|---|
| **Socios** | Alta con cuenta de acceso y membresía inicial, consulta, actualización, baja lógica y asignación de entrenadores |
| **Entrenadores** | Alta reservada al administrador, consulta de su cartera de socios y de sus planes |
| **Membresías** | Catálogo de planes, contratación por socio, control de vigencia y aviso de vencimientos |
| **Asistencias** | Registro de entrada y salida con validaciones que impiden duplicados e inconsistencias |
| **Planes de entrenamiento** | Rutinas con su detalle de ejercicios, asignadas al socio por su entrenador |
| **Seguridad** | Login con JWT, refresco con rotación de tokens y permisos granulares por rol |

---

## 2. Tecnologías

| Componente | Versión | Para qué se usa |
|---|---|---|
| .NET SDK | 10.0 | Plataforma de desarrollo |
| ASP.NET Core | 10.0 | API REST con controladores |
| Entity Framework Core | 10.0.14 | ORM y acceso a datos |
| `Microsoft.EntityFrameworkCore.SqlServer` | 10.0.14 | Proveedor de SQL Server |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 10.0.14 | Validación de los tokens JWT |
| `Microsoft.AspNetCore.Identity` (`PasswordHasher`) | Incluido en el framework | Hash de contraseñas con PBKDF2 |
| Swashbuckle (Swagger) | 9.0.6 | Documentación interactiva |
| SQL Server | 2019 o superior | Motor de base de datos |

---

## 3. Estructura del proyecto

```
gimnasio/
├── database/
│   ├── script-bdgym.sql              # Script ORIGINAL del docente (sin modificar)
│   └── script-extension-api.sql      # Objetos añadidos: RefreshTokens, 2 procedimientos y SocioEntrenador
├── docs/
│   ├── diagrama-entidades.png        # Diagrama ER renderizado
│   ├── informe-tecnico.docx          # Informe técnico en Word
│   ├── informe-tecnico.pdf           # Informe técnico en PDF
│   └── evidencias/                   # Salidas reales de las pruebas ejecutadas
├── postman/
│   ├── API-Gimnasio.postman_collection.json
│   └── API-Gimnasio.postman_environment.json
├── src/GimnasioApi/
│   ├── Configurations/               # JwtSettings (se valida al arrancar)
│   ├── Common/                       # Excepciones del dominio y constantes de roles
│   ├── Controllers/                  # 7 controladores REST
│   ├── Data/                         # DbContext generado con Scaffold + inicializador
│   ├── Dtos/                         # DTOs de entrada y salida con Data Annotations
│   ├── Middleware/                   # Manejo centralizado de errores
│   ├── Models/                       # Entidades generadas con Scaffold-DbContext
│   ├── Repositories/                 # Patrón Repository + Unit of Work
│   ├── Security/                     # Usuario actual, claims y filtro propio
│   ├── Services/                     # Lógica de negocio
│   └── Program.cs                    # Inyección de dependencias y pipeline
├── tests/
│   ├── pruebas-funcionales.sh        # 124 pruebas de extremo a extremo
│   └── verificacion-integridad.sql   # Comprobaciones de integridad en SQL Server
└── GimnasioApi.slnx
```

**Flujo de una petición:** `Controller` → `Service` (reglas de negocio y autorización sobre la
fila concreta) → `Repository` (consultas LINQ) → `DbContext` → SQL Server. El `UnitOfWork`
confirma los cambios y abre las transacciones cuando una operación toca varias tablas.

---

## 4. Instalación paso a paso

### Requisitos previos

- [.NET SDK 10.0](https://dotnet.microsoft.com/download) — verifique con `dotnet --version`
- SQL Server 2019 o superior (vale Express o Developer)
- `sqlcmd` o SQL Server Management Studio
- Opcional: Postman, para ejecutar la colección

### Paso 1 — Obtener el código

```bash
git clone https://github.com/Leito260987/gimnasioapi.git
cd gimnasioapi
```

### Paso 2 — Crear la base de datos

Ejecute **en este orden** los dos scripts. El primero es el del docente y crea toda la
estructura; el segundo solo **añade** los objetos que la API necesita, sin tocar nada de lo
anterior.

Con `sqlcmd`:

```bash
sqlcmd -S localhost -E -C -i database/script-bdgym.sql
sqlcmd -S localhost -E -C -i database/script-extension-api.sql
```

Con SQL Server Management Studio: abra cada archivo y ejecútelo con `F5`, en ese mismo orden.
Compruebe que se crearon las 13 tablas:

```bash
sqlcmd -S localhost -E -C -d GimnasioDB -Q "SELECT name FROM sys.tables ORDER BY name;"
```

> **Nota:** al ejecutar `script-bdgym.sql` aparece el error 1785 en `SocioEntrenador`, porque
> SQL Server no admite múltiples rutas de borrado en cascada. El resto del script continúa, y
> `script-extension-api.sql` crea esa tabla sin borrado en cascada hacia `Entrenadores`.

### Paso 3 — Configurar la cadena de conexión

Abra `src/GimnasioApi/appsettings.Development.json` y ajuste `ConnectionStrings:GimnasioDB`
según su instancia:

| Caso | Cadena |
|---|---|
| Instancia por defecto, autenticación de Windows | `Server=localhost;Database=GimnasioDB;Trusted_Connection=True;TrustServerCertificate=True` |
| Instancia nombrada (p. ej. SQLEXPRESS) | `Server=localhost\\SQLEXPRESS;Database=GimnasioDB;Trusted_Connection=True;TrustServerCertificate=True` |
| Usuario y contraseña de SQL Server | `Server=localhost;Database=GimnasioDB;User Id=sa;Password=<su-contraseña>;TrustServerCertificate=True` |

> `TrustServerCertificate=True` evita el error de certificado en instalaciones locales.
> En un servidor real debe usarse un certificado válido.

### Paso 4 — Ejecutar la API

```bash
cd src/GimnasioApi
dotnet restore
dotnet run
```

La API queda escuchando en **`http://localhost:5058`**.

### Paso 5 — Comprobar que funciona

```bash
curl http://localhost:5058/api/health
```

Respuesta esperada:

```json
{ "estado": "OK", "baseDeDatos": "GimnasioDB", "fechaUtc": "2026-12-02T12:55:04Z" }
```

Con la API en ejecución, la documentación interactiva de Swagger queda en
**<http://localhost:5058/swagger>**.

### Paso 6 (opcional) — Regenerar las entidades con Scaffold-DbContext

Las entidades y el `DbContext` del repositorio ya están generados con `Scaffold-DbContext`,
tal como pide el enunciado. Para volver a generarlos:

**Con la CLI de .NET**

```bash
dotnet tool install --global dotnet-ef        # solo la primera vez
cd src/GimnasioApi
dotnet ef dbcontext scaffold \
  "Server=localhost;Database=GimnasioDB;Trusted_Connection=True;TrustServerCertificate=True" \
  Microsoft.EntityFrameworkCore.SqlServer \
  --context GimnasioDbContext --context-dir Data --output-dir Models \
  --namespace GimnasioApi.Models --context-namespace GimnasioApi.Data \
  --no-onconfiguring --no-pluralize --force
```

**Con la Consola del Administrador de Paquetes de Visual Studio**

```powershell
Scaffold-DbContext "Server=localhost;Database=GimnasioDB;Trusted_Connection=True;TrustServerCertificate=True" `
  Microsoft.EntityFrameworkCore.SqlServer `
  -Context GimnasioDbContext -ContextDir Data -OutputDir Models `
  -NoOnConfiguring -NoPluralize -Force
```

> `--no-pluralize` hace que las clases se llamen igual que las tablas (`Socios`,
> `Entrenadores`), en vez de los nombres que el pluralizador inglés genera para palabras en
> español (`Entrenadore`, `SocioMembresium`).
>
> El archivo `Data/GimnasioDbContext.Resultados.cs` está escrito a mano y **no se pierde** al
> regenerar: usa `partial class` y el hook `OnModelCreatingPartial`.

---

## 5. Cuentas de prueba

El script del docente inserta tres usuarios de ejemplo con el texto `**HASH**` en la columna
`PasswordHash`, porque —como dice su propio comentario— el hash real lo debe generar el
backend. Al arrancar, la API detecta ese marcador y graba el hash verdadero con PBKDF2, de
modo que **no hace falta modificar el script**.

| Usuario | Contraseña | Rol | Para qué sirve |
|---|---|---|---|
| `admin` | `Admin123$` | ADMIN | Administra todo el sistema |
| `entrenador` | `Entrenador123$` | ENTRENADOR | Atiende al socio de demostración |
| `socio` | `Socio123$` | SOCIO | Consulta su historial y su plan |

El inicializador también deja asignado el socio de demostración a su entrenador, para que se
puedan probar de inmediato los permisos del rol ENTRENADOR.

> Estas credenciales son únicamente para la demostración académica. En un entorno real habría
> que cambiarlas en el primer inicio de sesión.

---

## 6. Cómo autenticarse

### Obtener el token

```bash
curl -X POST http://localhost:5058/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"usuario":"admin","password":"Admin123$"}'
```

```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...",
  "refreshToken": "m_wgfGk1FDyl0YnPoqKLRdO1jpGhBXQxelp1Pze...",
  "tokenType": "Bearer",
  "expiresIn": 1800,
  "accessTokenExpiresAt": "2026-12-02T13:25:35Z",
  "refreshTokenExpiresAt": "2026-12-09T12:55:35Z",
  "usuario": {
    "userId": 1,
    "userName": "admin",
    "email": "admin@gym.local",
    "roles": ["ADMIN"]
  }
}
```

El campo `usuario` incluye además `socioId` o `entrenadorId` cuando la cuenta tiene ese perfil.

### Usar el token

```bash
curl http://localhost:5058/api/socios \
  -H "Authorization: Bearer <accessToken>"
```

### Contenido del token

| Claim | Contenido |
|---|---|
| `sub` | `UserId` |
| `unique_name` | Nombre de usuario |
| `email` | Correo electrónico |
| `jti` | Identificador único del token |
| `iat`, `nbf`, `exp` | Emisión, inicio de validez y expiración |
| `iss`, `aud` | Emisor y audiencia |
| `role` | Uno por cada rol del usuario |
| `socioId` | Solo si la cuenta tiene perfil de socio |
| `entrenadorId` | Solo si la cuenta tiene perfil de entrenador |

Llevar `socioId` y `entrenadorId` dentro del token permite comprobar la propiedad de un
recurso sin consultar la base de datos en cada petición.

### Refrescar el token

El access token dura **30 minutos**. Cuando caduca, la API responde `401` con el código
`TOKEN_EXPIRADO` y la cabecera `Token-Expirado: true`. Con el refresh token (válido **7 días**)
se obtiene un par nuevo:

```bash
curl -X POST http://localhost:5058/api/auth/refresh \
  -H "Content-Type: application/json" \
  -d '{"refreshToken":"<refreshToken>"}'
```

**Cada refresco rota el token:** el refresh token usado queda revocado y se entrega uno nuevo.
Si alguien intenta reutilizar un token ya rotado, la API lo interpreta como un robo de
credenciales y **revoca todas las sesiones de ese usuario**.

---

## 7. Catálogo de endpoints

Los roles indicados son los que pueden *invocar* el endpoint. Dentro de él se comprueba además
que el usuario tenga permiso sobre la fila concreta (ver
[matriz de permisos](#8-matriz-de-permisos-por-rol)).

### Estado del servicio

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | `/api/health` | Público | Comprueba la API y la conexión a SQL Server |

### Autenticación — `/api/auth`

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| POST | `/login` | Público | Valida credenciales y devuelve el par de tokens |
| POST | `/refresh` | Público | Entrega un par nuevo y rota el refresh token |
| POST | `/logout` | Autenticado | Revoca el refresh token enviado |
| POST | `/logout-todas` | Autenticado | Revoca todos los refresh tokens del usuario |
| GET | `/perfil` | Autenticado | Devuelve el perfil y los roles del usuario |
| POST | `/cambiar-password` | Autenticado | Cambia la contraseña y cierra todas las sesiones |

### Socios — `/api/socios`

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | `/` | ADMIN | Listado paginado con la membresía vigente |
| GET | `/asignados` | ENTRENADOR | Socios que tiene asignados |
| GET | `/mi-perfil` | SOCIO | Su propia ficha |
| GET | `/{socioId}` | ADMIN, ENTRENADOR, SOCIO | Detalle con edad, IMC, entrenadores y membresías |
| POST | `/` | ADMIN | Registra el socio, su cuenta y su membresía inicial |
| PUT | `/{socioId}` | ADMIN, SOCIO | Actualiza los datos del perfil |
| DELETE | `/{socioId}` | ADMIN | Baja lógica del socio y de su cuenta |
| PATCH | `/{socioId}/reactivar` | ADMIN | Reactiva un socio dado de baja |
| POST | `/{socioId}/entrenadores/{entrenadorId}` | ADMIN | Asigna un entrenador |
| DELETE | `/{socioId}/entrenadores/{entrenadorId}` | ADMIN | Da de baja la asignación |

**Filtros de `GET /api/socios`:** `buscar`, `activo`, `conMembresiaVigente`, `page`, `pageSize`.

### Entrenadores — `/api/entrenadores`

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | `/` | ADMIN, ENTRENADOR | Listado con el número de socios asignados |
| GET | `/mi-perfil` | ENTRENADOR | Su propio perfil |
| GET | `/{entrenadorId}` | ADMIN, ENTRENADOR | Detalle del entrenador |
| POST | `/` | **Solo ADMIN** | Registra el entrenador y su cuenta |
| PUT | `/{entrenadorId}` | **Solo ADMIN** | Actualiza sus datos profesionales |
| DELETE | `/{entrenadorId}` | **Solo ADMIN** | Baja lógica y liberación de sus asignaciones |

**Filtros:** `buscar`, `especialidad`, `activo`, `page`, `pageSize`.

### Membresías — `/api/membresias`

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | `/` | Autenticado | Catálogo de planes |
| GET | `/{membresiaId}` | Autenticado | Detalle de un plan |
| GET | `/por-vencer?dias=7` | **Solo ADMIN** | Vencimientos próximos (procedimiento almacenado) |
| GET | `/mis-membresias` | SOCIO | Sus propias membresías |
| GET | `/socio/{socioId}` | ADMIN, ENTRENADOR, SOCIO | Historial de membresías de un socio |
| POST | `/` | **Solo ADMIN** | Crea un plan |
| PUT | `/{membresiaId}` | **Solo ADMIN** | Actualiza un plan |
| DELETE | `/{membresiaId}` | **Solo ADMIN** | Baja lógica del plan |
| POST | `/asignar` | **Solo ADMIN** | Contrata un plan para un socio |
| PATCH | `/contratadas/{id}/estado` | **Solo ADMIN** | Cambia el estado de una contratación |

**Filtros:** `buscar`, `activo`, `precioMinimo`, `precioMaximo`, `page`, `pageSize`.

### Asistencias — `/api/asistencias`

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| POST | `/` | ADMIN, ENTRENADOR | Registra la entrada del socio |
| PUT | `/{asistenciaId}/salida` | ADMIN, ENTRENADOR | Registra la salida y calcula la duración |
| GET | `/` | **Solo ADMIN** | Historial global con filtros |
| GET | `/mi-historial` | SOCIO | Su propio historial |
| GET | `/mi-resumen` | SOCIO | Su resumen (procedimiento almacenado) |
| GET | `/socio/{socioId}` | ADMIN, ENTRENADOR, SOCIO | Historial de un socio |
| GET | `/resumen/{socioId}` | ADMIN, ENTRENADOR | Resumen de un socio (procedimiento almacenado) |

**Filtros:** `socioId`, `desde`, `hasta`, `soloEnCurso`, `page`, `pageSize`.

### Rutinas — `/api/rutinas`

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | `/mi-plan` | SOCIO | Su plan de entrenamiento vigente |
| GET | `/mis-rutinas` | ENTRENADOR | Rutinas que ha diseñado |
| GET | `/socio/{socioId}` | ADMIN, ENTRENADOR, SOCIO | Rutinas de un socio |
| GET | `/{rutinaId}` | ADMIN, ENTRENADOR, SOCIO | Detalle con los ejercicios ordenados |
| POST | `/` | ADMIN, ENTRENADOR | Crea la rutina con su detalle |
| PUT | `/{rutinaId}` | ADMIN, ENTRENADOR | Actualiza la cabecera |
| POST | `/{rutinaId}/ejercicios` | ADMIN, ENTRENADOR | Agrega un ejercicio |
| DELETE | `/{rutinaId}/ejercicios/{ejercicioId}` | ADMIN, ENTRENADOR | Quita un ejercicio |
| DELETE | `/{rutinaId}` | ADMIN, ENTRENADOR | Cierra la rutina (baja lógica) |

### Ejercicios — `/api/ejercicios`

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | `/` | Autenticado | Catálogo de ejercicios |
| GET | `/{ejercicioId}` | Autenticado | Detalle de un ejercicio |
| POST | `/` | **Solo ADMIN** | Agrega un ejercicio al catálogo |
| PUT | `/{ejercicioId}` | **Solo ADMIN** | Actualiza un ejercicio |
| DELETE | `/{ejercicioId}` | **Solo ADMIN** | Baja lógica del ejercicio |

**Filtros:** `buscar`, `grupoMuscular`, `activo`, `page`, `pageSize`.

---

## 8. Matriz de permisos por rol

El control de acceso trabaja en dos niveles:

1. **Por endpoint** — con `[Authorize(Roles = ...)]`, decide qué rol puede llamar a la ruta.
2. **Por fila** — la clase `AutorizacionRecursos` decide sobre qué registros concretos puede
   operar ese usuario. Es lo que impide que un socio lea los datos de otro.

| Acción | ADMIN | ENTRENADOR | SOCIO |
|---|:---:|:---:|:---:|
| Listar todos los socios | ✅ | ❌ | ❌ |
| Ver los socios asignados | ✅ | ✅ solo los suyos | ❌ |
| Ver la ficha de un socio | ✅ cualquiera | ✅ solo asignados | ✅ solo la propia |
| Registrar un socio | ✅ | ❌ | ❌ |
| Modificar un socio | ✅ cualquiera | ❌ | ✅ solo el propio |
| Dar de baja a un socio | ✅ | ❌ | ❌ |
| Registrar un entrenador | ✅ | ❌ | ❌ |
| Asignar entrenador a socio | ✅ | ❌ | ❌ |
| Crear o modificar planes | ✅ | ❌ | ❌ |
| Contratar una membresía | ✅ | ❌ | ❌ |
| Ver membresías de un socio | ✅ cualquiera | ✅ solo asignados | ✅ solo las propias |
| Ver vencimientos próximos | ✅ | ❌ | ❌ |
| Registrar asistencias | ✅ cualquiera | ✅ solo asignados | ❌ |
| Ver el historial global | ✅ | ❌ | ❌ |
| Ver el historial de un socio | ✅ cualquiera | ✅ solo asignados | ✅ solo el propio |
| Crear o modificar rutinas | ✅ cualquiera | ✅ solo asignados | ❌ |
| Ver el plan de entrenamiento | ✅ cualquiera | ✅ solo asignados | ✅ solo el propio |
| Consultar los catálogos | ✅ | ✅ | ✅ |

**Qué devuelve la API en cada caso:**

- Sin token o con token inválido → `401` con código `NO_AUTENTICADO`
- Token caducado → `401` con código `TOKEN_EXPIRADO` y cabecera `Token-Expirado: true`
- Cuenta desactivada después de emitirse el token → `401` con código `CUENTA_DESACTIVADA`
- Rol sin permiso sobre la ruta → `403` con código `ACCESO_DENEGADO`
- Rol correcto pero sin permiso sobre esa fila → `403` con un mensaje concreto, por ejemplo
  *«Solo puede consultar la información de los socios que tiene asignados.»*

---

## 9. Ejemplos de uso

### Registrar un socio con su membresía inicial

```bash
curl -X POST http://localhost:5058/api/socios \
  -H "Authorization: Bearer <token-admin>" \
  -H "Content-Type: application/json" \
  -d '{
    "userName": "jperez",
    "email": "jperez@gym.local",
    "password": "Jperez2026x",
    "phoneNumber": "+51999111222",
    "fechaNacimiento": "1999-05-10",
    "genero": "M",
    "alturaCm": 178,
    "pesoKg": 75.5,
    "emergenciaNombre": "Maria Perez",
    "emergenciaTelefono": "+51999333444",
    "membresiaId": 2
  }'
```

`201 Created`:

```json
{
  "socioId": 4,
  "userId": 7,
  "userName": "jperez",
  "email": "jperez@gym.local",
  "fechaNacimiento": "1999-05-10",
  "edad": 27,
  "genero": "M",
  "alturaCm": 178.00,
  "pesoKg": 75.50,
  "imc": 23.83,
  "fechaRegistro": "2026-12-02",
  "isActive": true,
  "entrenadores": [],
  "membresias": [
    {
      "socioMembresiaId": 5,
      "membresiaId": 2,
      "membresia": "Plus",
      "fechaInicio": "2026-12-02",
      "fechaFin": "2027-01-01",
      "estado": "ACTIVA",
      "montoPagado": 149.00,
      "vigente": true
    }
  ]
}
```

Esta única llamada escribe en `Users`, `UserRoles`, `Socios` y `SocioMembresia` **dentro de una
transacción**. Si cualquier paso falla —por ejemplo, si el plan no existe— no se crea nada.

### Registrar la entrada y la salida de un socio

```bash
# Entrada
curl -X POST http://localhost:5058/api/asistencias \
  -H "Authorization: Bearer <token-entrenador>" \
  -H "Content-Type: application/json" \
  -d '{"socioId": 1, "observaciones": "Sesion de piernas"}'
```

```json
{
  "asistenciaId": 12,
  "socioId": 1,
  "socio": "socio",
  "fechaHoraEntrada": "2026-12-02T08:15:00",
  "enCurso": true,
  "observaciones": "Sesion de piernas",
  "registradaPorUserId": 2,
  "registradaPor": "entrenador"
}
```

```bash
# Salida
curl -X PUT http://localhost:5058/api/asistencias/12/salida \
  -H "Authorization: Bearer <token-entrenador>" \
  -H "Content-Type: application/json" -d '{}'
```

```json
{
  "asistenciaId": 12,
  "fechaHoraEntrada": "2026-12-02T08:15:00",
  "fechaHoraSalida": "2026-12-02T09:42:00",
  "duracionMinutos": 87,
  "enCurso": false
}
```

### Crear un plan de entrenamiento

```bash
curl -X POST http://localhost:5058/api/rutinas \
  -H "Authorization: Bearer <token-entrenador>" \
  -H "Content-Type: application/json" \
  -d '{
    "socioId": 1,
    "nombre": "Full Body - Fase 1",
    "objetivo": "Adaptacion neuromuscular",
    "ejercicios": [
      { "ejercicioId": 1, "orden": 1, "series": 4, "repeticiones": 8, "descansoSegundos": 90 },
      { "ejercicioId": 2, "orden": 2, "series": 3, "repeticiones": 12, "descansoSegundos": 60 }
    ]
  }'
```

### Consultas del socio sobre sus propios datos

```bash
curl http://localhost:5058/api/rutinas/mi-plan        -H "Authorization: Bearer <token-socio>"
curl http://localhost:5058/api/asistencias/mi-historial -H "Authorization: Bearer <token-socio>"
curl http://localhost:5058/api/asistencias/mi-resumen   -H "Authorization: Bearer <token-socio>"
```

`mi-resumen` se resuelve con el procedimiento almacenado
`usp_ResumenAsistenciasPorSocio`:

```json
{
  "socioId": 1,
  "fechaInicio": "2026-11-02",
  "fechaFin": "2026-12-02",
  "totalVisitas": 8,
  "visitasCerradas": 7,
  "visitasSinSalida": 1,
  "promedioMinutos": 74.29,
  "primeraVisita": "2026-11-04T07:30:00",
  "ultimaVisita": "2026-12-02T08:15:00",
  "diasDistintos": 8
}
```

### Membresías próximas a vencer

```bash
curl "http://localhost:5058/api/membresias/por-vencer?dias=15" \
  -H "Authorization: Bearer <token-admin>"
```

```json
[
  {
    "socioMembresiaId": 1,
    "socioId": 1,
    "socio": "socio",
    "correo": "socio@gym.local",
    "membresia": "Plus",
    "fechaInicio": "2026-11-20",
    "fechaFin": "2026-12-20",
    "diasRestantes": 18,
    "estado": "ACTIVA",
    "montoPagado": 149.00
  }
]
```

### Qué pasa cuando algo va mal

```bash
# Un socio intenta leer la ficha de otro
curl http://localhost:5058/api/socios/2 -H "Authorization: Bearer <token-socio>"
```

```json
{
  "status": 403,
  "code": "ACCESO_DENEGADO",
  "message": "Solo puede consultar su propia informacion.",
  "path": "/api/socios/2",
  "timestamp": "2026-12-02T12:58:11Z",
  "traceId": "0HNQGEDSO6S5M:00000007"
}
```

```bash
# Datos inválidos
curl -X POST http://localhost:5058/api/socios \
  -H "Authorization: Bearer <token-admin>" -H "Content-Type: application/json" \
  -d '{"userName":"ab","email":"no-es-correo","password":"123"}'
```

```json
{
  "status": 400,
  "code": "VALIDACION_FALLIDA",
  "message": "Los datos enviados no son validos. Revise el detalle por campo.",
  "path": "/api/socios",
  "errors": {
    "UserName": ["El nombre de usuario debe tener entre 3 y 100 caracteres."],
    "Email": ["El correo electronico no tiene un formato valido."],
    "Password": [
      "La contraseña debe tener al menos 8 caracteres.",
      "La contraseña debe incluir al menos una minuscula, una mayuscula y un numero."
    ]
  }
}
```

---

## 10. Comportamiento de la API

### Códigos HTTP

| Código | Cuándo se devuelve |
|---|---|
| `200 OK` | Consulta o actualización correcta |
| `201 Created` | Recurso creado; incluye la cabecera `Location` |
| `204 No Content` | Operación correcta sin cuerpo (bajas, logout) |
| `400 Bad Request` | Falla una Data Annotation; incluye el detalle por campo |
| `401 Unauthorized` | Falta el token, es inválido, caducó o la cuenta fue desactivada |
| `403 Forbidden` | El rol no tiene permiso, o el usuario no es dueño del recurso |
| `404 Not Found` | El recurso no existe |
| `409 Conflict` | Choca con el estado actual: duplicados, operación ya realizada |
| `422 Unprocessable Entity` | Los datos son correctos pero rompen una regla de negocio |
| `500 Internal Server Error` | Error inesperado; se registra en el log con su `traceId` |

**Criterio entre `400` y `422`:** `400` es un error de *forma* (un campo obligatorio vacío, un
correo mal escrito), detectado por las Data Annotations antes de llegar al servicio. `422` es
un error de *fondo*: los datos son correctos en sí mismos, pero la operación no tiene sentido
en el estado actual del sistema (un socio sin membresía vigente no puede entrar al gimnasio).

### Formato único de error

Todos los errores comparten la misma forma, incluidos los `401` y `403` que genera el
middleware de JWT:

```json
{
  "status": 409,
  "code": "REGISTRO_DUPLICADO",
  "message": "Ya existe una cuenta con el nombre de usuario 'jperez'.",
  "path": "/api/socios",
  "timestamp": "2026-12-02T12:58:11Z",
  "traceId": "0HNQGEDSO6S5M:00000007",
  "errors": { "campo": ["mensaje"] }
}
```

`errors` solo aparece en los fallos de validación. `traceId` permite localizar el error exacto
en el log del servidor.

### Códigos de error

| Código | HTTP | Significado |
|---|---|---|
| `VALIDACION_FALLIDA` | 400 | Una o más Data Annotations no se cumplen |
| `NO_AUTENTICADO` | 401 | Falta el token o la firma no es válida |
| `TOKEN_EXPIRADO` | 401 | El access token caducó: llame a `/api/auth/refresh` |
| `CUENTA_DESACTIVADA` | 401 | La cuenta se desactivó después de emitirse el token |
| `ACCESO_DENEGADO` | 403 | Sin permiso sobre la ruta o sobre el recurso |
| `RECURSO_NO_ENCONTRADO` | 404 | El identificador no existe |
| `CONFLICTO` | 409 | Choca con el estado actual de los datos |
| `REGISTRO_DUPLICADO` | 409 | Choca con un índice único de la base de datos |
| `REGLA_DE_NEGOCIO` | 422 | Incumple una regla del dominio |
| `RESTRICCION_DE_DATOS` | 422 | Viola una FK o un CHECK de la base de datos |
| `ERROR_BASE_DE_DATOS` | 500 | Fallo al acceder a SQL Server |
| `ERROR_INTERNO` | 500 | Error no previsto |

### Reglas de negocio

**Asistencias**
- El socio debe estar activo y tener una membresía **vigente** en esa fecha.
- No puede haber dos visitas abiertas a la vez: primero hay que registrar la salida.
- Solo se admite una entrada por socio y día.
- La salida no puede ser anterior a la entrada ni estar en el futuro.

**Membresías**
- Un socio no puede tener dos membresías `ACTIVA` al mismo tiempo: al contratar un plan nuevo,
  las anteriores pasan a `VENCIDA` dentro de la misma transacción.
- Una membresía `CANCELADA` no admite más cambios de estado.
- Los planes no se borran, se desactivan: hay contrataciones que los referencian.

**Rutinas**
- Un socio tiene como máximo un plan activo: al crear uno nuevo se cierran los anteriores.
- No se puede repetir el mismo ejercicio ni el mismo orden dentro de una rutina.
- Todos los ejercicios deben existir y estar activos.
- Un socio puede consultar su plan, pero nunca modificarlo.

**Cuentas**
- `UserName` y `Email` son únicos; se valida antes de insertar para devolver un `409` claro.
- Las bajas son lógicas (`IsActive = false`), de modo que se conserva el historial.
- Al desactivar una cuenta, sus tokens vigentes dejan de funcionar de inmediato.

### Paginación

Los listados devuelven siempre la misma envoltura:

```json
{
  "items": [],
  "totalItems": 42,
  "page": 1,
  "pageSize": 20,
  "totalPages": 3,
  "hasPrevious": false,
  "hasNext": true
}
```

`pageSize` admite hasta 100. Los valores fuera de rango se **rechazan con `400`** en lugar de
corregirse en silencio, para que el cliente sepa que su petición era incorrecta.

### CORS

Los orígenes permitidos se configuran en `Cors:OrigenesPermitidos` dentro de
`appsettings.json`. Vienen preparados los puertos habituales de Angular, Vite y React:

```json
"Cors": {
  "OrigenesPermitidos": [
    "http://localhost:4200",
    "http://localhost:5173",
    "http://localhost:3000"
  ]
}
```

Postman y `curl` no aplican CORS, así que funcionan sin tocar nada.

---

## 11. Pruebas

### Colección de Postman

`postman/API-Gimnasio.postman_collection.json` contiene **107 peticiones** organizadas en 9
carpetas, con **124 comprobaciones automáticas** del código de estado y del contenido.

1. Importe la colección y el *environment* en Postman.
2. Compruebe que `baseUrl` apunte a `http://localhost:5058`.
3. Ejecútela completa con el **Collection Runner**.

Las peticiones de login guardan los tokens de los tres roles en variables de colección, así que
el resto funciona sin pegar tokens a mano. Las carpetas están ordenadas para ejecutarse en
secuencia y la colección se puede correr **tantas veces como haga falta**: la primera petición
regenera un sufijo que hace únicos los usuarios que se crean.

También se puede ejecutar desde la línea de comandos con
[Newman](https://github.com/postmanlabs/newman):

```bash
npm install -g newman
newman run postman/API-Gimnasio.postman_collection.json
```

Resultado de la última ejecución —la salida completa está en
`docs/evidencias/resultado-coleccion-postman.txt`:

```
┌─────────────────────────┬──────────────────┬─────────────────┐
│                         │         executed │          failed │
├─────────────────────────┼──────────────────┼─────────────────┤
│              iterations │                1 │               0 │
│                requests │              107 │               0 │
│            test-scripts │              107 │               0 │
│      prerequest-scripts │              108 │               0 │
│              assertions │              124 │               0 │
└─────────────────────────┴──────────────────┴─────────────────┘
```

### Pruebas funcionales por línea de comandos

`tests/pruebas-funcionales.sh` recorre la API con **124 casos** y comprueba que cada uno
devuelva el código HTTP esperado:

```bash
bash tests/pruebas-funcionales.sh
# o indicando otra URL:
bash tests/pruebas-funcionales.sh http://localhost:5058
```

Cubre 17 bloques: disponibilidad, autenticación, protección de rutas, refresco y rotación de
tokens, control de acceso por rol, propiedad de recursos, altas con sus validaciones,
transacciones y su reversión, reglas de asistencias, procedimientos almacenados, planes de
entrenamiento, el filtro de cuenta desactivada, cambio de contraseña, paginación y limpieza.

Resultado de la última ejecución (`docs/evidencias/resultado-pruebas-funcionales.txt`):

```
  Pruebas ejecutadas : 124
  Correctas          : 124
  Fallidas           : 0

 TODAS LAS PRUEBAS PASARON
```

### Verificación de integridad en la base de datos

`tests/verificacion-integridad.sql` comprueba **en SQL Server** que las reglas que la API
aplica dentro de transacciones se cumplen de verdad:

```bash
sqlcmd -S localhost -E -C -d GimnasioDB -i tests/verificacion-integridad.sql
```

Busca cuentas sin perfil o sin rol (lo que delataría una transacción a medias), socios con dos
membresías o dos rutinas activas, asistencias con la salida antes de la entrada, más de una
visita por día, contraseñas sin procesar y refresh tokens guardados en claro. **Todas las
consultas deben devolver 0 filas.** El resultado está en
`docs/evidencias/verificacion-integridad-bd.txt`.

### Swagger

Con la API en ejecución, <http://localhost:5058/swagger> permite probar cualquier endpoint
desde el navegador. Use el botón **Authorize** para pegar el token obtenido en `/api/auth/login`.

---

## 12. Decisiones técnicas

### Por qué se añadió la tabla `RefreshTokens`

La rúbrica pide **refresco de tokens** para el nivel sobresaliente, y un refresh token tiene
que poder revocarse: si no se guarda en ninguna parte, no hay forma de invalidarlo cuando el
usuario cierra sesión o cambia su contraseña.

Por eso se creó `dbo.RefreshTokens` en un script **aparte**
(`database/script-extension-api.sql`), que **solo añade** objetos nuevos:

- No modifica ninguna tabla, columna ni relación del script del docente.
- No cambia nombres ni elimina restricciones.
- El script original queda intacto y se sigue ejecutando primero.

De la tabla se guarda únicamente el **hash SHA-256** del token, nunca su valor en claro: quien
leyera la tabla no podría suplantar a ningún usuario. El access token sigue siendo *stateless*,
como exige el enunciado; solo el refresh token se persiste.

### Por qué solo se usa el `PasswordHasher` de Identity

El enunciado menciona .NET Core Identity, pero la base del docente trae **sus propias tablas de
seguridad** (`Users`, `Roles`, `UserRoles`) en lugar del esquema `AspNetUsers` que Identity
espera. Adoptar Identity completo habría obligado a sustituir esas tablas, algo que está
expresamente prohibido.

La solución respeta ambas cosas: se usa `PasswordHasher<T>`, el componente de Identity que
calcula el hash con **PBKDF2** (HMAC-SHA256, 100 000 iteraciones y *salt* por usuario), sobre
las tablas originales. Se aprovecha el algoritmo de Identity sin romper el esquema.

### Cómo se resolvió el marcador `**HASH**`

El script inserta los usuarios de ejemplo con el literal `**HASH**` y un comentario que indica
que el hash real lo genera el backend. La clase `Data/DbInitializer.cs` hace exactamente eso al
arrancar: busca las cuentas con ese marcador y graba el hash verdadero. Es **idempotente** y
evita tener que tocar el script.

### Por qué las entidades se llaman igual que las tablas

Se usó `--no-pluralize` en el scaffolding. El pluralizador de EF Core aplica reglas del inglés,
que sobre nombres en español producen clases como `Entrenadore` o `SocioMembresium`. Con esa
opción, cada clase se llama igual que su tabla y el mapeo se lee sin ambigüedad.

### Por qué conviven la hora local y la hora UTC

El script del docente declara los valores por defecto de las columnas de dominio con
`SYSDATETIME()`, que devuelve la hora **local** del servidor. Si la aplicación escribiera en
esas mismas columnas usando `DateTime.UtcNow`, las filas creadas por el script y las creadas
por la API quedarían desfasadas cinco horas.

Por eso todas las fechas pasan por `Common/Fechas.cs`, que distingue de forma explícita los dos
casos:

| Uso | Método | Equivale a |
|---|---|---|
| Columnas con `DEFAULT SYSDATETIME()` y asistencias | `Fechas.Ahora` | Hora local del servidor |
| `RefreshTokens` y los claims del JWT | `Fechas.AhoraUtc` | UTC, como exige el estándar |

El helper además trunca los milisegundos, porque las columnas son `DATETIME2(0)`: así el valor
que queda en memoria es exactamente el que guarda SQL Server, que de otro modo redondearía al
segundo más próximo.

### Por qué no se activó `EnableRetryOnFailure`

La estrategia de reintentos de SQL Server es **incompatible con las transacciones explícitas**
que usan los servicios: EF Core lanza una excepción si se abre una transacción con reintentos
activados. Envolver cada transacción en una estrategia de ejecución habría añadido complejidad
sin aportar nada en un proyecto que corre contra una base local, así que se prefirió el código
más simple y se documentó la razón en `Program.cs`.

### Repository + Unit of Work

Los repositorios concentran las consultas LINQ y **no guardan cambios**; de eso se encarga el
`UnitOfWork`. Así un servicio puede agrupar operaciones de varios repositorios en una sola
transacción —por ejemplo, el alta de un socio escribe en cuatro tablas— sin que los
repositorios tengan que saber nada unos de otros.

### Dónde viven las reglas de acceso

Los atributos `[Authorize(Roles = ...)]` solo deciden **quién puede llamar** a un endpoint.
Saber **sobre qué filas** puede operar es otra cosa, y vive en una única clase,
`Services/AutorizacionRecursos.cs`. Tenerlo centralizado evita repetir la misma comprobación en
siete controladores y hace que cambiar una regla sea un cambio en un solo sitio.

### Filtro de seguridad propio

`Security/UsuarioActivoFilter.cs` cubre un hueco propio de JWT: un token firmado sigue siendo
criptográficamente válido hasta que expira, aunque entre tanto el administrador haya
desactivado la cuenta. El filtro se ejecuta después de validar el token, comprueba contra la
base de datos que el usuario siga activo y, si no lo está, corta la petición con `401` y el
código `CUENTA_DESACTIVADA`. Es el caso que prueban las líneas del bloque 14 de
`tests/pruebas-funcionales.sh`.

### Consultas pensadas para los índices

Las consultas por día comparan rangos (`FechaHoraEntrada >= @inicio AND < @fin`) en lugar de
aplicar `CONVERT(date, ...)` sobre la columna, porque una función sobre la columna impediría
usar el índice `IX_Asistencias_Socio_Fecha`. En los listados, los datos relacionados se
resuelven con subconsultas correlacionadas dentro de la misma sentencia SQL, o con una única
consulta agrupada, para evitar el problema N+1.

---

## 13. Solución de problemas

| Síntoma | Causa probable | Solución |
|---|---|---|
| Al arrancar: *«No se pudo conectar con la base de datos GimnasioDB»* | La base no existe o la cadena de conexión es incorrecta | Ejecute los dos scripts del paso 2 y revise `appsettings.Development.json` |
| Al arrancar: *«Faltan objetos en la base de datos»* | Falta ejecutar el script de extensión | `sqlcmd -S localhost -E -C -i database/script-extension-api.sql` |
| `A connection was successfully established... certificate` | SQL Server pide TLS | Añada `TrustServerCertificate=True` a la cadena |
| El login devuelve `401` con las credenciales de la tabla | Las contraseñas de demostración se cambiaron | Vuelva a dejarlas en su estado inicial: `UPDATE dbo.Users SET PasswordHash = N'**HASH**' WHERE UserName IN (N'admin', N'entrenador', N'socio');` y reinicie la API |
| `401` con la cabecera `Token-Expirado: true` | El access token caducó (30 min) | Llame a `POST /api/auth/refresh` |
| `401` con el código `CUENTA_DESACTIVADA` | La cuenta se dio de baja | Reactívela con `PATCH /api/socios/{id}/reactivar` |
| `403` con un token correcto | El rol no tiene permiso, o no es dueño del recurso | Revise la [matriz de permisos](#8-matriz-de-permisos-por-rol); el mensaje indica el motivo exacto |
| `409` al registrar un socio | El usuario o el correo ya existen | Use otros valores: ambos tienen índice único |
| `422` al registrar una asistencia | El socio no tiene membresía vigente | Contrate un plan con `POST /api/membresias/asignar` |
| El puerto 5058 está ocupado | Otra aplicación lo usa | Cambie `applicationUrl` en `Properties/launchSettings.json` |
| `dotnet ef` no se reconoce | Falta la herramienta | `dotnet tool install --global dotnet-ef` |

---


