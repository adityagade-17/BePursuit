import { api, currentUser, isAdmin, isStaff, ready } from "./api.js";
import { dateTime, dayMonth, el, label, money, onSubmit, showError, tag, toast, weekday } from "./ui.js";

const view = document.getElementById("view");
const dialogNode = document.getElementById("dialog");
const dialogForm = document.getElementById("dialog-form");
const dialog = bootstrap.Modal.getOrCreateInstance(dialogNode);
let saveDialog = null;
let currentView = 0;

// ---------- Shared building blocks

const button = (text, onclick, style = "btn-outline-primary btn-sm") => el("button", {
  class: `btn ${style}`, type: "button",
  onclick: async event => {
    const target = event.currentTarget;
    target.disabled = true;
    try { await onclick(); }
    catch (error) { toast(error.message); }
    finally { target.disabled = false; }
  }
}, text);

const head = (title, ...actions) => el("div", { class: "admin-head" }, el("h1", {}, title), el("div", { class: "d-flex gap-2" }, actions));

const select = (name, options, value = "", props = {}) => el("select", { class: "form-select", name, id: `f-${name}`, ...props },
  options.map(([v, text]) => el("option", { value: String(v), selected: String(v) === String(value ?? "") }, text)));

function field(spec, value) {
  const id = `f-${spec.name}`;
  if (spec.type === "checkbox") {
    return el("div", { class: "form-check my-3" },
      el("input", { class: "form-check-input", type: "checkbox", id, name: spec.name, checked: Boolean(value) }),
      el("label", { class: "form-check-label", for: id }, spec.label));
  }
  if (spec.type === "checks") {
    const chosen = new Set((value ?? []).map(String));
    return el("fieldset", { class: "mb-3" }, el("legend", { class: "form-label fs-6" }, spec.label),
      el("div", { class: "check-grid" }, spec.options.map(([v, text]) => el("div", { class: "form-check" },
        el("input", { class: "form-check-input", type: "checkbox", id: `${id}-${v}`, name: spec.name, value: String(v), checked: chosen.has(String(v)) }),
        el("label", { class: "form-check-label", for: `${id}-${v}` }, text)))));
  }
  const common = { id, name: spec.name, required: Boolean(spec.required), "data-message": spec.message };
  const input = spec.type === "select" ? select(spec.name, spec.options, value, common)
    : spec.type === "textarea" ? el("textarea", { class: "form-control", rows: String(spec.rows ?? 4), maxlength: spec.max, ...common }, value ?? "")
    : el("input", {
      class: "form-control", type: spec.type ?? "text", value: String(value ?? ""), maxlength: spec.max, min: spec.min, step: spec.step,
      pattern: spec.pattern, autocomplete: spec.autocomplete ?? "off", ...common
    });
  return el("div", { class: "mb-3" }, el("label", { class: "form-label", for: id }, spec.label), input,
    spec.help ? el("div", { class: "form-text" }, spec.help) : null);
}

function openForm(title, specs, values, save, saveText = "Save") {
  document.getElementById("dialog-title").textContent = title;
  document.getElementById("dialog-body").replaceChildren(...specs.map(s => field(s, values[s.name])));
  document.getElementById("dialog-save").textContent = saveText;
  showError(dialogForm, "");
  saveDialog = async data => {
    for (const s of specs) {
      if (s.type === "checkbox") data[s.name] = dialogForm.elements[s.name].checked;
      else if (s.type === "checks") data[s.name] = [...dialogForm.querySelectorAll(`[name=${s.name}]:checked`)].map(n => s.numbers ? Number(n.value) : n.value);
      else if (s.type === "number") data[s.name] = data[s.name] === "" ? null : Number(data[s.name]);
      else if (data[s.name] === "") data[s.name] = null;
    }
    await save(data);
    dialog.hide();
    await route();
  };
  dialog.show();
}
onSubmit(dialogForm, data => saveDialog(data));

const confirmDelete = (what, path) => openForm(`Delete ${what}?`, [], {}, async () => {
  await api(path, { method: "DELETE" });
  toast("Deleted.");
}, "Delete");

