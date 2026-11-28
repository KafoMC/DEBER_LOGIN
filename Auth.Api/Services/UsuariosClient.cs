namespace Auth.Api.Services;

/// <summary>Cliente tipado hacia Usuarios.Api (configurado con IHttpClientFactory en Program.cs).</summary>
public class UsuariosClient(HttpClient http, ILogger<UsuariosClient> log)
{
    public Task<ResultadoServicio> CrearPerfilAsync(string usuarioId, string nombre, string correo, CancellationToken ct) =>
        Llamadas.EjecutarAsync(
            () => http.PostAsJsonAsync("api/internal/perfiles", new { usuarioId, nombre, correo }, ct),
            log, "Usuarios.CrearPerfil");

    public Task<ResultadoServicio> EliminarPerfilAsync(string usuarioId, CancellationToken ct) =>
        Llamadas.EjecutarAsync(
            () => http.DeleteAsync($"api/internal/perfiles/{Uri.EscapeDataString(usuarioId)}", ct),
            log, "Usuarios.EliminarPerfil");

    public Task<ResultadoServicio> DiagnosticoRetrasoAsync(int segundos, CancellationToken ct) =>
        Llamadas.EjecutarAsync(
            () => http.GetAsync($"api/internal/diagnostico/retraso?segundos={segundos}", ct),
            log, "Usuarios.DiagnosticoRetraso");
}
