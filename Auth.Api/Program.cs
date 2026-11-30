using System.Text;
using Auth.Api.Data;
using Auth.Api.Models;
using Auth.Api.Services;
using Auth.Api.Swagger;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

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
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Sistema distribuido de autenticacion - Auth.Api",
        Version = "v1",
        Description = "Demostracion rapida: 1) registra un usuario. 2) inicia sesion. 3) pulsa Authorize y pega accessToken. 4) selecciona Perfiles y consulta GET /api/perfiles/me. La autorizacion se conserva al cambiar de API. Admin requiere rol Administrador. Notificaciones internas requieren X-Service-Key."
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Pega el accessToken del login. Swagger agrega Bearer automaticamente y conserva la autorizacion al cambiar de API."
    });
    options.AddSecurityDefinition("ServiceKey", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Name = "X-Service-Key",
        Description = "Clave de servicio configurada localmente en User Secrets."
    });
    options.OperationFilter<SwaggerSecurityOperationFilter>();
});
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
app.UseSwagger(options =>
{
    options.PreSerializeFilters.Add((document, request) =>
    {
        document.Servers =
        [
            new OpenApiServer { Url = $"{request.Scheme}://{request.Host.Value}" }
        ];
    });
});
app.UseSwaggerUI(options =>
{
    options.RoutePrefix = "swagger";
    options.DocumentTitle = "Sistema distribuido de autenticacion";
    options.EnableFilter();
    options.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.None);
    options.DefaultModelsExpandDepth(0);
    options.DisplayRequestDuration();
    options.EnablePersistAuthorization();
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "01 - Auth y Admin");
    options.SwaggerEndpoint("https://localhost:7002/swagger/v1/swagger.json", "02 - Perfiles");
    options.SwaggerEndpoint("https://localhost:7003/swagger/v1/swagger.json", "03 - Notificaciones internas");
});
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/", () => Results.Redirect("/swagger/index.html"));
app.MapControllers();
app.Run();

string Req(string key) => cfg[key] ?? throw new InvalidOperationException($"Falta la configuración '{key}' (User Secrets o appsettings).");
