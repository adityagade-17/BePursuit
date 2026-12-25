import { currentUser, isStaff, ready, signOut } from "./api.js";

function showSession() {
  const user = currentUser();
  document.querySelectorAll("[data-signed-in]").forEach(n => { n.hidden = !user; });
  document.querySelectorAll("[data-signed-out]").forEach(n => { n.hidden = Boolean(user); });
  document.querySelectorAll("[data-staff]").forEach(n => { n.hidden = !isStaff(); });
}

document.addEventListener("session", showSession);
document.querySelector("[data-logout]").addEventListener("click", async () => {
  await signOut();
  location.href = "/";
});

// A tapped link to a section on this page should close the phone menu.
document.getElementById("menu").addEventListener("click", event => {
  const menu = event.currentTarget;
  if (event.target.closest("a") && menu.classList.contains("show")) bootstrap.Collapse.getOrCreateInstance(menu).hide();
});

await ready;
showSession();
