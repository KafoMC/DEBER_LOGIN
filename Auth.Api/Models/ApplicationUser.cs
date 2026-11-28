using Microsoft.AspNetCore.Identity;

namespace Auth.Api.Models;

public class ApplicationUser : IdentityUser
{
    public string Nombre { get; set; } = "";

    /// <summary>false = pendiente de activación o deshabilitada por un administrador.</summary>
    public bool Habilitada { get; set; }

    public DateTime FechaCreacionUtc { get; set; } = DateTime.UtcNow;
}

public static class RolesApp
{
    public const string Cliente = "Cliente";
    public const string Administrador = "Administrador";
}
