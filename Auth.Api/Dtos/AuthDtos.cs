using System.ComponentModel.DataAnnotations;

namespace Auth.Api.Dtos;

public class RegistroRequest
{
    [Required, StringLength(100, MinimumLength = 2)] public string Nombre { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required, StringLength(100)] public string Password { get; set; } = "";
    [Required, Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmarPassword { get; set; } = "";
}

public class LoginRequest
{
    [Required] public string Email { get; set; } = "";
    [Required] public string Password { get; set; } = "";
}

public class GoogleLoginRequest
{
    [Required] public string IdToken { get; set; } = "";
}

public class ForgotPasswordRequest
{
    [Required, EmailAddress] public string Email { get; set; } = "";
}

public class ResetPasswordRequest
{
    [Required] public string UserId { get; set; } = "";
    [Required] public string Token { get; set; } = "";
    [Required, StringLength(100)] public string NuevaPassword { get; set; } = "";
    [Required, Compare(nameof(NuevaPassword), ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmarPassword { get; set; } = "";
}

public class ChangePasswordRequest
{
    [Required] public string PasswordActual { get; set; } = "";
    [Required, StringLength(100)] public string NuevaPassword { get; set; } = "";
    [Required, Compare(nameof(NuevaPassword), ErrorMessage = "Las contraseñas no coinciden.")]
    public string ConfirmarPassword { get; set; } = "";
}

public class TokenResponse
{
    public string AccessToken { get; set; } = "";
    public string TokenType { get; set; } = "Bearer";
    public DateTime ExpiraUtc { get; set; }
    public List<string> Roles { get; set; } = [];
}

public class UsuarioAdminDto
{
    public string Id { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Email { get; set; } = "";
    public bool Habilitada { get; set; }
    public DateTimeOffset? BloqueadoHastaUtc { get; set; }
    public List<string> Roles { get; set; } = [];
}

public class CambiarRolRequest
{
    [Required] public string Rol { get; set; } = "";
}

public class CambiarEstadoRequest
{
    public bool Habilitada { get; set; }
}
