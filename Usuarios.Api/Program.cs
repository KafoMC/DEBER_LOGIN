using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Usuarios.Api.Swagger;
using Usuarios.Api.Data;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

var jwtKey = cfg["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
    throw new InvalidOperationException("Configure Jwt:Key (mínimo 32 caracteres) en User Secrets. Debe ser la misma que usa Auth.Api.");

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddCors(options => options.AddPolicy("SwaggerCentral", policy =>
    policy.WithOrigins("https://localhost:7001").AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Sistema distribuido de autenticacion - Usuarios.Api",
        Version = "v1",
        Description = "Consulta y actualizacion de perfiles, con autorizacion por propietario o administrador."
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Pega el JWT que devuelve Auth.Api."
    });
    options.AddSecurityDefinition("ServiceKey", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Name = "X-Service-Key",
        Description = "Clave interna usada por Auth.Api."
    });
    options.OperationFilter<SwaggerSecurityOperationFilter>();
});
builder.Services.AddDbContext<UsuariosDbContext>(o => o.UseSqlServer(cfg.GetConnectionString("UsuariosDb")));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;   // conserva "sub", "role", "email"
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = cfg["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = cfg["Jwt:Audience"],
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = "role",
            NameClaimType = "name"
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<UsuariosDbContext>().Database.Migrate();
}

app.UseHttpsRedirection();
app.UseCors("SwaggerCentral");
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
    options.DocumentTitle = "Perfiles - Sistema distribuido";
    options.EnableFilter();
    options.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.None);
    options.DefaultModelsExpandDepth(0);
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Perfiles");
    options.DisplayRequestDuration();
});
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/", () => Results.Redirect("/swagger/index.html"));
app.MapControllers();
app.Run();
