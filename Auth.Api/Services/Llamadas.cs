namespace Auth.Api.Services;

public enum FalloServicio { Ninguno, Timeout, NoDisponible, Rechazado }

public record ResultadoServicio(bool Exito, FalloServicio Fallo = FalloServicio.Ninguno, int? Status = null);

/// <summary>
/// Ejecuta una llamada HTTP y clasifica el resultado:
///  - Timeout del HttpClient  -> TaskCanceledException con InnerException TimeoutException
///  - Servicio caído          -> HttpRequestException (conexión rechazada, DNS, etc.)
///  - Respuesta HTTP != 2xx   -> Rechazado (el otro servicio respondió con error)
/// </summary>
public static class Llamadas
{
    public static async Task<ResultadoServicio> EjecutarAsync(
        Func<Task<HttpResponseMessage>> llamada, ILogger log, string operacion)
    {
        try
        {
            using var r = await llamada();
            if (r.IsSuccessStatusCode)
                return new ResultadoServicio(true, FalloServicio.Ninguno, (int)r.StatusCode);

            log.LogWarning("{Operacion}: el servicio respondió HTTP {Status}", operacion, (int)r.StatusCode);
            return new ResultadoServicio(false, FalloServicio.Rechazado, (int)r.StatusCode);
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            log.LogWarning("{Operacion}: TIMEOUT del HttpClient (sin respuesta a tiempo)", operacion);
            return new ResultadoServicio(false, FalloServicio.Timeout);
        }
        catch (HttpRequestException ex)
        {
            log.LogWarning("{Operacion}: servicio no disponible ({Tipo})", operacion, ex.GetType().Name);
            return new ResultadoServicio(false, FalloServicio.NoDisponible);
        }
    }
}
