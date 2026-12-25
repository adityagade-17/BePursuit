import { api, currentUser, ready, settings } from "./api.js";
import { pay } from "./checkout.js";
import { dateTime, el, money, onSubmit, showError, slotPicker, toast } from "./ui.js";

const DRAFT = "booking-draft";
const $ = id => document.getElementById(id);
const form = $("book-form");
const query = new URLSearchParams(location.search);

let services = [];
let service = null;
let slot = null;
let onlinePayments = false;
// Kept after a payment window is closed, so trying again pays for the same booking instead of making a second one.
let unpaidBooking = null;

const mode = () => form.elements.mode.value;

function show() {
  const reserving = mode() === "reserve";
  form.querySelectorAll("[data-for]").forEach(n => { n.hidden = n.dataset.for !== mode(); });
  $("address-row").hidden = !reserving || !service?.requiresAddress;
  $("address").required = reserving && Boolean(service?.requiresAddress);

  const canPayOnline = onlinePayments && service?.price != null;
  $("pay-online-wrap").hidden = !canPayOnline;
  if (!canPayOnline) $("pay-visit").checked = true;
  const online = reserving && form.elements.pay.value === "Online";

  $("summary-title").textContent = reserving ? "Your booking" : "Your enquiry";
  $("summary-service").textContent = service?.name ?? (reserving ? "No service chosen yet" : "General enquiry");
  $("summary-time").textContent = reserving ? (slot ? dateTime(slot.startUtc) : "No time chosen yet") : "We will call you back";
  $("summary-label").textContent = reserving ? "Total" : "To pay now";
  $("summary-price").textContent = !reserving ? money(0) : service ? money(service.price) : "–";
  $("submit").textContent = !reserving ? "Send enquiry" : online ? `Pay ${money(service.price)} and reserve` : "Reserve this time";
  form.querySelectorAll("#services input, #slots input, [name=mode]").forEach(n => { n.disabled = Boolean(unpaidBooking); });
}

async function chooseService(chosen) {
  service = chosen;
  slot = null;
  show();
  const box = $("slots");
  box.replaceChildren(el("p", { class: "text-secondary" }, "Loading open times…"));
  try {
    const open = await api(`services/${chosen.id}/slots`);
    if (service !== chosen) return;
    slotPicker(box, open, picked => { slot = picked; show(); });
  } catch (error) {
    box.replaceChildren(el("p", { class: "form-error" }, error.message));
  }
}

function finish({ title, text, details, account }) {
  form.hidden = true;
  $("book-title").hidden = true;
  $("done").hidden = false;
  $("done-title").textContent = title;
  $("done-text").textContent = text;
  $("done-details").replaceChildren(...Object.entries(details).flatMap(([k, v]) => [el("dt", {}, k), el("dd", {}, v)]));
  $("done-account").hidden = !account;
  sessionStorage.removeItem(DRAFT);
  window.scrollTo(0, 0);
  $("done-title").focus();
}

function finishBooking(booking) {
  finish({
    title: "Your time is reserved",
    text: `We will call ${booking.contactPhone} if we need anything before the appointment.`,
    details: {
      Reference: booking.reference,
      Service: booking.serviceName,
      Time: dateTime(booking.startUtc),
      Payment: booking.paymentStatus === "Paid" ? `${money(booking.amount)} paid` : booking.amount === null ? "We will confirm the price with you" : `${money(booking.amount)} to pay at the visit`
    },
    account: true
  });
}

async function sendEnquiry(data) {
  await api("enquiries", {
    method: "POST",
    body: { name: data.name, phone: data.phone, serviceId: service?.id ?? null, preferredTime: data.best, message: data.message, website: data.website }
  });
  finish({
    title: "We have your enquiry",
    text: `We will call you on ${data.phone}.`,
    details: { Service: service?.name ?? "General enquiry", ...(data.best ? { "Best time to call": data.best } : {}) },
    account: false
  });
}

async function payAndFinish() {
  const paid = await pay(unpaidBooking.id);
  if (paid) {
    unpaidBooking = null;
    finishBooking(paid);
  } else {
    show();
    showError(form, "The payment was not completed. We are holding your time for a few minutes, so you can try again.");
  }
}

async function reserve(data) {
  if (unpaidBooking) return payAndFinish();
  if (!service) return showError(form, "Please choose a service.");
  if (!slot) return showError(form, "Please choose a day and time.");

  if (!currentUser()) {
    const { website, ...draft } = data;
    sessionStorage.setItem(DRAFT, JSON.stringify({ ...draft, slug: service.slug, slotId: slot.id }));
    location.href = "/login?next=/book";
    return;
  }

  let booking;
  try {
    booking = await api("bookings", {
      method: "POST",
      body: { timeSlotId: slot.id, patientName: data.name, contactPhone: data.phone, address: data.address, notes: data.notes, paymentMethod: data.pay }
    });
  } catch (error) {
    if (error.status === 409) await chooseService(service);
    throw error;
  }
  if (booking.paymentMethod !== "Online") return finishBooking(booking);
  unpaidBooking = booking;
  show();
  await payAndFinish();
}

form.addEventListener("change", show);
onSubmit(form, data => mode() === "enquiry" ? sendEnquiry(data) : reserve(data));

if (query.get("mode") === "enquiry") $("mode-enquiry").checked = true;
show();

try {
  const [list, config] = await Promise.all([api("services"), settings, ready]);
  services = list;
  onlinePayments = config.onlinePayments;
  $("services").replaceChildren(...services.map(s => el("span", {},
    el("input", { class: "btn-check", type: "radio", name: "service", id: `service-${s.id}`, value: s.slug, onchange: () => chooseService(s) }),
    el("label", { class: "choice", for: `service-${s.id}` }, s.name))));
  if (onlinePayments) $("pay-online").checked = true;

  const draft = JSON.parse(sessionStorage.getItem(DRAFT) ?? "null");
  const wanted = services.find(s => s.slug === (draft?.slug ?? query.get("service")));
  if (wanted) {
    $(`service-${wanted.id}`).checked = true;
    await chooseService(wanted);
  }

  const user = currentUser();
  if (draft) {
    for (const field of ["name", "phone", "address", "notes"]) form.elements[field].value = draft[field] ?? "";
    if (draft.pay) form.elements.pay.value = draft.pay;
    restoreSlot(draft.slotId);
    if (user) toast("Welcome. Check your details and confirm your booking.");
  } else if (user?.role === "Patient") {
    form.elements.phone.value = user.phone;
  }
  show();
} catch (error) {
  $("services").replaceChildren(el("p", { class: "form-error" }, error.message));
}

// The saved time may be on any day, so open each day until its button appears.
function restoreSlot(id) {
  for (const day of document.querySelectorAll("#slots .days input")) {
    day.click();
    const button = $(`slot-time-${id}`);
    if (button) { button.click(); return; }
  }
  document.querySelector("#slots .days input")?.click();
  toast("The time you chose has been taken. Please choose another.");
}
