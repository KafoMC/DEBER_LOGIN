namespace Notificaciones.Api.Models;

/// <summary>Registro de un envío. NUNCA guarda el cuerpo del mensaje (puede contener enlaces con tokens).</summary>
public class EnvioCorreo
{
    public int Id { get; set; }
    public string Destinatario { get; set; } = "";
    public string Asunto { get; set; } = "";
    public string Tipo { get; set; } = "";
    public string? UsuarioId { get; set; }       // identificador compartido, sin FK
    public string Estado { get; set; } = "";     // Enviado | Fallido
    public string? Error { get; set; }           // solo el tipo de excepción
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
}
