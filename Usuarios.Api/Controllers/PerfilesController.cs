using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Usuarios.Api.Data;
using Usuarios.Api.Dtos;

namespace Usuarios.Api.Controllers;

[ApiController]
[Route("api/perfiles")]
[Authorize]   // JWT emitido por Auth.Api (firma, emisor, audiencia y expiración validados)
public class PerfilesController(UsuariosDbContext db) : ControllerBase
{
    private string? UsuarioActual => User.FindFirst("sub")?.Value;

    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var p = await db.Perfiles.AsNoTracking().FirstOrDefaultAsync(x => x.UsuarioId == UsuarioActual, ct);
        return p is null ? NotFound() : Ok(PerfilResponse.De(p));
    }

    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [HttpPut("me")]
    public async Task<IActionResult> ActualizarMiPerfil(ActualizarPerfilRequest req, CancellationToken ct)
    {
        var p = await db.Perfiles.FirstOrDefaultAsync(x => x.UsuarioId == UsuarioActual, ct);
        if (p is null) return NotFound();

        p.Nombre = req.Nombre.Trim();
        p.Telefono = req.Telefono?.Trim();
        p.Direccion = req.Direccion?.Trim();
        p.Ciudad = req.Ciudad?.Trim();
        p.FechaActualizacionUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Ok(PerfilResponse.De(p));
    }

    /// <summary>Solo el propietario o un Administrador (lectura).</summary>
    [ProducesResponseType(200)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [HttpGet("{usuarioId}")]
    public async Task<IActionResult> PorUsuario(string usuarioId, CancellationToken ct)
    {
        if (usuarioId != UsuarioActual && !User.IsInRole("Administrador"))
            return Forbid();   // 403

        var p = await db.Perfiles.AsNoTracking().FirstOrDefaultAsync(x => x.UsuarioId == usuarioId, ct);
        return p is null ? NotFound() : Ok(PerfilResponse.De(p));
    }

    [ProducesResponseType(200)]
    [HttpGet]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Listar(CancellationToken ct) =>
        Ok((await db.Perfiles.AsNoTracking().OrderBy(x => x.Nombre).Take(500).ToListAsync(ct))
            .Select(PerfilResponse.De));
}