function table(columns, rows, empty) {
  if (!rows.length) return el("p", { class: "empty" }, empty);
  return el("table", { class: "table table-hover table-stack" },
    el("thead", {}, el("tr", {}, columns.map(([title]) => el("th", { scope: "col" }, title)))),
    el("tbody", {}, rows.map(r => el("tr", {}, columns.map(([title, cell]) => el("td", { "data-label": title }, cell(r)))))));
}

/** A searchable list with pages. The filters stay in place while the results change. */
async function listView({ title, actions = [], path, filters = [], columns, empty, search = true }) {
  const state = { page: 1 };
  const results = el("div", {});
  let latest = 0;
  const load = async () => {
    const ticket = ++latest;
    const query = new URLSearchParams({ pageSize: "20" });
    for (const [key, value] of Object.entries(state)) if (value) query.set(key, value);
    const data = await api(`${path}?${query}`);
    if (ticket !== latest) return;
    const pages = Math.max(1, Math.ceil(data.total / data.pageSize));
    const go = by => { state.page += by; return load(); };
    results.replaceChildren(table(columns, data.items, empty), pages > 1 ? el("div", { class: "pager" },
      state.page > 1 ? button("Previous", () => go(-1)) : el("span"),
      el("span", {}, `Page ${state.page} of ${pages}`),
      state.page < pages ? button("Next", () => go(1)) : el("span")) : "");
  };
  const change = (name, value) => { state[name] = value; state.page = 1; load().catch(e => toast(e.message)); };
  let timer;
  const controls = [
    search ? el("input", {
      class: "form-control", type: "search", placeholder: "Search", "aria-label": "Search", maxlength: "100",
      oninput: e => { const value = e.target.value; clearTimeout(timer); timer = setTimeout(() => change("search", value), 300); }
    }) : null,
    ...filters.map(f => select(f.name, [["", f.all], ...f.options], "", { "aria-label": f.all, onchange: e => change(f.name, e.target.value) }))
  ];
  await load();
  return [head(title, ...actions), el("div", { class: "filters" }, controls), results];
}

const choices = values => values.map(v => [v, label(v)]);
const PHONE = { type: "tel", required: true, max: "20", pattern: "\\+?[0-9][0-9 \\-]{8,16}[0-9]", message: "Enter a valid phone number." };
const PASSWORD = {
  type: "password", required: true, max: "100", autocomplete: "new-password", pattern: "(?=.*[A-Za-z])(?=.*\\d).{10,}",
  message: "Use 10 or more characters with at least one letter and one number."
};

// ---------- Overview

function bars(rows) {
  const top = Math.max(1, ...rows.map(r => r.value));
  return el("div", { class: "bars" }, rows.map(r => {
    const fill = el("div", { class: "fill" });
    fill.style.width = `${(r.value / top) * 100}%`;
    return el("div", { class: "bar" }, el("span", {}, r.name), el("div", { class: "track" }, fill), el("b", {}, String(r.value)));
  }));
}

async function overview() {
  const d = await api("admin/dashboard");
  const stat = (value, text, href) => el(href ? "a" : "div", { class: "stat", href }, el("strong", {}, String(value)), text);
  return [
    head("Overview"),
    el("div", { class: "stats" },
      stat(d.visitsToday, "Visits today", "#bookings"),
      stat(d.newEnquiries, "New enquiries", "#enquiries"),
      stat(d.unassignedVisits, "Visits without a practitioner", "#bookings"),
      stat(d.refundsPending, "Refunds to complete", "#bookings"),
      stat(money(d.paidThisMonth), "Received this month")),
    el("div", { class: "row gx-5" },
      el("div", { class: "col-xl-6" }, el("h2", {}, "Bookings in the next 7 days"),
        bars(d.nextSevenDays.map(x => ({ name: `${weekday(`${x.day}T12:00:00Z`)} ${dayMonth(`${x.day}T12:00:00Z`)}`, value: x.bookings })))),
      el("div", { class: "col-xl-6" }, el("h2", {}, "Most booked in the last 90 days"),
        d.topServices.length ? bars(d.topServices.map(x => ({ name: x.service, value: x.bookings }))) : el("p", { class: "empty" }, "No bookings yet."))),
    el("h2", {}, "Next visits"),
    table([
      ["Time", b => dateTime(b.startUtc)], ["Service", b => b.serviceName], ["Patient", b => b.patientName],
      ["Practitioner", b => b.practitionerName ?? "Not assigned"], ["", b => button("Open", () => openBooking(b.id))]
    ], d.nextVisits, "No upcoming visits.")
  ];
}

