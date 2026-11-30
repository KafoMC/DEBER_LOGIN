using System.Net;
using System.Net.Mail;
using System.Text;

namespace Auth.Api.Services;

/// <summary>
/// Envía correos directamente desde Auth.Api por SMTP. No llama a Notificaciones.Api
/// y no persiste mensajes ni resultados en una base de datos.
/// </summary>
public sealed class SmtpEmailSender(IConfiguration configuration, ILogger<SmtpEmailSender> logger)
{
    public async Task<bool> EnviarAsync(string destinatario, string asunto, string cuerpoHtml, CancellationToken ct)
    {
        var host = configuration["Smtp:Host"];
        var usuario = configuration["Smtp:User"];
        var password = configuration["Smtp:Password"];
        var remitente = configuration["Smtp:FromEmail"];
        var puerto = configuration.GetValue("Smtp:Port", 587);
        var ssl = configuration.GetValue("Smtp:EnableSsl", true);

        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(usuario) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(remitente))
        {
            logger.LogWarning("Falta la configuración SMTP en los secretos locales de Auth.Api.");
            return false;
        }

        try
        {
            using var mensaje = new MailMessage
            {
                From = new MailAddress(remitente),
                Subject = asunto,
                SubjectEncoding = Encoding.UTF8,
                Body = cuerpoHtml,
                BodyEncoding = Encoding.UTF8,
                IsBodyHtml = true
            };
            mensaje.To.Add(new MailAddress(destinatario));

            using var cliente = new SmtpClient(host, puerto)
            {
                EnableSsl = ssl,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(usuario, password)
            };

            await cliente.SendMailAsync(mensaje, ct);
            return true;
        }
        catch (Exception ex)
        {
            // No incluir destinatario, contenido del correo ni token en los logs.
            logger.LogWarning(ex, "Falló el envío SMTP directo desde Auth.Api.");
            return false;
        }
    }
}
