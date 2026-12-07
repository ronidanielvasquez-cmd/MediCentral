using MediCentralAPI.Data;
using MediCentralAPI.Seguridad;
using MediCentralAPI.Servicios;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;  

var jwt = JwtOpciones.Cargar(builder.Configuration);   // falla al iniciar si no hay clave
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<Db>();
builder.Services.AddSingleton<ExpedienteServicio>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Pegue el token que devuelve POST /api/auth/login (sin la palabra Bearer)."
    });
    o.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});
builder.Services.AddCors(o => o.AddPolicy("Frontend", p => p
    .WithOrigins("http://localhost:5173", "http://localhost:3000") // React (Vite / CRA)
    .AllowAnyHeader()
    .AllowAnyMethod()));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;   // conserva los nombres cortos del token (role, sub, unique_name)
        o.TokenValidationParameters = jwt.ParametrosValidacion();
        o.Events = new JwtBearerEvents
        {
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await ctx.Response.WriteAsJsonAsync(new { error = "Debe iniciar sesión o su sesión venció." });
            },
            OnForbidden = async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsJsonAsync(new { error = "Su rol no tiene permiso para esta operación." });
            }
        };
    });

// Todo endpoint exige token de un rol del personal, salvo los marcados con [AllowAnonymous] (login y health).
builder.Services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder()
    .RequireAuthenticatedUser()
    .RequireRole(Roles.Administrador, Roles.Doctor, Roles.Enfermero)
    .Build());

var app = builder.Build();

// Red de seguridad para errores de SQL Server. Las validaciones de negocio no llegan aquí:
// los procedimientos las devuelven en @pnTipoMensaje / @pcMensaje y los controladores responden 400.
// Duplicados (2627/2601) y llaves foráneas/CHECK (547) se traducen en ErroresSql: 409/400 con mensaje claro.
app.UseExceptionHandler(errorApp => errorApp.Run(async ctx =>
{
    var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    var status = StatusCodes.Status500InternalServerError;
    var mensaje = "Error interno del servidor.";

    if (ex is SqlException sql)
        (status, mensaje) = ErroresSql.Traducir(sql);

    if (status == StatusCodes.Status500InternalServerError)   // solo los inesperados quedan en el log
        ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Errores").LogError(ex, "Error no controlado en {Ruta}", ctx.Request.Path);

    ctx.Response.StatusCode = status;
    await ctx.Response.WriteAsJsonAsync(new { error = mensaje });
}));

app.UseSwagger();
app.UseSwaggerUI();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
