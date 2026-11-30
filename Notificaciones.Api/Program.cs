using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Data;
using Notificaciones.Api.Services;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddCors(options => options.AddPolicy("SwaggerCentral", policy =>
    policy.WithOrigins("https://localhost:7001").AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Sistema distribuido de autenticacion - Notificaciones.Api",
        Version = "v1",
        Description = "Servicio interno de correo y consulta de bitacora. Requiere X-Service-Key."
    });
    options.AddSecurityDefinition("ServiceKey", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Name = "X-Service-Key",
        Description = "Clave de servicio configurada localmente en User Secrets."
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("ServiceKey", document)] = []
    });
});
builder.Services.AddDbContext<NotificacionesDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("NotificacionesDb")));
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddScoped<ICorreoSender, SmtpCorreoSender>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<NotificacionesDbContext>().Database.Migrate();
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
    options.DocumentTitle = "Notificaciones - Sistema distribuido";
    options.EnableFilter();
    options.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.None);
    options.DefaultModelsExpandDepth(0);
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Notificaciones internas");
    options.DisplayRequestDuration();
});
app.MapGet("/", () => Results.Redirect("/swagger/index.html"));
app.MapControllers();
app.Run();