// ---------- Bookings

async function bookingsView() {
  const services = await api("admin/services");
  return listView({
    title: "Bookings", path: "admin/bookings", empty: "No bookings match.",
    filters: [
      { name: "status", all: "Any status", options: choices(["Confirmed", "PendingPayment", "Completed", "Cancelled", "NoShow"]) },
      { name: "paymentStatus", all: "Any payment", options: choices(["Due", "Paid", "RefundPending", "Refunded"]) },
      { name: "serviceId", all: "Any service", options: services.map(s => [s.id, s.name]) }
    ],
    columns: [
      ["Time", b => dateTime(b.startUtc)], ["Reference", b => b.reference], ["Service", b => b.serviceName],
      ["Patient", b => b.patientName], ["Status", b => tag(b.status)], ["Payment", b => tag(b.paymentStatus)],
      ["Practitioner", b => b.practitionerName ?? "Not assigned"], ["", b => button("Open", () => openBooking(b.id))]
    ]
  });
}

async function openBooking(id) {
  const [b, people] = await Promise.all([api(`admin/bookings/${id}`), api("admin/practitioners?pageSize=100")]);
  const open = ["Confirmed", "PendingPayment"].includes(b.status);
  const suitable = people.items.filter(p => (p.isActive && p.serviceIds.includes(b.serviceId)) || p.id === b.practitionerId);
  const specs = open ? [{ name: "practitionerId", label: "Practitioner", type: "select", options: [["", "Not assigned"], ...suitable.map(p => [p.id, `${p.fullName}, ${p.specialty}`])] }] : [];
  openForm(`Booking ${b.reference}`, specs, b, data => open
    ? api(`admin/bookings/${id}/practitioner`, { method: "PUT", body: { practitionerId: data.practitionerId ? Number(data.practitionerId) : null } })
    : null, open ? "Save practitioner" : "Done");

  const details = {
    Service: b.serviceName, Time: dateTime(b.startUtc), Patient: b.patientName, Phone: b.contactPhone, Address: b.address,
    Notes: b.notes, Account: b.accountEmail, Status: tag(b.status), "Cancelled because": b.cancellationReason,
    Payment: el("span", {}, `${money(b.amount)}, ${label(b.paymentMethod).toLowerCase()} `, tag(b.paymentStatus))
  };
  const after = (path, method, body, message) => button(message[0], async () => {
    await api(`admin/bookings/${id}/${path}`, { method, body });
    toast(message[1]);
    dialog.hide();
    await route();
  });
  const actions = el("div", { class: "d-flex flex-wrap gap-2 mb-4" });
  if (b.status === "Confirmed") {
    actions.append(after("status", "PUT", { status: "Completed" }, ["Mark completed", "Booking completed."]),
      after("status", "PUT", { status: "NoShow" }, ["Mark missed", "Booking marked as missed."]));
  }
  if (b.paymentStatus === "Due" && b.paymentMethod === "AtVisit" && b.amount !== null)
    actions.append(after("payment-received", "POST", undefined, ["Record payment received", "Payment recorded."]));
  if (b.paymentStatus === "RefundPending" && isAdmin())
    actions.append(after("refund", "POST", undefined, ["Complete refund", "Refund completed."]));
  if (open) actions.append(button("Cancel booking", async () => openCancel(b)));
  if (b.paymentStatus === "Due" && b.status !== "Cancelled") actions.append(button("Change amount", async () => openAmount(b)));

  document.getElementById("dialog-body").prepend(
    el("dl", { class: "mb-4" }, Object.entries(details).filter(([, v]) => v).flatMap(([k, v]) => [el("dt", {}, k), el("dd", {}, v)])), actions);
}

