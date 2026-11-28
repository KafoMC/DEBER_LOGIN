(() => {
  "use strict";
  const params = new URLSearchParams(location.search);
  const userId = params.get("uid") || "";
  const token = params.get("token") || "";
  history.replaceState({}, document.title, location.pathname);
  const form = document.getElementById("resetForm");
  const message = document.getElementById("message");

  function show(text, kind) {
    message.textContent = text;
    message.dataset.kind = kind;
    message.hidden = false;
  }
  function strong(value) {
    return value.length >= 8 && /[a-z]/.test(value) && /[A-Z]/.test(value) && /\d/.test(value) && /[^a-zA-Z0-9]/.test(value);
  }
  if (!userId || !token) {
    form.hidden = true;
    show("El enlace está incompleto o ya no es válido. Solicita uno nuevo desde el inicio de sesión.", "error");
  }

  form.addEventListener("submit", async event => {
    event.preventDefault();
    message.hidden = true;
    const password = document.getElementById("password").value;
    const confirm = document.getElementById("confirm").value;
    if (password !== confirm) { show("Las contraseñas no coinciden.", "error"); return; }
    if (!strong(password)) { show("Usa 8 caracteres como mínimo, con mayúscula, minúscula, número y símbolo.", "error"); return; }

    const button = event.submitter;
    button.disabled = true;
    button.textContent = "Actualizando…";
    try {
      const response = await fetch("/api/auth/reset-password", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ userId, token, nuevaPassword: password, confirmarPassword: confirm })
      });
      let data = {};
      try { data = await response.json(); } catch {}
      if (!response.ok) {
        const detail = data.mensaje || (Array.isArray(data.errores) ? data.errores.join(" ") : "");
        throw new Error(detail || "No se pudo actualizar la contraseña (HTTP " + response.status + ").");
      }
      form.reset();
      form.hidden = true;
      show(data.mensaje || "Contraseña actualizada. Ya puedes iniciar sesión.", "success");
    } catch (error) {
      show(error.message || "No se pudo conectar con Auth.Api.", "error");
    } finally {
      button.disabled = false;
      button.textContent = "Actualizar contraseña";
    }
  });
})();