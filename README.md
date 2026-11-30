# AA01 – Sistema distribuido de autenticación y seguridad

ISTC · Desarrollo de Software · Aplicaciones Distribuidas.
Tres APIs independientes (ASP.NET Core, .NET 10, EF Core, SQL Server) comunicadas por HTTP/JSON con `IHttpClientFactory`.

| API | Puerto | Base de datos | Responsabilidad |
|---|---|---|---|
| Auth.Api | https://localhost:7001 | AuthDB (esquema `identity`) | Identity, roles, login local, Google/OIDC, JWT, recuperación, administración |
| Usuarios.Api | https://localhost:7002 | UsuariosDB | Perfiles (propio / autorizado) |
| Notificaciones.Api | https://localhost:7003 | NotificacionesDB | Envío SMTP real + bitácora de envíos (sin tokens) |

## Arquitectura

```mermaid
flowchart LR
  B[Navegador / Postman] -->|JWT| A[Auth.Api :7001]
  B -->|JWT| U[Usuarios.Api :7002]
  A -->|X-Service-Key · IHttpClientFactory| U
  A -->|X-Service-Key · IHttpClientFactory| N[Notificaciones.Api :7003]
  A --- DA[(AuthDB)]
  U --- DU[(UsuariosDB)]
  N --- DN[(NotificacionesDB)]
  N -->|SMTP| M[Correo real]
  B -->|ID token| G[Google OIDC]
  A -->|valida ID token| G
```

Solo se comparte el `UsuarioId` (Id de Identity) entre bases; no hay FKs ni `DbContext` compartidos.

## Requisitos
- Visual Studio 2026 con las cargas *ASP.NET y desarrollo web* y *Almacenamiento y procesamiento de datos*
- .NET 10 SDK · SQL Server LocalDB (incluido) o SQL Server Express
- Certificado de desarrollo HTTPS: `dotnet dev-certs https --trust`
- Postman

## Puesta en marcha

### 1. Abrir
Abrir `SeguridadDistribuida.slnx`. Restaurar NuGet (automático).

### 2. Secretos (clic derecho en el proyecto → *Administrar secretos de usuario*)
**Nunca** subir estos valores al repositorio. Use claves distintas para cada `ApiKey`.

**Auth.Api**
```json
{
  "Jwt:Key": "<32+ caracteres aleatorios>",
  "Google:ClientId": "<id>.apps.googleusercontent.com",
  "Google:ClientSecret": "<secreto de Google>",
  "Services:Usuarios:ApiKey": "<clave A>",
  "Services:Notificaciones:ApiKey": "<clave B>",
  "Seed:AdminEmail": "<correo del admin inicial>",
  "Seed:AdminPassword": "<contraseña fuerte>"
}
```
**Usuarios.Api**
```json
{ "Jwt:Key": "<la MISMA que Auth.Api>", "ServiceAuth:ApiKey": "<clave A>" }
```
**Notificaciones.Api**
```json
{
  "ServiceAuth:ApiKey": "<clave B>",
  "Smtp:User": "<tu_correo@gmail.com>",
  "Smtp:Password": "<contraseña de aplicación>",
  "Smtp:FromEmail": "<tu_correo@gmail.com>"
}
```
> Gmail: activar verificación en 2 pasos y crear una *contraseña de aplicación* (16 caracteres).
> Con el flujo de ID token (Google Identity Services) solo se usa el `ClientId`; el `ClientSecret` se guarda por si se cambia a flujo de código.

### 3. Migraciones (una vez por API)
En la **Consola del Administrador de paquetes**, con el *proyecto predeterminado* y el *proyecto de inicio* puestos en la API correspondiente:
```
Add-Migration Inicial
```
Se repite para Auth.Api, Usuarios.Api y Notificaciones.Api. Al arrancar, cada API aplica sus migraciones (`Migrate()`), creando AuthDB, UsuariosDB y NotificacionesDB.
Alternativa CLI: `dotnet tool install --global dotnet-ef` y, dentro de cada carpeta, `dotnet ef migrations add Inicial`.

### 5. Presentación rápida con Swagger
1. Abra `https://localhost:7001/swagger/index.html` (página central).
2. Ejecute `POST /api/auth/register` para crear un cliente y luego `POST /api/auth/login`.
3. Copie `accessToken`, pulse **Authorize** una sola vez y confirme.
4. En el selector superior elija **02 - Perfiles** y ejecute `GET /api/perfiles/me`.
5. La autorización se conserva al cambiar entre APIs y al recargar Swagger. Si el JWT vence, vuelva a iniciar sesión y sustituya el token. No abra el Swagger directo de `7002` para esta demostración.

El token sigue siendo necesario para las rutas protegidas: permite demostrar que el perfil y la administración no están abiertos sin autenticación. Para probar el rechazo de seguridad, cierre la autorización con **Logout** y repita la consulta; debe responder 401.

