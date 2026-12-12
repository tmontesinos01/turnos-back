using System.Reflection;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using MYV.Api.BackgroundJobs;
using MYV.Api.Infrastructure;
using MYV.Entities.Users;
using MYV.Repository;
using MYV.Repository.Seed;
using MYV.Services;
using MYV.Services.Auth;
using MYV.Services.Common;

var builder = WebApplication.CreateBuilder(args);

// La clave JWT es obligatoria desde el arranque (fail fast tras builder.Build()).

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

builder.Services.AddRepository(builder.Configuration);
builder.Services.AddServices(builder.Configuration);

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(JwtTokenGenerator.GetKeyBytes(builder.Configuration)),
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = "sub",
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("StaffOnly", p => p.RequireRole(Roles.Admin, Roles.Reception));
    options.AddPolicy("PatientOnly", p => p.RequireRole(Roles.Patient));
});

builder.Services.AddHostedService<PendingExpirationWorker>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "MYV - Portal de Reservas",
        Version = "v1",
        Description = "API de gestión de turnos de la clínica MYV. " +
                      "Los horarios se guardan en UTC; la agenda se define en hora local de la clínica. " +
                      "Las solicitudes Pending no bloquean la agenda y vencen cuando su horario pasa sin revisión.",
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT obtenido en /api/auth/login. Ejemplo: Bearer {token}",
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        { new OpenApiSecuritySchemeReference("Bearer", document), new List<string>() }
    });
    foreach (var xml in new[] { "MYV.Api.xml", "MYV.Services.xml" })
    {
        var path = Path.Combine(AppContext.BaseDirectory, xml);
        if (File.Exists(path))
            options.IncludeXmlComments(path);
    }
});

var app = builder.Build();

// Fail fast: sin Jwt:Key válida la app no arranca.
_ = JwtTokenGenerator.GetKeyBytes(app.Configuration);

// Roles en cualquier entorno (idempotente); seed de datos solo en Development.
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Seed");
    await RoleSeeder.SeedAsync(roleManager, logger);

    if (app.Environment.IsDevelopment())
    {
        var seeder = ActivatorUtilities.CreateInstance<DevelopmentSeeder>(scope.ServiceProvider);
        await seeder.SeedAsync();
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;
