using Auth.Api.Models;
using Auth.Api.Services;
using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Data;

/// <summary>Crea roles y el administrador inicial a partir de User Secrets (nunca del repositorio).</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider sp)
    {
        using var scope = sp.CreateScope();
        var s = scope.ServiceProvider;
        var log = s.GetRequiredService<ILoggerFactory>().CreateLogger("Seeder");
        var cfg = s.GetRequiredService<IConfiguration>();
        var roles = s.GetRequiredService<RoleManager<IdentityRole>>();
        var users = s.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var rol in new[] { RolesApp.Cliente, RolesApp.Administrador })
            if (!await roles.RoleExistsAsync(rol))
                await roles.CreateAsync(new IdentityRole(rol));

        var email = cfg["Seed:AdminEmail"];
        var pass = cfg["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(pass))
        {
            log.LogWarning("Sin Seed:AdminEmail / Seed:AdminPassword en User Secrets: no se crea administrador inicial.");
            return;
        }

        var admin = await users.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = email, Email = email, EmailConfirmed = true,
                Nombre = "Administrador", Habilitada = true
            };
            var r = await users.CreateAsync(admin, pass);
            if (!r.Succeeded)
            {
                log.LogError("No se pudo crear el administrador inicial: {Codigos}",
                    string.Join(", ", r.Errors.Select(e => e.Code)));
                return;
            }
            await users.AddToRoleAsync(admin, RolesApp.Administrador);
        }

        // Garantiza su perfil en Usuarios.Api (idempotente). Si Usuarios está caída, se reintenta en el próximo arranque.
        var perfil = await s.GetRequiredService<UsuariosClient>()
            .CrearPerfilAsync(admin.Id, admin.Nombre, email, CancellationToken.None);
        if (!perfil.Exito)
            log.LogWarning("No se pudo asegurar el perfil del administrador ({Fallo}). Inicie Usuarios.Api y reinicie Auth.Api.", perfil.Fallo);
    }
}
