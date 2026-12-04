using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GimnasioApi.Configurations;
using GimnasioApi.Data;
using GimnasioApi.Dtos.Common;
using GimnasioApi.Middleware;
using GimnasioApi.Models;
using GimnasioApi.Repositories;
using GimnasioApi.Security;
using GimnasioApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// 1) Configuracion del JWT
//    Se valida con Data Annotations al arrancar: si falta la clave o es
//    demasiado corta, la aplicacion no llega a atender peticiones.
// ---------------------------------------------------------------------------
builder.Services
    .AddOptions<JwtSettings>()
    .Bind(builder.Configuration.GetSection(JwtSettings.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
    ?? throw new InvalidOperationException(
        "Falta la seccion 'Jwt' en la configuracion (appsettings.json).");

// ---------------------------------------------------------------------------
// 2) Conexion a SQL Server con Entity Framework Core
// ---------------------------------------------------------------------------
var cadenaConexion = builder.Configuration.GetConnectionString("GimnasioDB")
    ?? throw new InvalidOperationException(
        "Falta la cadena de conexion 'GimnasioDB' en la configuracion (appsettings.json).");

builder.Services.AddDbContext<GimnasioDbContext>(options =>
{
    // No se habilita EnableRetryOnFailure a proposito: la estrategia de
    // reintentos de SQL Server es incompatible con las transacciones
    // explicitas (BeginTransaction) que usan los servicios.
    options.UseSqlServer(cadenaConexion);

    if (builder.Environment.IsDevelopment())
    {
        options.EnableDetailedErrors();
        options.EnableSensitiveDataLogging();
    }
});

// ---------------------------------------------------------------------------
// 3) Inyeccion de dependencias: repositorios y servicios
// ---------------------------------------------------------------------------
builder.Services.AddHttpContextAccessor();

// Hash de contraseñas con PBKDF2, tomado de .NET Core Identity. Se usa solo el
// PasswordHasher porque la base del docente trae sus propias tablas de
// seguridad (Users, Roles, UserRoles) en lugar del esquema AspNetUsers.
builder.Services.AddSingleton<IPasswordHasher<Users>, PasswordHasher<Users>>();

builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<ISocioRepository, SocioRepository>();
builder.Services.AddScoped<IEntrenadorRepository, EntrenadorRepository>();
builder.Services.AddScoped<IMembresiaRepository, MembresiaRepository>();
builder.Services.AddScoped<IAsistenciaRepository, AsistenciaRepository>();
builder.Services.AddScoped<IRutinaRepository, RutinaRepository>();
builder.Services.AddScoped<IEjercicioRepository, EjercicioRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<IAutorizacionRecursos, AutorizacionRecursos>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<ICuentaService, CuentaService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ISocioService, SocioService>();
builder.Services.AddScoped<IEntrenadorService, EntrenadorService>();
builder.Services.AddScoped<IMembresiaService, MembresiaService>();
builder.Services.AddScoped<IAsistenciaService, AsistenciaService>();
builder.Services.AddScoped<IRutinaService, RutinaService>();
builder.Services.AddScoped<IEjercicioService, EjercicioService>();
builder.Services.AddScoped<DbInitializer>();

// ---------------------------------------------------------------------------
// 4) Autenticacion con JWT (sin estado)
// ---------------------------------------------------------------------------
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        // En desarrollo se permite HTTP para poder probar con Postman.
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.SaveToken = true;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,

            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,

            // Comprueba la firma HMAC-SHA256 con la clave configurada.
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),

            ValidateLifetime = true,
            // Sin tolerancia: un token expirado se rechaza de inmediato.
            ClockSkew = TimeSpan.Zero,

            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
            NameClaimType = System.Security.Claims.ClaimTypes.Name
        };

        // Respuestas 401/403 con el mismo formato de error del resto de la API.
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                // Permite que el cliente distinga "token caducado" de "token invalido"
                // y sepa que debe llamar a /api/auth/refresh.
                if (context.Exception is SecurityTokenExpiredException)
                {
                    context.Response.Headers.Append("Token-Expirado", "true");
                }

                return Task.CompletedTask;
            },

            OnChallenge = async context =>
            {
                context.HandleResponse();

                var expirado = context.Response.Headers.ContainsKey("Token-Expirado");

                await EscribirErrorAsync(
                    context.HttpContext,
                    StatusCodes.Status401Unauthorized,
                    expirado ? "TOKEN_EXPIRADO" : "NO_AUTENTICADO",
                    expirado
                        ? "El token de acceso expiro. Solicite uno nuevo en POST /api/auth/refresh."
                        : "Debe iniciar sesion y enviar el token en la cabecera 'Authorization: Bearer {token}'.");
            },

            OnForbidden = async context => await EscribirErrorAsync(
                context.HttpContext,
                StatusCodes.Status403Forbidden,
                "ACCESO_DENEGADO",
                "Su rol no tiene permiso para ejecutar esta operacion.")
        };
    });

// ---------------------------------------------------------------------------
// 5) Autorizacion por roles
// ---------------------------------------------------------------------------
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        // Todo endpoint exige autenticacion salvo que se marque [AllowAnonymous].
        .RequireAuthenticatedUser()
        .Build())
    .AddPolicy("SoloAdmin", policy => policy.RequireRole(GimnasioApi.Common.RolesApp.Admin))
    .AddPolicy("PersonalDelGimnasio", policy => policy.RequireRole(
        GimnasioApi.Common.RolesApp.Admin,
        GimnasioApi.Common.RolesApp.Entrenador));

