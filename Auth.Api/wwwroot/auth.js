(() => {
  "use strict";
  const $ = id => document.getElementById(id);
  const tokenKey = "nexo.accessToken";
  let googleStarted = false;

  function notify(message, kind) {
    const box = $("notice");
    box.textContent = message;
    box.dataset.kind = kind || "info";
    box.hidden = false;
  }
  function clearNotice() { $("notice").hidden = true; $("notice").textContent = ""; }
  function errorMessage(data, status) {
    if (data && data.mensaje) return data.mensaje;
    if (data && Array.isArray(data.errores)) return data.errores.join(" ");
    if (data && Array.isArray(data.errors)) return Object.values(data.errors).flat().join(" ");
    return "No se pudo completar la solicitud (HTTP " + status + "). Intenta de nuevo.";
  }
  async function api(path, options) {
    const opts = options || {};
    const headers = {};
    if (opts.body !== undefined) headers["Content-Type"] = "application/json";
    if (opts.token) headers.Authorization = "Bearer " + opts.token;
    let response;
    try {
      response = await fetch(path, {
        method: opts.method || (opts.body === undefined ? "GET" : "POST"),
        headers,
        body: opts.body === undefined ? undefined : JSON.stringify(opts.body)
      });
    } catch {
      throw new Error("No hay conexión con Auth.Api. Comprueba que el servicio esté iniciado.");
    }
    let data = {};
    try { data = await response.json(); } catch {}
    if (!response.ok) throw new Error(errorMessage(data, response.status));
    return data;
  }
  function setBusy(button, busy, label) {
    if (!button) return;
    if (!button.dataset.original) button.dataset.original = button.textContent;
    button.disabled = busy;
    button.textContent = busy ? label : button.dataset.original;
  }
  function setMode(mode) {
    clearNotice();
    const login = mode === "login";
    const register = mode === "register";
    $("loginTab").setAttribute("aria-selected", String(login));
    $("registerTab").setAttribute("aria-selected", String(register));
    $("googleArea").hidden = !login;
    $("loginForm").hidden = !login;
    $("registerForm").hidden = !register;
    $("forgotForm").hidden = true;
    $("card-title").textContent = login ? "Bienvenido" : "Crea tu cuenta";
    $("card-title").nextElementSibling.textContent = login
      ? "Ingresa para continuar a tu espacio seguro."
      : "Regístrate para acceder a los servicios conectados.";
  }
  async function showSession(result) {
    if (!result || !result.accessToken) throw new Error("Auth.Api no devolvió una sesión válida.");
    sessionStorage.setItem(tokenKey, result.accessToken);
    let me;
    try { me = await api("/api/auth/me", { token: result.accessToken }); }
    catch (error) { sessionStorage.removeItem(tokenKey); throw error; }
    $("authView").hidden = true;
    $("sessionView").hidden = false;
    $("card-title").textContent = "Tu espacio seguro";
    $("card-title").nextElementSibling.textContent = "Ya tienes acceso a tu cuenta.";
    $("sessionEmail").textContent = me.email || "";
    $("roles").replaceChildren();
    (me.roles || result.roles || []).forEach(role => {
      const badge = document.createElement("span");
      badge.className = "role";
      badge.textContent = role;
      $("roles").appendChild(badge);
    });
    notify("Sesión iniciada correctamente.", "success");
  }
  async function loginWith(body, button, endpoint) {
    clearNotice();
    setBusy(button, true, "Validando…");
    try { await showSession(await api(endpoint || "/api/auth/login", { body })); }
    catch (error) { notify(error.message, "error"); }
    finally { setBusy(button, false); }
  }
  function passwordIsStrong(value) {
    return value.length >= 8 && /[a-z]/.test(value) && /[A-Z]/.test(value) && /\d/.test(value) && /[^a-zA-Z0-9]/.test(value);
  }

  $("loginTab").addEventListener("click", () => setMode("login"));
  $("registerTab").addEventListener("click", () => setMode("register"));
  $("forgotToggle").addEventListener("click", () => {
    clearNotice();
    $("loginForm").hidden = true;
    $("forgotForm").hidden = false;
    $("googleArea").hidden = true;
    $("card-title").textContent = "Recuperar acceso";
    $("card-title").nextElementSibling.textContent = "Te enviaremos un enlace si el correo está registrado.";
    $("forgotEmail").value = $("loginEmail").value;
    $("forgotEmail").focus();
  });
  $("backLogin").addEventListener("click", () => setMode("login"));

  $("loginForm").addEventListener("submit", event => {
    event.preventDefault();
    loginWith({ email: $("loginEmail").value.trim(), password: $("loginPassword").value }, event.submitter);
  });
  $("registerForm").addEventListener("submit", async event => {
    event.preventDefault();
    clearNotice();
    const button = event.submitter;
    const password = $("registerPassword").value;
    if (password !== $("registerConfirm").value) { notify("Las contraseñas no coinciden.", "error"); return; }
    if (!passwordIsStrong(password)) { notify("Usa 8 caracteres como mínimo, con mayúscula, minúscula, número y símbolo.", "error"); return; }
    setBusy(button, true, "Creando cuenta…");
    try {
      const result = await api("/api/auth/register", { body: {
        nombre: $("registerName").value.trim(),
        email: $("registerEmail").value.trim(),
        password,
        confirmarPassword: $("registerConfirm").value
      }});
      $("loginEmail").value = result.email || $("registerEmail").value.trim();
      $("loginPassword").value = "";
      setMode("login");
      notify(result.mensaje || "Cuenta creada. Ya puedes iniciar sesión.", "success");
    } catch (error) { notify(error.message, "error"); }
    finally { setBusy(button, false); }
  });
  $("forgotForm").addEventListener("submit", async event => {
    event.preventDefault();
    clearNotice();
    const button = event.submitter;
    setBusy(button, true, "Enviando…");
    try {
      const result = await api("/api/auth/forgot-password", { body: { email: $("forgotEmail").value.trim() } });
      notify(result.mensaje || "Si la cuenta existe, recibirás instrucciones.", "success");
    } catch (error) { notify(error.message, "error"); }
    finally { setBusy(button, false); }
  });
  $("changeForm").addEventListener("submit", async event => {
    event.preventDefault();
    clearNotice();
    const current = $("currentPassword").value;
    const next = $("newPassword").value;
    if (next !== $("confirmNewPassword").value) { notify("Las contraseñas nuevas no coinciden.", "error"); return; }
    if (!passwordIsStrong(next)) { notify("La contraseña debe incluir mayúscula, minúscula, número y símbolo.", "error"); return; }
    const button = event.submitter;
    setBusy(button, true, "Actualizando…");
    try {
      const result = await api("/api/auth/change-password", { token: sessionStorage.getItem(tokenKey), body: {
        passwordActual: current,
        nuevaPassword: next,
        confirmarPassword: $("confirmNewPassword").value
      }});
      $("changeForm").reset();
      notify(result.mensaje || "Contraseña actualizada.", "success");
    } catch (error) { notify(error.message, "error"); }
    finally { setBusy(button, false); }
  });
  $("logoutButton").addEventListener("click", () => {
    sessionStorage.removeItem(tokenKey);
    $("sessionView").hidden = true;
    $("authView").hidden = false;
    $("loginPassword").value = "";
    setMode("login");
    notify("Has cerrado sesión.", "info");
  });
  document.querySelectorAll("[data-toggle]").forEach(button => {
    button.addEventListener("click", () => {
      const input = $(button.dataset.toggle);
      input.type = input.type === "password" ? "text" : "password";
      button.setAttribute("aria-label", input.type === "password" ? "Mostrar contraseña" : "Ocultar contraseña");
    });
  });

  async function initializeGoogle() {
    if (googleStarted || !window.google || !window.google.accounts || !window.google.accounts.id) return;
    googleStarted = true;
    try {
      const config = await api("/api/auth/google/config");
      if (!config.clientId) { $("googleNote").textContent = "El acceso con Google aún no está configurado."; return; }
      window.google.accounts.id.initialize({
        client_id: config.clientId,
        callback: response => loginWith({ idToken: response.credential }, null, "/api/auth/google")
      });
      $("googleNote").hidden = true;
      window.google.accounts.id.renderButton($("gbtn"), {
        theme: "filled_black", size: "large", shape: "pill", text: "continue_with", locale: "es", width: 320
      });
    } catch (error) {
      googleStarted = false;
      $("googleNote").textContent = error.message;
    }
  }
  window.addEventListener("nexo-google-ready", initializeGoogle);
  window.addEventListener("nexo-google-failed", () => {
    $("googleNote").textContent = "No se pudo cargar Google. Puedes ingresar con tu correo.";
  });
  window.addEventListener("load", async () => {
    initializeGoogle();
    const token = sessionStorage.getItem(tokenKey);
    if (token) {
      try { await showSession({ accessToken: token }); }
      catch { sessionStorage.removeItem(tokenKey); }
    }
  });
})();