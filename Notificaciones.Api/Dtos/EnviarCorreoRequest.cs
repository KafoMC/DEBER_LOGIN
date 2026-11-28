using System.ComponentModel.DataAnnotations;

namespace Notificaciones.Api.Dtos;

public class EnviarCorreoRequest
{
    [Required, EmailAddress, StringLength(256)] public string Destinatario { get; set; } = "";
    [Required, StringLength(200)] public string Asunto { get; set; } = "";
    [Required] public string CuerpoHtml { get; set; } = "";
    [Required, StringLength(50)] public string Tipo { get; set; } = "";
    [StringLength(450)] public string? UsuarioId { get; set; }
}
