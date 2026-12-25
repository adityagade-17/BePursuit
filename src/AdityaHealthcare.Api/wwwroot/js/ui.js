import { settings } from "./api.js";

// Builds elements from data. Text is always added as text, so stored values can never run as HTML.
export function el(tag, props = {}, ...children) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (value === undefined || value === null || value === false) continue;
    if (key === "class") node.className = value;
    else if (key.startsWith("on")) node.addEventListener(key.slice(2), value);
    else if (key in node && typeof value !== "string") node[key] = value;
    else node.setAttribute(key, value === true ? "" : value);
  }
  node.append(...children.flat().filter(c => c !== null && c !== undefined && c !== false));
  return node;
}

export const money = value => value === null || value === undefined ? "Price on request"
  : new Intl.NumberFormat("en-IN", { style: "currency", currency: "INR", maximumFractionDigits: value % 1 ? 2 : 0 }).format(value);

let timeZone = "Asia/Kolkata";
settings.then(s => { timeZone = s.timeZone; }, () => {});

const format = (value, options) => new Intl.DateTimeFormat("en-IN", { timeZone, ...options }).format(new Date(value));
export const dateTime = v => format(v, { weekday: "short", day: "numeric", month: "short", year: "numeric", hour: "numeric", minute: "2-digit" });
export const longDate = v => format(v, { weekday: "long", day: "numeric", month: "long" });
export const time = v => format(v, { hour: "numeric", minute: "2-digit" });
export const weekday = v => format(v, { weekday: "short" });
export const dayMonth = v => format(v, { day: "numeric", month: "short" });

const LABELS = {
  PendingPayment: ["Waiting for payment", "wait"], Confirmed: ["Confirmed", "good"], Completed: ["Completed", ""],
  Cancelled: ["Cancelled", "bad"], NoShow: ["Missed", "bad"], Due: ["Due", "wait"], Paid: ["Paid", "good"],
  RefundPending: ["Refund pending", "wait"], Refunded: ["Refunded", ""], New: ["New", "new"], Contacted: ["Contacted", "wait"],
  Closed: ["Closed", ""], Online: ["Online", ""], AtVisit: ["At the visit", ""], Patient: ["Patient", ""], Staff: ["Staff", "new"], Admin: ["Admin", "new"]
};
export const label = value => LABELS[value]?.[0] ?? value;
export const tag = value => el("span", { class: `tag tag-${LABELS[value]?.[1] || "plain"}` }, label(value));

export function toast(message) {
  const node = el("div", { class: "toast text-bg-dark border-0", role: "status" }, el("div", { class: "toast-body fs-6" }, message));
  document.getElementById("toasts").append(node);
  node.addEventListener("hidden.bs.toast", () => node.remove());
  bootstrap.Toast.getOrCreateInstance(node, { delay: 5000 }).show();
}

export function showError(form, message) {
  const box = form.querySelector(".form-error");
  box.textContent = message ?? "";
  box.hidden = !message;
}

function markField(input, message) {
  input.classList.toggle("is-invalid", Boolean(message));
  input.setAttribute("aria-invalid", message ? "true" : "false");
  const id = `${input.id}-error`;
  let note = document.getElementById(id);
  if (!message) { note?.remove(); return; }
  if (!note) {
    note = el("div", { class: "invalid-feedback d-block", id });
    input.after(note);
    input.setAttribute("aria-describedby", [input.getAttribute("aria-describedby"), id].filter(Boolean).join(" "));
  }
  note.textContent = message;
}

function fieldMessage(input) {
  const v = input.validity;
  if (v.valid) return "";
  if (v.valueMissing) return "This is required.";
  if (v.patternMismatch && input.dataset.message) return input.dataset.message;
  if (v.typeMismatch && input.type === "email") return "Enter a valid email address.";
  if (v.tooShort) return `Use at least ${input.minLength} characters.`;
  return input.validationMessage;
}

/** Checks the fields and shows a message beside each problem. Hidden fields are skipped. */
export function validate(form) {
  let first = null;
  for (const input of form.querySelectorAll("input, select, textarea")) {
    if (input.type === "radio" || input.type === "checkbox" || input.disabled || input.offsetParent === null) continue;
    const message = fieldMessage(input);
    markField(input, message);
    if (message) first ??= input;
  }
  first?.focus();
  return !first;
}

/** Connects a form: checks it, blocks double clicks, and shows errors from the server beside the right field. */
export function onSubmit(form, handler) {
  form.addEventListener("submit", async event => {
    event.preventDefault();
    const button = form.querySelector("[type=submit]");
    if (button.disabled) return;
    showError(form, "");
    if (!validate(form)) return;
    button.disabled = true;
    try {
      await handler(Object.fromEntries(new FormData(form)));
    } catch (error) {
      let placed = false;
      for (const [name, message] of Object.entries(error.fields ?? {})) {
        const input = form.elements.namedItem(name);
        if (input instanceof HTMLElement && input.offsetParent !== null) { markField(input, message); placed = true; }
      }
      if (!placed) showError(form, error.message);
      if (!("status" in error)) console.error(error);
    } finally {
      button.disabled = false;
    }
  });
  form.addEventListener("input", event => {
    if (event.target.classList.contains("is-invalid")) markField(event.target, fieldMessage(event.target));
  });
}

/** Day and time buttons, used for new bookings and for moving one. */
export function slotPicker(container, slots, onPick, group = "slot") {
  if (!slots.length) {
    container.replaceChildren(el("p", { class: "empty" }, "There are no open times right now. Please send an enquiry and we will help you find one."));
    return;
  }
  const days = Map.groupBy ? Map.groupBy(slots, s => longDate(s.startUtc)) : slots.reduce((map, s) => {
    const key = longDate(s.startUtc);
    return map.set(key, [...(map.get(key) ?? []), s]);
  }, new Map());

  const times = el("div", { class: "times" });
  const showDay = list => {
    onPick(null);
    times.replaceChildren(...list.map(slot => {
      const id = `${group}-time-${slot.id}`;
      return el("div", {},
        el("input", { class: "btn-check", type: "radio", name: `${group}-time`, id, onchange: () => onPick(slot) }),
        el("label", { class: "choice", for: id }, time(slot.startUtc)));
    }));
  };
  const buttons = [...days.values()].map((list, i) => {
    const id = `${group}-day-${i}`;
    return el("div", {},
      el("input", { class: "btn-check", type: "radio", name: `${group}-day`, id, checked: i === 0, onchange: () => showDay(list) }),
      el("label", { class: "choice", for: id }, el("span", {}, weekday(list[0].startUtc)), el("strong", {}, dayMonth(list[0].startUtc))));
  });
  container.replaceChildren(el("div", { class: "days" }, buttons), times);
  showDay([...days.values()][0]);
}
