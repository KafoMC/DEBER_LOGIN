using System.ComponentModel.DataAnnotations;
using Usuarios.Api.Models;

namespace Usuarios.Api.Dtos;

public class CrearPerfilRequest
{
    [Required, StringLength(450)] public string UsuarioId { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 2)] public string Nombre { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Correo { get; set; } = "";
}

/// <summary>Solo los datos que el propio usuario puede editar (el correo lo gobierna Auth.Api).</summary>
public class ActualizarPerfilRequest
{
    [Required, StringLength(100, MinimumLength = 2)] public string Nombre { get; set; } = "";
    [Phone, StringLength(20)] public string? Telefono { get; set; }
    [StringLength(200)] public string? Direccion { get; set; }
    [StringLength(80)] public string? Ciudad { get; set; }
}

public class PerfilResponse
{
    public Guid Id { get; set; }
    public string UsuarioId { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Correo { get; set; } = "";
    public string? Telefono { get; set; }
    public string? Direccion { get; set; }
    public string? Ciudad { get; set; }
    public DateTime FechaCreacionUtc { get; set; }
    public DateTime? FechaActualizacionUtc { get; set; }

    public static PerfilResponse De(Perfil p) => new()
    {
        Id = p.Id, UsuarioId = p.UsuarioId, Nombre = p.Nombre, Correo = p.Correo,
        Telefono = p.Telefono, Direccion = p.Direccion, Ciudad = p.Ciudad,
        FechaCreacionUtc = p.FechaCreacionUtc, FechaActualizacionUtc = p.FechaActualizacionUtc
    };
}
