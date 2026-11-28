namespace Auth.Api.Services;

/// <summary>Cliente tipado hacia Notificaciones.Api. Nunca registra el cuerpo del mensaje.</summary>
public class NotificacionesClient(HttpClient http, ILogger<NotificacionesClient> log)
{
    public Task<ResultadoServicio> EnviarCorreoAsync(
        string destinatario, string asunto, string cuerpoHtml, string tipo, string? usuarioId, CancellationToken ct) =>
        Llamadas.EjecutarAsync(
            () => http.PostAsJsonAsync("api/notificaciones/correo",
                new { destinatario, asunto, cuerpoHtml, tipo, usuarioId }, ct),
            log, $"Notificaciones.Enviar[{tipo}]");
}
