using Auth.Api.Dtos;
using Auth.Api.Models;
using Auth.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = RolesApp.Administrador)]   // Cliente => 403, sin token => 401
public class AdminController(UserManager<ApplicationUser> users, UsuariosClient usuarios) : ControllerBase
{
    private static object Msg(string m) => new { mensaje = m };

    [ProducesResponseType(200)]
    [HttpGet("usuarios")]
    public async Task<IActionResult> Listar()
    {
        var lista = await users.Users.AsNoTracking().OrderBy(u => u.Email).Take(500).ToListAsync();
        var resultado = new List<UsuarioAdminDto>();
        foreach (var u in lista)
        {
            resultado.Add(new UsuarioAdminDto
            {
                Id = u.Id, Nombre = u.Nombre, Email = u.Email ?? "",
                Habilitada = u.Habilitada, BloqueadoHastaUtc = u.LockoutEnd,
                Roles = (await users.GetRolesAsync(u)).ToList()
            });
        }
        return Ok(resultado);
    }

    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    [ProducesResponseType(500)]
    [HttpPut("usuarios/{id}/rol")]
    public async Task<IActionResult> CambiarRol(string id, CambiarRolRequest req)
    {
        if (req.Rol != RolesApp.Cliente && req.Rol != RolesApp.Administrador)
            return BadRequest(Msg("Rol inválido. Use Cliente o Administrador."));

        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();

        var actuales = await users.GetRolesAsync(user);

        if (actuales.Contains(RolesApp.Administrador) && req.Rol != RolesApp.Administrador
            && await EsUltimoAdminActivoAsync(user))
            return Conflict(Msg("No se puede quitar el rol al último Administrador activo."));

        if (!(actuales.Count == 1 && actuales[0] == req.Rol))
        {
            await users.RemoveFromRolesAsync(user, actuales);
            await users.AddToRoleAsync(user, req.Rol);
            await users.UpdateSecurityStampAsync(user);
        }
        return Ok(Msg($"Rol actualizado a {req.Rol}."));
    }

    [ProducesResponseType(200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    [HttpPut("usuarios/{id}/estado")]
    public async Task<IActionResult> CambiarEstado(string id, CambiarEstadoRequest req)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();

        if (!req.Habilitada && await users.IsInRoleAsync(user, RolesApp.Administrador)
            && await EsUltimoAdminActivoAsync(user))
            return Conflict(Msg("No se puede deshabilitar al último Administrador activo."));

        user.Habilitada = req.Habilitada;
        await users.UpdateAsync(user);
        return Ok(Msg(req.Habilitada ? "Cuenta habilitada." : "Cuenta deshabilitada."));
    }

    /// <summary>Prueba 14: Usuarios.Api demora más que el Timeout del HttpClient (5 s por defecto).</summary>
    [ProducesResponseType(200)]
    [ProducesResponseType(500)]
    [ProducesResponseType(503)]
    [HttpGet("diagnostico/timeout")]
    public async Task<IActionResult> DiagnosticoTimeout([FromQuery] int segundos = 10, CancellationToken ct = default)
    {
        var r = await usuarios.DiagnosticoRetrasoAsync(segundos, ct);
        return r.Fallo switch
        {
            FalloServicio.Timeout => StatusCode(503, Msg(
                "Timeout del HttpClient: TaskCanceledException (InnerException: TimeoutException). " +
                "No es un 504 de gateway; Auth.Api responde 503 propio.")),
            FalloServicio.NoDisponible => StatusCode(503, Msg("Usuarios.Api no disponible (HttpRequestException).")),
            FalloServicio.Rechazado => StatusCode(500, Msg("Usuarios.Api respondió con error.")),
            _ => Ok(Msg("Usuarios.Api respondió dentro del timeout."))
        };
    }

    private async Task<bool> EsUltimoAdminActivoAsync(ApplicationUser user)
    {
        var activos = (await users.GetUsersInRoleAsync(RolesApp.Administrador)).Where(a => a.Habilitada).ToList();
        return activos.Count == 1 && activos[0].Id == user.Id;
    }
}
