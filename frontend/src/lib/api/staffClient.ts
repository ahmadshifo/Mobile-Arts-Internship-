import { dotnetApiUrl } from "./urls";

export type StaffRequest = <T>(
  path: string,
  read: (response: Response) => Promise<T>,
  init?: RequestInit,
) => Promise<T>;

export class StaffApiError extends Error {
  constructor(readonly status: number, message: string) {
    super(message);
    this.name = "StaffApiError";
  }
}

// All staff API requests use the configured origin and API path. Redirects cannot
// carry the staff request to a different endpoint.
export function sendStaffRequest(path: string, init: RequestInit = {}, token?: string | null) {
  const base = dotnetApiUrl === "/api"
    ? new URL("/api/", window.location.origin)
    : new URL(dotnetApiUrl + "/");
  const local = ["localhost", "127.0.0.1", "[::1]"].includes(base.hostname);
  const url = new URL(path, base);
  if ((base.protocol !== "https:" && !(local && base.protocol === "http:"))
    || base.username || base.password || base.search || base.hash
    || url.origin !== base.origin || !url.pathname.startsWith(base.pathname)
    || url.username || url.password) {
    throw new Error("The staff API address is invalid.");
  }

  const headers = new Headers(init.headers);
  headers.delete("Authorization");
  if (token) headers.set("Authorization", `Bearer ${token}`);
  return fetch(url, {
    ...init, headers, credentials: "include", redirect: "error", cache: "no-store",
  });
}

export async function requireStaffSuccess(response: Response): Promise<void> {
  if (response.ok) return;
  if (response.status === 403) {
    throw new StaffApiError(403, "You do not have permission to perform this action.");
  }

  const problem: { title?: string; detail?: string; errors?: Record<string, string[]> } | null =
    response.status < 500 && response.headers.get("content-type")?.includes("json")
      ? await response.json().catch(() => null)
      : null;
  const validation = Object.entries(problem?.errors ?? {}).flatMap(([field, messages]) =>
    messages.map((message) => field ? `${field}: ${message}` : message),
  ).join(" ");
  throw new StaffApiError(response.status, validation || problem?.detail || problem?.title
    || `The .NET API returned HTTP ${response.status}.`);
}

export async function readStaffJson<T>(response: Response): Promise<T> {
  await requireStaffSuccess(response);
  return response.json();
}

export function createStaffSessionRequests() {
  let cookieWrites: Promise<unknown> = Promise.resolve();
  let pendingRefresh: { generation: number; result: Promise<boolean> } | undefined;

  // The browser applies Set-Cookie even when a response is stale to Redux.
  // Finish an earlier login or rotation before sending a logout or another login.
  function serialize<T>(operation: () => Promise<T>): Promise<T> {
    const result = cookieWrites.then(operation, operation);
    cookieWrites = result;
    return result;
  }

  function refresh(generation: number, operation: () => Promise<boolean>) {
    if (pendingRefresh?.generation === generation) return pendingRefresh.result;
    const result = serialize(operation).finally(() => {
      if (pendingRefresh?.result === result) pendingRefresh = undefined;
    });
    pendingRefresh = { generation, result };
    return result;
  }

  return { serialize, refresh };
}

export type StaffSessionRequests = ReturnType<typeof createStaffSessionRequests>;
