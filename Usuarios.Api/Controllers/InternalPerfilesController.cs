using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Usuarios.Api.Data;
using Usuarios.Api.Dtos;
using Usuarios.Api.Models;
using Usuarios.Api.Security;

namespace Usuarios.Api.Controllers;

/// <summary>Endpoints internos: los consume Auth.Api con clave de servicio.</summary>
[ApiController]
[Route("api/internal/perfiles")]
[Usuarios.Api.Security.ServiceKeyAttribute]
public class InternalPerfilesController(UsuariosDbContext db) : ControllerBase
{
    /// <summary>Idempotente: 201 si lo crea, 200 si ya existía.</summary>
    [ProducesResponseType(200)]
    [ProducesResponseType(201)]
    [ProducesResponseType(400)]
    [HttpPost]
    public async Task<IActionResult> Crear(CrearPerfilRequest req, CancellationToken ct)
    {
        var existente = await db.Perfiles.FirstOrDefaultAsync(p => p.UsuarioId == req.UsuarioId, ct);
        if (existente is not null) return Ok(PerfilResponse.De(existente));

        var perfil = new Perfil
        {
            UsuarioId = req.UsuarioId,
            Nombre = req.Nombre.Trim(),
            Correo = req.Correo.Trim()
        };
        db.Perfiles.Add(perfil);
        await db.SaveChangesAsync(ct);
        return StatusCode(201, PerfilResponse.De(perfil));
    }

    /// <summary>Compensación: Auth.Api lo llama si el alta no pudo completarse.</summary>
    [ProducesResponseType(204)]
    [HttpDelete("{usuarioId}")]
    public async Task<IActionResult> Eliminar(string usuarioId, CancellationToken ct)
    {
        var p = await db.Perfiles.FirstOrDefaultAsync(x => x.UsuarioId == usuarioId, ct);
        if (p is not null)
        {
            db.Perfiles.Remove(p);
            await db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    /// <summary>Solo para la prueba 14: simula latencia superior al Timeout del HttpClient.</summary>
    [ProducesResponseType(200)]
    [HttpGet("/api/internal/diagnostico/retraso")]
    public async Task<IActionResult> Retraso([FromQuery] int segundos, CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(segundos, 0, 30)), ct);
        return Ok(new { mensaje = $"Respondí después de {segundos}s" });
    }
}