// ---------------------------------------------------------------------------
// 6) CORS
// ---------------------------------------------------------------------------
const string PoliticaCors = "PoliticaGimnasio";
var origenesPermitidos = builder.Configuration
    .GetSection("Cors:OrigenesPermitidos")
    .Get<string[]>() ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddPolicy(PoliticaCors, policy =>
    {
        if (origenesPermitidos.Length > 0)
        {
            policy.WithOrigins(origenesPermitidos)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .WithExposedHeaders("Token-Expirado");
        }
        else
        {
            // Sin origenes configurados la API solo se consume desde
            // herramientas como Postman, que no aplican CORS.
            policy.WithOrigins("http://localhost")
                  .AllowAnyHeader()
                  .AllowAnyMethod();
        }
    });
});

// ---------------------------------------------------------------------------
// 7) Controladores, validacion de modelo y serializacion
// ---------------------------------------------------------------------------
builder.Services
    .AddControllers(options =>
    {
        // Filtro propio: corta la peticion si la cuenta del token fue
        // desactivada despues de emitirse el token.
        options.Filters.Add<UsuarioActivoFilter>();
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// Las violaciones de Data Annotations se devuelven con el mismo formato de
// error que el resto de la API, en lugar del ProblemDetails por defecto.
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errores = context.ModelState
            .Where(entrada => entrada.Value?.Errors.Count > 0)
            .ToDictionary(
                entrada => entrada.Key,
                entrada => entrada.Value!.Errors
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "Valor invalido."
                        : error.ErrorMessage)
                    .ToArray());

        return new BadRequestObjectResult(new ErrorResponse
        {
            Status = StatusCodes.Status400BadRequest,
            Code = "VALIDACION_FALLIDA",
            Message = "Los datos enviados no son validos. Revise el detalle por campo.",
            Path = context.HttpContext.Request.Path,
            TraceId = context.HttpContext.TraceIdentifier,
            Errors = errores
        });
    };
});

// ---------------------------------------------------------------------------
// 8) Documentacion con Swagger
// ---------------------------------------------------------------------------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "API Gimnasio",
        Version = "v1",
        Description =
            "API RESTful para la administracion de un gimnasio deportivo: socios, entrenadores, " +
            "membresias, asistencias y planes de entrenamiento. " +
            "Autenticacion sin estado con JWT y autorizacion por roles (ADMIN, ENTRENADOR, SOCIO)."
    });

    // Boton "Authorize" para pegar el token en Swagger UI.
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Pegue unicamente el token devuelto por /api/auth/login."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });

    // Incluye los comentarios XML de controladores y DTOs.
    var archivoXml = Path.Combine(
        AppContext.BaseDirectory,
        $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml");

    if (File.Exists(archivoXml))
    {
        options.IncludeXmlComments(archivoXml);
    }
});

var app = builder.Build();

// ---------------------------------------------------------------------------
// 9) Comprobacion de seguridad de la configuracion
// ---------------------------------------------------------------------------
if (!app.Environment.IsDevelopment() &&
    jwtSettings.Key.Contains("desarrollo", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException(
        "La clave JWT de desarrollo no puede usarse fuera de Development. " +
        "Defina la variable de entorno Jwt__Key con una clave propia.");
}

// ---------------------------------------------------------------------------
// 10) Pipeline de la aplicacion
//     El manejo de errores va primero para capturar todo lo que ocurra despues.
// ---------------------------------------------------------------------------
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "API Gimnasio v1");
        options.DocumentTitle = "API Gimnasio - Documentacion";
    });
}
else
{
    app.UseHttpsRedirection();
}

app.UseCors(PoliticaCors);

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Endpoint publico de diagnostico: confirma que la API responde y que la
// conexion con SQL Server funciona.
app.MapGet("/api/health", async (GimnasioDbContext context, CancellationToken cancellationToken) =>
{
    var conectado = await context.Database.CanConnectAsync(cancellationToken);

    return Results.Ok(new
    {
        estado = conectado ? "OK" : "SIN_BASE_DE_DATOS",
        baseDeDatos = context.Database.GetDbConnection().Database,
        fechaUtc = DateTime.UtcNow
    });
})
.AllowAnonymous()
.WithTags("Health");

// ---------------------------------------------------------------------------
// 11) Preparacion de los datos de demostracion del script del docente
// ---------------------------------------------------------------------------
using (var scope = app.Services.CreateScope())
{
    var inicializador = scope.ServiceProvider.GetRequiredService<DbInitializer>();
    await inicializador.EjecutarAsync();
}

app.Run();

// ---------------------------------------------------------------------------
// Utilidad compartida por los eventos del JwtBearer para escribir el error.
// ---------------------------------------------------------------------------
static async Task EscribirErrorAsync(HttpContext context, int status, string code, string mensaje)
{
    if (context.Response.HasStarted)
    {
        return;
    }

    context.Response.StatusCode = status;
    context.Response.ContentType = "application/json; charset=utf-8";

    var respuesta = new ErrorResponse
    {
        Status = status,
        Code = code,
        Message = mensaje,
        Path = context.Request.Path,
        TraceId = context.TraceIdentifier
    };

    await context.Response.WriteAsync(JsonSerializer.Serialize(respuesta, new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    }));
}
