import { api, currentUser, isStaff, ready, signIn } from "./api.js";
import { onSubmit, showError } from "./ui.js";

const wanted = new URLSearchParams(location.search).get("next") ?? "";
// Only paths on this site are allowed, so a crafted link cannot send people elsewhere after they log in.
const next = /^\/(?![\/\\])/.test(wanted) ? wanted : "";
const leave = () => location.replace(next || (isStaff() ? "/admin" : "/account"));

if (next) document.querySelectorAll("[data-keep-next]").forEach(a => { a.href += `?next=${encodeURIComponent(next)}`; });
const note = document.getElementById("login-note");
if (note) note.hidden = !next.startsWith("/book");

const form = document.querySelector("[data-auth]");
const showSent = () => {
  const message = document.querySelector("[data-sent]");
  form.hidden = true;
  message.hidden = false;
  message.focus();
};

const actions = {
  login: async data => { await signIn("auth/login", data); leave(); },
  register: async data => { await signIn("auth/register", data); leave(); },
  forgot: async data => { await api("auth/forgot-password", { method: "POST", body: data }); showSent(); },
  reset: async data => {
    await api("auth/reset-password", { method: "POST", body: { ...data, token: location.hash.slice(1) } });
    history.replaceState(null, "", location.pathname);
    showSent();
  }
};
onSubmit(form, actions[form.dataset.auth]);

if (form.dataset.auth === "reset" && location.hash.length < 2)
  showError(form, "This link is incomplete. Please open it again from your email.");

await ready;
if (currentUser() && ["login", "register"].includes(form.dataset.auth)) leave();