const openCancel = b => openForm(`Cancel booking ${b.reference}?`,
  [{ name: "reason", label: "Reason, which the patient can see", max: "300" }], {},
  async data => { await api(`admin/bookings/${b.id}/status`, { method: "PUT", body: { status: "Cancelled", reason: data.reason } }); toast("Booking cancelled."); },
  "Cancel booking");

const openAmount = b => openForm(`Amount for ${b.reference}`,
  [{ name: "amount", label: "Amount in rupees", type: "number", required: true, min: "1", step: "0.01" }], b,
  data => api(`admin/bookings/${b.id}/amount`, { method: "PUT", body: { amount: data.amount } }));

// ---------- Enquiries

const enquiriesView = () => listView({
  title: "Enquiries", path: "admin/enquiries", empty: "No enquiries match.",
  filters: [{ name: "status", all: "Any status", options: choices(["New", "Contacted", "Closed"]) }],
  columns: [
    ["Received", e => dateTime(e.createdAtUtc)], ["Name", e => e.name], ["Phone", e => el("a", { href: `tel:${e.phone}` }, e.phone)],
    ["Service", e => e.serviceName ?? "General"], ["Best time", e => e.preferredTime ?? ""], ["Status", e => tag(e.status)],
    ["", e => el("div", { class: "d-flex gap-2" }, button("Open", async () => {
      openForm(`Enquiry from ${e.name}`, [
        { name: "status", label: "Status", type: "select", options: choices(["New", "Contacted", "Closed"]) },
        { name: "staffNotes", label: "Notes for the team", type: "textarea", max: "2000" }
      ], e, data => api(`admin/enquiries/${e.id}`, { method: "PUT", body: data }));
      if (e.message) document.getElementById("dialog-body").prepend(el("p", { class: "fs-5" }, e.message));
    }), isAdmin() ? button("Delete", async () => confirmDelete(`the enquiry from ${e.name}`, `admin/enquiries/${e.id}`)) : null)]
  ]
});

// ---------- Time slots

const DAYS = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

async function slotsView() {
  const services = (await api("admin/services")).map(s => [s.id, s.name]);
  const today = new Date().toLocaleDateString("en-CA");
  const add = button("Add slots", async () => openForm("Add time slots", [
    { name: "serviceId", label: "Service", type: "select", options: services },
    { name: "fromDate", label: "First day", type: "date", required: true, min: today },
    { name: "toDate", label: "Last day", type: "date", required: true, min: today },
    { name: "days", label: "Days of the week", type: "checks", options: DAYS.map(d => [d, d]) },
    { name: "times", label: "Start times", required: true, help: "24-hour times separated by commas, such as 09:00, 10:30, 16:00", pattern: "\\s*([01]?\\d|2[0-3]):[0-5]\\d(\\s*,\\s*([01]?\\d|2[0-3]):[0-5]\\d)*\\s*", message: "Write times like 09:00, 10:30, 16:00." },
    { name: "capacity", label: "Bookings allowed at each time", type: "number", required: true, min: "1" }
  ], { days: DAYS.slice(0, 6), capacity: 1, fromDate: today, toDate: today }, async data => {
    const result = await api("admin/slots", {
      method: "POST",
      body: { ...data, serviceId: Number(data.serviceId), times: data.times.split(",").map(t => `${t.trim().padStart(5, "0")}:00`) }
    });
    toast(`${result.created} slots added${result.skipped ? `, ${result.skipped} skipped because they exist or are in the past` : ""}.`);
  }, "Add slots"), "btn-primary");

  return listView({
    title: "Time slots", actions: [add], path: "admin/slots", search: false, empty: "No upcoming slots. Add some so patients can book.",
    filters: [{ name: "serviceId", all: "Any service", options: services }],
    columns: [
      ["Time", s => dateTime(s.startUtc)], ["Service", s => s.serviceName], ["Booked", s => `${s.bookedCount} of ${s.capacity}`],
      ["Status", s => s.isActive ? el("span", { class: "tag tag-good" }, "Open") : el("span", { class: "tag" }, "Closed")],
      ["", s => el("div", { class: "d-flex gap-2" },
        button("Edit", async () => openForm(`${s.serviceName}, ${dateTime(s.startUtc)}`, [
          { name: "capacity", label: "Bookings allowed", type: "number", required: true, min: "1" },
          { name: "isActive", label: "Open for booking", type: "checkbox" }
        ], s, data => api(`admin/slots/${s.id}`, { method: "PUT", body: data }))),
        s.bookedCount === 0 ? button("Delete", async () => confirmDelete("this slot", `admin/slots/${s.id}`)) : null)]
    ]
  });
}

