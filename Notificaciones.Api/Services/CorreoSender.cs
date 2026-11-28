using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Notificaciones.Api.Services;

public class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromEmail { get; set; } = "";
    public string FromName { get; set; } = "Sistema";
}

public interface ICorreoSender
{
    Task EnviarAsync(string destinatario, string asunto, string html, CancellationToken ct);
}

public class SmtpCorreoSender(IOptions<SmtpOptions> options) : ICorreoSender
{
    private readonly SmtpOptions _o = options.Value;

    public async Task EnviarAsync(string destinatario, string asunto, string html, CancellationToken ct)
    {
        var msg = new MimeMessage();
        msg.From.Add(new MailboxAddress(_o.FromName, _o.FromEmail));
        msg.To.Add(MailboxAddress.Parse(destinatario));
        msg.Subject = asunto;
        msg.Body = new BodyBuilder { HtmlBody = html }.ToMessageBody();

        using var smtp = new SmtpClient();
        await smtp.ConnectAsync(_o.Host, _o.Port, SecureSocketOptions.StartTls, ct);
        await smtp.AuthenticateAsync(_o.User, _o.Password, ct);
        await smtp.SendAsync(msg, ct);
        await smtp.DisconnectAsync(true, ct);
    }
}
