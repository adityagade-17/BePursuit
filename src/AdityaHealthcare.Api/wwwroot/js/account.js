import { api, currentUser, ready, settings, signIn, updateUser } from "./api.js";
import { pay } from "./checkout.js";
import { dateTime, el, money, onSubmit, slotPicker, tag, toast } from "./ui.js";

const $ = id => document.getElementById(id);
const PAGE_SIZE = 50;
let page = 1;
let bookings = [];
let onlinePayments = false;

const isUpcoming = b => ["Confirmed", "PendingPayment"].includes(b.status) && new Date(b.startUtc) > new Date();

async function run(button, action) {
  button.disabled = true;
  try { await action(); }
  catch (error) { toast(error.message); }
  finally { button.disabled = false; }
}

function paymentText(b) {
  if (b.status === "Cancelled" && b.paymentStatus === "Cancelled") return "Nothing to pay";
  const amount = b.amount === null ? "Price on request" : money(b.amount);
  return { Paid: `${amount} paid`, Refunded: `${amount} refunded`, RefundPending: `${amount} refund in progress` }[b.paymentStatus]
    ?? (b.amount === null ? amount : `${amount} to pay`);
}

function row(b) {
  const extra = el("div", { class: "wide", hidden: true });
  const actions = el("div", { class: "actions" });
  const add = (text, style, action) => actions.append(el("button", {
    class: `btn btn-sm ${style}`, type: "button", onclick: e => run(e.currentTarget, action)
  }, text));

  if (isUpcoming(b)) {
    if (onlinePayments && b.paymentStatus === "Due" && b.amount !== null)
      add("Pay now", "btn-primary", async () => { if (await pay(b.id)) { toast("Payment received. Thank you."); await reload(); } });
    if (b.canChange && b.status === "Confirmed") add("Change time", "btn-outline-primary", () => openMove(b, extra));
    if (b.canChange) add("Cancel", "btn-outline-primary", async () => openCancel(b, extra));
  }

  return el("article", { class: "booking" },
    el("div", {},
      el("h3", {}, b.serviceName, " ", tag(b.status)),
      el("p", {}, `${dateTime(b.startUtc)} · ${b.patientName} · ${paymentText(b)}`),
      el("p", {}, `Reference ${b.reference}${b.practitionerName ? ` · With ${b.practitionerName}` : ""}`),
      b.status === "Cancelled" && b.cancellationReason ? el("p", {}, b.cancellationReason) : null),
    actions, extra);
}

async function openMove(b, box) {
  if (!box.hidden) { box.hidden = true; return; }
  let chosen = null;
  const slots = el("div", {});
  const save = el("button", {
    class: "btn btn-primary mt-3", type: "button", disabled: true,
    onclick: e => run(e.currentTarget, async () => {
      await api(`bookings/${b.id}/time`, { method: "PUT", body: { timeSlotId: chosen.id } });
      toast("Your booking has a new time.");
      await reload();
    })
  }, "Save the new time");
  slotPicker(slots, await api(`services/${b.serviceId}/slots`), slot => { chosen = slot; save.disabled = !slot; }, `move-${b.id}`);
  box.replaceChildren(slots, save);
  box.hidden = false;
}

function openCancel(b, box) {
  if (!box.hidden) { box.hidden = true; return; }
  box.replaceChildren(
    el("p", { class: "mb-2" }, `Cancel this booking?${b.paymentStatus === "Paid" ? " We will refund the full amount." : ""}`),
    el("div", { class: "d-flex flex-wrap gap-2" },
      el("button", {
        class: "btn btn-dark", type: "button",
        onclick: e => run(e.currentTarget, async () => {
          await api(`bookings/${b.id}/cancel`, { method: "POST", body: {} });
          toast("Your booking is cancelled.");
          await reload();
        })
      }, "Yes, cancel it"),
      el("button", { class: "btn btn-link", type: "button", onclick: () => { box.hidden = true; } }, "Keep it")));
  box.hidden = false;
}

function render(total) {
  const upcoming = bookings.filter(isUpcoming).reverse();
  const past = bookings.filter(b => !isUpcoming(b));
  const fill = (id, list, empty) => $(id).replaceChildren(...(list.length ? list.map(row) : [el("p", { class: "empty" }, empty)]));
  fill("upcoming", upcoming, "You have no upcoming bookings.");
  fill("past", past, "Finished and cancelled bookings will appear here.");
  $("more").hidden = bookings.length >= total;
  $("account-title").textContent = `Hello, ${currentUser().fullName}`;
  $("account-text").textContent = upcoming.length
    ? `Next: ${upcoming[0].serviceName}, ${dateTime(upcoming[0].startUtc)}`
    : "Book a service whenever you need one.";
}

async function load() {
  const result = await api(`bookings?page=${page}&pageSize=${PAGE_SIZE}`);
  bookings = [...bookings, ...result.items];
  render(result.total);
}

async function reload() {
  page = 1;
  bookings = [];
  await load();
}

await ready;
const user = currentUser();
if (!user) {
  location.replace("/login?next=/account");
} else {
  const profile = $("profile-form");
  profile.elements.fullName.value = user.fullName;
  profile.elements.phone.value = user.phone;
  $("email").value = user.email;
  $("password-form").elements.username.value = user.email;

  onSubmit(profile, async data => {
    updateUser(await api("auth/me", { method: "PUT", body: data }));
    toast("Your details are saved.");
  });
  onSubmit($("password-form"), async ({ currentPassword, newPassword }) => {
    await signIn("auth/change-password", { currentPassword, newPassword });
    $("password-form").reset();
    toast("Your password is changed. Other devices are logged out.");
  });
  $("more").addEventListener("click", e => run(e.currentTarget, () => { page++; return load(); }));

  try {
    onlinePayments = (await settings).onlinePayments;
    await load();
  } catch (error) {
    $("account-text").textContent = error.message;
  }
}
