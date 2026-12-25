// Talks to the API. The access token stays in memory only. A cookie that scripts cannot read keeps the person signed in.

let session = null;
let refreshing = null;

export class ApiError extends Error {
  constructor(status, message, fields = {}) {
    super(message);
    this.status = status;
    this.fields = fields;
  }
}

export const currentUser = () => session?.user ?? null;
export const isStaff = () => ["Staff", "Admin"].includes(session?.user.role);
export const isAdmin = () => session?.user.role === "Admin";

function setSession(value) {
  session = value ?? null;
  document.dispatchEvent(new CustomEvent("session"));
}

export function updateUser(user) {
  if (session) setSession({ ...session, user });
}

// One refresh at a time, shared by every caller.
export function refreshSession() {
  refreshing ??= send("auth/refresh", { method: "POST" })
    .then(setSession, error => { if (error.status !== 0) setSession(null); })
    .finally(() => { refreshing = null; });
  return refreshing;
}

async function send(path, { method = "GET", body, token } = {}) {
  const headers = {};
  if (body !== undefined) headers["Content-Type"] = "application/json";
  if (token) headers.Authorization = `Bearer ${token}`;

  let response;
  try {
    response = await fetch(`/api/${path}`, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  } catch {
    throw new ApiError(0, "We could not reach the server. Check your connection and try again.");
  }

  const text = await response.text();
  const isJson = response.headers.get("Content-Type")?.includes("json");
  const data = text && isJson ? JSON.parse(text) : null;
  if (response.ok) return data;

  const fields = {};
  for (const [key, messages] of Object.entries(data?.errors ?? {}))
    fields[key.charAt(0).toLowerCase() + key.slice(1)] = messages[0];
  const message = Object.values(fields)[0] ?? data?.detail ?? "Something went wrong. Please try again.";
  throw new ApiError(response.status, message, fields);
}

export async function api(path, options = {}) {
  if (session && new Date(session.expiresAtUtc) - Date.now() < 30_000) await refreshSession();
  try {
    return await send(path, { ...options, token: session?.accessToken });
  } catch (error) {
    if (error.status !== 401 || !session) throw error;
    await refreshSession();
    if (!session) throw new ApiError(401, "Your session has ended. Please log in again.");
    return send(path, { ...options, token: session.accessToken });
  }
}

export async function signIn(path, body) {
  setSession(await api(path, { method: "POST", body }));
}

export async function signOut() {
  await send("auth/logout", { method: "POST" });
  setSession(null);
}

export const ready = refreshSession();
export const settings = send("settings");
// A page that never reads the settings should not report an unhandled error.
settings.catch(() => {});
