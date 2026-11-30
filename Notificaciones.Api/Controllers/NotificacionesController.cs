using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Notificaciones.Api.Data;
using Notificaciones.Api.Dtos;
using Notificaciones.Api.Models;
using Notificaciones.Api.Security;
using Notificaciones.Api.Services;

namespace Notificaciones.Api.Controllers;

[ApiController]
[Route("api/notificaciones")]
[Notificaciones.Api.Security.ServiceKeyAttribute]   // solo servicios autorizados (Auth.Api), nunca el público
public class NotificacionesController(
    NotificacionesDbContext db,
    ICorreoSender sender,
    ILogger<NotificacionesController> log) : ControllerBase
{
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(503)]
    [HttpPost("correo")]
    public async Task<IActionResult> Enviar(EnviarCorreoRequest req, CancellationToken ct)
    {
        var envio = new EnvioCorreo
        {
            Destinatario = req.Destinatario,
            Asunto = req.Asunto,
            Tipo = req.Tipo,
            UsuarioId = req.UsuarioId
        };

        try
        {
            await sender.EnviarAsync(req.Destinatario, req.Asunto, req.CuerpoHtml, ct);
            envio.Estado = "Enviado";
        }
        catch (Exception ex)
        {
            envio.Estado = "Fallido";
            envio.Error = ex.GetType().Name;
            // No se registra el cuerpo (puede traer enlaces con tokens).
            log.LogError(ex, "Fallo el envío de correo tipo {Tipo}", req.Tipo);
        }

        db.EnviosCorreo.Add(envio);
        await db.SaveChangesAsync(ct);

        if (envio.Estado == "Fallido")
            return StatusCode(503, new { mensaje = "No se pudo enviar el correo." });

        return Ok(new { envio.Id, envio.Estado });
    }

    /// <summary>Evidencia del registro de envíos (sin cuerpos ni tokens).</summary>
    [ProducesResponseType(200)]
    [ProducesResponseType(401)]
    [HttpGet("envios")]
    public async Task<IActionResult> Listar(CancellationToken ct) =>
        Ok(await db.EnviosCorreo.AsNoTracking().OrderByDescending(e => e.Id).Take(100).ToListAsync(ct));
}
