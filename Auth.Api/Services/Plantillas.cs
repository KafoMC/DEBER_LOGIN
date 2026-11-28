using System.Net;

namespace Auth.Api.Services;

public static class Plantillas
{
    public static string Bienvenida(string nombre) =>
        $"<h2>¡Bienvenido, {WebUtility.HtmlEncode(nombre)}!</h2><p>Tu cuenta fue creada correctamente en el Sistema Comercial.</p>";

    public static string Recuperacion(string nombre, string enlace) =>
        $"<h2>Hola, {WebUtility.HtmlEncode(nombre)}</h2>" +
        "<p>Recibimos una solicitud para restablecer tu contraseña.</p>" +
        $"<p><a href=\"{WebUtility.HtmlEncode(enlace)}\">Restablecer contraseña</a></p>" +
        "<p>El enlace es de un solo uso y vence en 30 minutos. Si no fuiste tú, ignora este mensaje.</p>";
}
