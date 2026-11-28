using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Models;

namespace Notificaciones.Api.Data;

public class NotificacionesDbContext(DbContextOptions<NotificacionesDbContext> options) : DbContext(options)
{
    public DbSet<EnvioCorreo> EnviosCorreo => Set<EnvioCorreo>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<EnvioCorreo>(e =>
        {
            e.Property(x => x.Destinatario).HasMaxLength(256).IsRequired();
            e.Property(x => x.Asunto).HasMaxLength(200).IsRequired();
            e.Property(x => x.Tipo).HasMaxLength(50).IsRequired();
            e.Property(x => x.UsuarioId).HasMaxLength(450);
            e.Property(x => x.Estado).HasMaxLength(20).IsRequired();
            e.Property(x => x.Error).HasMaxLength(200);
        });
    }
}