### 4. Ejecutar las tres a la vez
Clic derecho en la solución → *Configurar proyectos de inicio* → **Varios proyectos** → las tres en *Iniciar*. (Orden recomendado: Notificaciones, Usuarios, Auth.)
Si Auth.Api arrancó antes que Usuarios.Api, reiníciela para que se cree el perfil del administrador inicial (el proceso es idempotente).

## Google Cloud (documentar sin publicar secretos)
1. https://console.cloud.google.com → crear proyecto de prueba.
2. *APIs y servicios → Pantalla de consentimiento OAuth*: tipo Externo, modo **Prueba**; agregar su correo como usuario de prueba; scopes `openid`, `email`, `profile`.
3. *Credenciales → Crear ID de cliente OAuth → Aplicación web*.
   - Orígenes JavaScript autorizados: `https://localhost:7001`
   - URI de redirección autorizada: `https://localhost:7001/`
4. Guardar ClientId/ClientSecret en User Secrets de Auth.Api.
5. Abrir `https://localhost:7001/index.html` y pulsar el botón de Google.

Flujo: el navegador obtiene el **ID token (OIDC)** de Google → `POST /api/auth/google` → Auth.Api valida firma, issuer, audience, expiración y `email_verified` → busca la identidad por `sub` → crea cuenta **Cliente** (nunca admin) → emite **su propio JWT**. Si el correo ya existe como cuenta local, responde 409 (no vincula automáticamente).

## Flujos entre APIs
| Flujo | Inicia | Recibe | Endpoint · método | Cuerpo JSON | Éxito | Errores |
|---|---|---|---|---|---|---|
| Registro: crear perfil | Auth | Usuarios | `/api/internal/perfiles` · POST | `{usuarioId,nombre,correo}` | 201/200 | 401 clave; timeout/caída ⇒ Auth compensa (borra cuenta) y responde 503 |
| Registro: compensación | Auth | Usuarios | `/api/internal/perfiles/{id}` · DELETE | — | 204 | se registra y la cuenta queda deshabilitada |
| Bienvenida / Recuperación | Auth | Notificaciones | `/api/notificaciones/correo` · POST | `{destinatario,asunto,cuerpoHtml,tipo,usuarioId}` | 200 | 401 sin clave; 503 SMTP; Auth registra el fallo sin token y responde genérico |
| Perfil propio | Cliente | Usuarios | `/api/perfiles/me` · GET/PUT | `{nombre,telefono,direccion,ciudad}` | 200 | 401 sin/vencido JWT · 404 |
| Perfil ajeno | Cliente | Usuarios | `/api/perfiles/{usuarioId}` · GET | — | 200 (solo dueño/admin) | 403 |
| Diagnóstico timeout | Auth | Usuarios | `/api/internal/diagnostico/retraso?segundos=10` · GET | — | 200 | Timeout ⇒ `TaskCanceledException(TimeoutException)` ⇒ Auth responde **503** propio (no 504) |

## Mapa de pruebas (Postman: `postman/AA01.postman_collection.json`)
| # | Prueba | Cómo |
|---|---|---|
| 1-3, 16 | Registro, duplicado, login, cambio de contraseña | Carpeta *Auth* de Postman |
| 3 | Bloqueo | Repetir *Login erróneo* 5 veces; después ni la clave correcta entra (5 min) |
| 4-5 | 401/403 | Carpeta *Perfiles* |
| 6 | Admin cambia rol/estado | Carpeta *Administración* y volver a hacer login |
| 7 | Google real | Navegador: `https://localhost:7001/index.html` |
| 8 | Token Google inválido | *Google token inválido* ⇒ 401 |
| 9-11 | Recuperación real | *forgot-password* ⇒ correo ⇒ abrir enlace ⇒ cambiar; reusar el enlace ⇒ 400 |
| 12 | Usuarios.Api detenida + registro | Detener Usuarios.Api ⇒ 503 y la cuenta no queda en AuthDB |
| 13 | Notificaciones detenida + recuperación | Detener Notificaciones.Api ⇒ 200 genérico y sin token en logs |
| 14 | Timeout | *Diagnóstico timeout* (admin) ⇒ 503 |
| 15 | Notificaciones sin autorización | *Notificaciones sin clave* ⇒ 401 |

Postman con HTTPS local: *Settings → General → SSL certificate verification = OFF*.

## Seguridad implementada
PBKDF2 (`PasswordHasher` de Identity) · política de contraseñas · bloqueo (5 intentos / 5 min) · JWT HS256 de 30 min con validación de firma, emisor, audiencia y expiración · autorización por rol y por propietario · clave de servicio (`X-Service-Key`, comparación en tiempo constante) en endpoints internos · respuestas genéricas en login y recuperación · token de recuperación de un solo uso y 30 min · protección del último administrador activo · secretos solo en User Secrets · HTTPS.
