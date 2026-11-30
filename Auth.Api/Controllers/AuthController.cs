using System.Text;
using Auth.Api.Dtos;
using Auth.Api.Models;
using Auth.Api.Services;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Auth.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    UserManager<ApplicationUser> users,
    TokenService tokens,
    UsuariosClient usuarios,
    NotificacionesClient notificaciones,
    IConfiguration config,
    ILogger<AuthController> log) : ControllerBase
{
    private static object Msg(string m) => new { mensaje = m };

    // ───────────── 1. REGISTRO ─────────────
    [ProducesResponseType(201)]
    [ProducesResponseType(400)]
    [ProducesResponseType(409)]
    [ProducesResponseType(500)]
    [ProducesResponseType(503)]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegistroRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim();
        if (await users.FindByEmailAsync(email) is not null)
            return Conflict(Msg("El correo ya está registrado."));

        // La cuenta nace PENDIENTE (Habilitada = false) hasta que exista el perfil.
        var user = new ApplicationUser { UserName = email, Email = email, Nombre = req.Nombre.Trim(), Habilitada = false };

        var crear = await users.CreateAsync(user, req.Password);   // PasswordHasher (PBKDF2) + política de contraseñas
        if (!crear.Succeeded)
            return BadRequest(new { errores = crear.Errors.Select(e => e.Description) });

        var rol = await users.AddToRoleAsync(user, RolesApp.Cliente);
        if (!rol.Succeeded)
        {
            await users.DeleteAsync(user);
            return StatusCode(500, Msg("No se pudo completar el registro."));
        }

        var error = await CompletarAltaAsync(user, ct);
        if (error is not null) return error;

        return StatusCode(201, new { user.Id, user.Email, mensaje = "Registro exitoso." });
    }

    // ───────────── 2. LOGIN LOCAL ─────────────
    [ProducesResponseType(200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest req)
    {
        IActionResult generico() => Unauthorized(Msg("Credenciales inválidas."));

        var user = await users.FindByEmailAsync(req.Email.Trim());
        if (user is null) return generico();

        if (await users.IsLockedOutAsync(user))
        {
            log.LogWarning("Intento de login sobre cuenta bloqueada {UserId}", user.Id);
            return generico();
        }

        if (!await users.CheckPasswordAsync(user, req.Password))
        {
            await users.AccessFailedAsync(user);   // cuenta intentos; bloquea al 5.º fallo
            return generico();
        }

        await users.ResetAccessFailedCountAsync(user);

        if (!user.Habilitada)
            return StatusCode(403, Msg("Cuenta deshabilitada o pendiente de activación."));

        return Ok(await EmitirAsync(user));
    }

    // ───────────── 3. LOGIN CON GOOGLE (OpenID Connect) ─────────────
    [ProducesResponseType(200)]
    [HttpGet("google/config")]
    public IActionResult GoogleConfig() => Ok(new { clientId = config["Google:ClientId"] });

    [ProducesResponseType(200)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(409)]
    [ProducesResponseType(500)]
    [ProducesResponseType(503)]
    [HttpPost("google")]
    public async Task<IActionResult> Google(GoogleLoginRequest req, CancellationToken ct)
    {
        var clientId = config["Google:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId))
            return StatusCode(500, Msg("Google no está configurado."));

        GoogleJsonWebSignature.Payload payload;
        try
        {
            // Valida firma (certificados de Google), issuer, audience y expiración.
            payload = await GoogleJsonWebSignature.ValidateAsync(req.IdToken,
                new GoogleJsonWebSignature.ValidationSettings { Audience = [clientId] });
        }
        catch (InvalidJwtException)
        {
            return Unauthorized(Msg("Token de Google inválido."));   // no se emite JWT local
        }

        if (!payload.EmailVerified)
            return Unauthorized(Msg("El correo de Google no está verificado."));

        // Se relaciona por el identificador estable del proveedor (sub), no por el correo.
        var user = await users.FindByLoginAsync("Google", payload.Subject);
        if (user is null)
        {
            // Sin vinculación automática de cuentas locales preexistentes.
            if (await users.FindByEmailAsync(payload.Email) is not null)
                return Conflict(Msg("Ya existe una cuenta local con ese correo. La vinculación requiere un procedimiento seguro (solicítela a un administrador)."));

            user = new ApplicationUser
            {
                UserName = payload.Email, Email = payload.Email, EmailConfirmed = true,
                Nombre = string.IsNullOrWhiteSpace(payload.Name) ? payload.Email : payload.Name,
                Habilitada = false
            };

            var crear = await users.CreateAsync(user);   // sin contraseña local
            if (!crear.Succeeded) return StatusCode(500, Msg("No se pudo crear la cuenta."));

            // Siempre rol Cliente: ningún dato de Google otorga privilegios.
            var rol = await users.AddToRoleAsync(user, RolesApp.Cliente);
            var vinculo = await users.AddLoginAsync(user, new UserLoginInfo("Google", payload.Subject, "Google"));
            if (!rol.Succeeded || !vinculo.Succeeded)
            {
                await users.DeleteAsync(user);
                return StatusCode(500, Msg("No se pudo completar el alta."));
            }

            var error = await CompletarAltaAsync(user, ct);
            if (error is not null) return error;
        }

        if (!user.Habilitada)
            return StatusCode(403, Msg("Cuenta deshabilitada o pendiente de activación."));

        return Ok(await EmitirAsync(user));   // JWT propio; el ID token de Google no se reutiliza
    }

    // ───────────── 4. RECUPERACIÓN DE CONTRASEÑA ─────────────
    [ProducesResponseType(200)]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest req, CancellationToken ct)
    {
        // Respuesta idéntica exista o no el correo, y falle o no el envío.
        var generica = Ok(Msg("Si el correo está registrado, recibirá instrucciones para restablecer su contraseña."));

        var user = await users.FindByEmailAsync(req.Email.Trim());
        if (user is null || !user.Habilitada || !await users.HasPasswordAsync(user))
            return generica;

        var token = await users.GeneratePasswordResetTokenAsync(user);   // temporal (30 min) y de un solo uso
        var tokenUrl = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var baseUrl = config["Auth:PublicBaseUrl"]!.TrimEnd('/');
        var enlace = $"{baseUrl}/?uid={Uri.EscapeDataString(user.Id)}&token={tokenUrl}";

        var r = await notificaciones.EnviarCorreoAsync(
            user.Email!, "Restablecer contraseña", Plantillas.Recuperacion(user.Nombre, enlace),
            "RecuperacionPassword", user.Id, ct);

        if (!r.Exito)   // NUNCA se registra el enlace/token
            log.LogWarning("No se pudo enviar el correo de recuperación (usuario {UserId}, fallo {Fallo}). Puede reintentar.",
                user.Id, r.Fallo);

        return generica;
    }

    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest req)
    {
        IActionResult invalido() => BadRequest(Msg("El enlace es inválido o ya venció."));

        var user = await users.FindByIdAsync(req.UserId);
        if (user is null) return invalido();

        string token;
        try { token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(req.Token)); }
        catch (FormatException) { return invalido(); }

        var r = await users.ResetPasswordAsync(user, token, req.NuevaPassword);
        if (!r.Succeeded)
        {
            // Vencido, alterado o reutilizado (el sello de seguridad cambia tras usarlo).
            if (r.Errors.Any(e => e.Code == "InvalidToken")) return invalido();
            return BadRequest(new { errores = r.Errors.Select(e => e.Description) });
        }

        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        return Ok(Msg("Contraseña actualizada. Ya puede iniciar sesión."));
    }

    // ───────────── CAMBIO DE CONTRASEÑA (autenticado) ─────────────
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest req)
    {
        var id = User.FindFirst("sub")?.Value;
        var user = id is null ? null : await users.FindByIdAsync(id);
        if (user is null) return Unauthorized();

        var r = await users.ChangePasswordAsync(user, req.PasswordActual, req.NuevaPassword);
        if (!r.Succeeded)   // contraseña actual incorrecta -> el hash no cambia
            return BadRequest(new { errores = r.Errors.Select(e => e.Description) });

        return Ok(Msg("Contraseña modificada."));
    }

    [ProducesResponseType(200)]
    [ProducesResponseType(401)]
    [HttpGet("me")]
    [Authorize]
    public IActionResult Me() => Ok(new
    {
        id = User.FindFirst("sub")?.Value,
        email = User.FindFirst("email")?.Value,
        roles = User.FindAll("role").Select(c => c.Value)
    });

    // ───────────── Helpers ─────────────

    private async Task<TokenResponse> EmitirAsync(ApplicationUser user) =>
        tokens.Crear(user, await users.GetRolesAsync(user));

    /// <summary>
    /// Crea el perfil en Usuarios.Api y activa la cuenta. Si el perfil falla, COMPENSA eliminando la cuenta
    /// pendiente (y por seguridad queda deshabilitada aunque la eliminación fallara).
    /// Devuelve null si todo salió bien.
    /// </summary>
    private async Task<IActionResult?> CompletarAltaAsync(ApplicationUser user, CancellationToken ct)
    {
        var perfil = await usuarios.CrearPerfilAsync(user.Id, user.Nombre, user.Email!, ct);
        if (!perfil.Exito)
        {
            await users.DeleteAsync(user);   // compensación
            return ErrorServicio(perfil, "El servicio de perfiles");
        }

        user.Habilitada = true;
        var upd = await users.UpdateAsync(user);
        if (!upd.Succeeded)
        {
            await usuarios.EliminarPerfilAsync(user.Id, ct);   // compensación inversa
            await users.DeleteAsync(user);
            return StatusCode(500, Msg("No se pudo activar la cuenta."));
        }

        // Bienvenida: si falla, el alta sigue siendo válida; solo se registra el fallo.
        var mail = await notificaciones.EnviarCorreoAsync(
            user.Email!, "Bienvenido al Sistema Comercial", Plantillas.Bienvenida(user.Nombre),
            "Bienvenida", user.Id, ct);
        if (!mail.Exito)
            log.LogWarning("No se pudo enviar el correo de bienvenida (usuario {UserId}, fallo {Fallo})", user.Id, mail.Fallo);

        return null;
    }

    private IActionResult ErrorServicio(ResultadoServicio r, string quien) => r.Fallo switch
    {
        FalloServicio.Timeout => StatusCode(503, Msg($"{quien} no respondió a tiempo. No se completó la operación; intente nuevamente.")),
        FalloServicio.NoDisponible => StatusCode(503, Msg($"{quien} no está disponible. No se completó la operación; intente más tarde.")),
        _ => StatusCode(500, Msg("Error interno al completar la operación."))
    };
}
