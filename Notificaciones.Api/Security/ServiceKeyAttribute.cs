using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Notificaciones.Api.Security;

/// <summary>Protege endpoints internos: solo servicios que presenten la clave en X-Service-Key.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class ServiceKeyAttribute : Attribute, IAsyncActionFilter
{
    public const string Header = "X-Service-Key";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var expected = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["ServiceAuth:ApiKey"];
        var provided = context.HttpContext.Request.Headers[Header].ToString();

        if (string.IsNullOrEmpty(expected) || string.IsNullOrEmpty(provided) || !Iguales(expected, provided))
        {
            context.Result = new UnauthorizedResult();   // 401
            return;
        }
        await next();
    }

    private static bool Iguales(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(a)),
            SHA256.HashData(Encoding.UTF8.GetBytes(b)));
}