// ---------- Practitioners

async function practitionersView() {
  const services = (await api("admin/services")).map(s => [s.id, s.name]);
  const specs = [
    { name: "fullName", label: "Full name", required: true, max: "100" },
    { name: "specialty", label: "Role or specialty", required: true, max: "100" },
    { name: "qualification", label: "Qualification", max: "150" },
    { name: "registrationNumber", label: "Registration number", max: "50" },
    { name: "phone", label: "Phone", ...PHONE },
    { name: "serviceIds", label: "Services they provide", type: "checks", options: services, numbers: true },
    { name: "isActive", label: "Working now", type: "checkbox" }
  ];
  const edit = p => openForm(p.id ? p.fullName : "Add practitioner", specs, p,
    data => api(`admin/practitioners${p.id ? `/${p.id}` : ""}`, { method: p.id ? "PUT" : "POST", body: data }));
  return listView({
    title: "Practitioners", path: "admin/practitioners", empty: "No practitioners yet.",
    actions: isAdmin() ? [button("Add practitioner", async () => edit({ isActive: true }), "btn-primary")] : [],
    columns: [
      ["Name", p => p.fullName], ["Specialty", p => p.specialty], ["Phone", p => p.phone],
      ["Services", p => services.filter(([id]) => p.serviceIds.includes(id)).map(([, name]) => name).join(", ")],
      ["Status", p => p.isActive ? el("span", { class: "tag tag-good" }, "Working") : el("span", { class: "tag" }, "Not working")],
      ["", p => isAdmin() ? el("div", { class: "d-flex gap-2" }, button("Edit", async () => edit(p)),
        button("Delete", async () => confirmDelete(p.fullName, `admin/practitioners/${p.id}`))) : ""]
    ]
  });
}

// ---------- Services

async function servicesView() {
  const list = await api("admin/services");
  const specs = [
    { name: "name", label: "Name", required: true, max: "80" },
    { name: "slug", label: "Web address", required: true, max: "80", pattern: "[a-z0-9]+(-[a-z0-9]+)*", message: "Use lower-case letters, numbers and single hyphens.", help: "The last part of the page link, such as home-nursing" },
    { name: "summary", label: "One-line summary", required: true, max: "160" },
    { name: "description", label: "Full description", type: "textarea", rows: 7, required: true, max: "4000", help: "Leave an empty line between paragraphs." },
    { name: "price", label: "Price in rupees", type: "number", min: "1", step: "0.01", help: "Leave empty to show “Price on request”." },
    { name: "durationMinutes", label: "Length in minutes", type: "number", required: true, min: "5" },
    { name: "icon", label: "Icon", required: true, max: "50", pattern: "[a-z0-9]+(-[a-z0-9]+)*", message: "Use an icon name such as heart-pulse.", help: "A name from icons.getbootstrap.com, such as heart-pulse" },
    { name: "displayOrder", label: "Position in the list", type: "number", required: true, min: "0" },
    { name: "requiresAddress", label: "Ask for the patient's address", type: "checkbox" },
    { name: "isActive", label: "Show on the website", type: "checkbox" }
  ];
  const edit = s => openForm(s.id ? s.name : "Add service", specs, s,
    data => api(`admin/services${s.id ? `/${s.id}` : ""}`, { method: s.id ? "PUT" : "POST", body: data }));
  return [
    head("Services", isAdmin() ? button("Add service", async () => edit({ icon: "heart-pulse", durationMinutes: 30, displayOrder: list.length + 1, isActive: true }), "btn-primary") : null),
    table([
      ["Name", s => s.name], ["Price", s => money(s.price)], ["Length", s => `${s.durationMinutes} min`],
      ["Status", s => s.isActive ? el("span", { class: "tag tag-good" }, "On the website") : el("span", { class: "tag" }, "Hidden")],
      ["", s => isAdmin() ? el("div", { class: "d-flex gap-2" }, button("Edit", async () => edit(s)),
        button("Delete", async () => confirmDelete(s.name, `admin/services/${s.id}`))) : ""]
    ], list, "No services yet.")
  ];
}

