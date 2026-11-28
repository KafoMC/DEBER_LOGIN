using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Usuarios.Api.Models;

[Index(nameof(UsuarioId), IsUnique = true)]
public class Perfil
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Id de la identidad en Auth.Api (sin clave foránea entre bases).</summary>
    [Required, MaxLength(450)] public string UsuarioId { get; set; } = "";

    [Required, MaxLength(100)] public string Nombre { get; set; } = "";
    [Required, MaxLength(256)] public string Correo { get; set; } = "";
    [MaxLength(20)] public string? Telefono { get; set; }
    [MaxLength(200)] public string? Direccion { get; set; }
    [MaxLength(80)] public string? Ciudad { get; set; }
    public DateTime FechaCreacionUtc { get; set; } = DateTime.UtcNow;
    public DateTime? FechaActualizacionUtc { get; set; }
}
