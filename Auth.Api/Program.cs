using System.Text;
using Auth.Api.Data;
using Auth.Api.Models;
using Auth.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

// ── JWT ──
var jwt = cfg.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
    throw new InvalidOperationException("Configure Jwt:Key (mínimo 32 caracteres) en User Secrets.");
builder.Services.Configure<JwtOptions>(cfg.GetSection("Jwt"));
builder.Services.AddSingleton<TokenService>();

// ── EF Core + Identity ──
builder.Services.AddControllers();
builder.Services.AddDbContext<AuthDbContext>(o => o.UseSqlServer(cfg.GetConnectionString("AuthDb")));

builder.Services
    .AddIdentityCore<ApplicationUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Password.RequireDigit = true;
        o.Password.RequireLowercase = true;
        o.Password.RequireUppercase = true;
        o.Password.RequireNonAlphanumeric = true;
        o.Lockout.AllowedForNewUsers = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AuthDbContext>()
    .AddDefaultTokenProviders();

// Los tokens de recuperación vencen a los 30 minutos.
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromMinutes(30));

// ── Autenticación JWT ──
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = "role",
            NameClaimType = "name"
        };
    });
builder.Services.AddAuthorization();

// ── IHttpClientFactory: BaseAddress y Timeout explícitos ──
builder.Services.AddHttpClient<UsuariosClient>(c =>
{
    c.BaseAddress = new Uri(Req("Services:Usuarios:BaseUrl"));
    c.Timeout = TimeSpan.FromSeconds(cfg.GetValue("Services:Usuarios:TimeoutSeconds", 5));
    c.DefaultRequestHeaders.Add("X-Service-Key", Req("Services:Usuarios:ApiKey"));
});
builder.Services.AddHttpClient<NotificacionesClient>(c =>
{
    c.BaseAddress = new Uri(Req("Services:Notificaciones:BaseUrl"));
    c.Timeout = TimeSpan.FromSeconds(cfg.GetValue("Services:Notificaciones:TimeoutSeconds", 5));
    c.DefaultRequestHeaders.Add("X-Service-Key", Req("Services:Notificaciones:ApiKey"));
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<AuthDbContext>().Database.MigrateAsync();
}
await DbSeeder.SeedAsync(app.Services);

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();      // index.html y reset.html (interfaz mínima)
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

string Req(string key) => cfg[key] ?? throw new InvalidOperationException($"Falta la configuración '{key}' (User Secrets o appsettings).");