// ---------- Users

const usersView = () => listView({
  title: "Users", path: "admin/users", empty: "No users match.",
  actions: [button("Add user", async () => openForm("Add user", [
    { name: "fullName", label: "Full name", required: true, max: "100" },
    { name: "email", label: "Email", type: "email", required: true, max: "254" },
    { name: "phone", label: "Phone", ...PHONE },
    { name: "role", label: "Role", type: "select", options: choices(["Staff", "Admin", "Patient"]), help: "Staff handle bookings and enquiries. Admins can also change services, practitioners and users." },
    { name: "password", label: "First password", ...PASSWORD, help: "Share it privately and ask them to change it." }
  ], {}, data => api("admin/users", { method: "POST", body: data })), "btn-primary")],
  filters: [{ name: "role", all: "Any role", options: choices(["Patient", "Staff", "Admin"]) }],
  columns: [
    ["Name", u => u.fullName], ["Email", u => u.email], ["Phone", u => u.phone], ["Role", u => tag(u.role)],
    ["Status", u => u.isActive ? el("span", { class: "tag tag-good" }, "Active") : el("span", { class: "tag tag-bad" }, "Turned off")],
    ["", u => el("div", { class: "d-flex gap-2" }, button("Edit", async () => openForm(u.fullName, [
      { name: "fullName", label: "Full name", required: true, max: "100" },
      { name: "phone", label: "Phone", ...PHONE },
      { name: "role", label: "Role", type: "select", options: choices(["Patient", "Staff", "Admin"]) },
      { name: "isActive", label: "Can log in", type: "checkbox" }
    ], u, data => api(`admin/users/${u.id}`, { method: "PUT", body: data }))),
    u.id === currentUser().id ? null : button("Delete", async () => confirmDelete(u.fullName, `admin/users/${u.id}`)))]
  ]
});

// ---------- Navigation

const VIEWS = {
  overview, bookings: bookingsView, enquiries: enquiriesView, slots: slotsView,
  practitioners: practitionersView, services: servicesView, users: usersView
};

async function route() {
  const name = VIEWS[location.hash.slice(1)] ? location.hash.slice(1) : "overview";
  const ticket = ++currentView;
  document.querySelectorAll(".admin-nav a").forEach(a => {
    if (a.hash === `#${name}`) a.setAttribute("aria-current", "page");
    else a.removeAttribute("aria-current");
  });
  try {
    const content = await VIEWS[name]();
    if (ticket === currentView) view.replaceChildren(...content);
  } catch (error) {
    if (ticket === currentView) view.replaceChildren(el("p", { class: "form-error" }, error.message));
  }
}

await ready;
if (!currentUser()) {
  location.replace("/login?next=/admin");
} else if (!isStaff()) {
  location.replace("/account");
} else {
  document.querySelectorAll("[data-admin-only]").forEach(n => { n.hidden = !isAdmin(); });
  document.getElementById("admin").hidden = false;
  window.addEventListener("hashchange", route);
  await route();
}
