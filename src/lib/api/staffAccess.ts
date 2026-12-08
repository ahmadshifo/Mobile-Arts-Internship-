const storageKey = "mobibox.staffToken";
let currentToken: string | null = null;

export const staffAccessError = "StaffAccessError";

export function saveStaffToken(token: string) {
  currentToken = token.trim();
  try {
    sessionStorage.setItem(storageKey, currentToken);
  } catch {
    // The token remains available until this page reloads.
  }
}

export function staffHeaders(): Headers {
  let token = currentToken;
  try {
    token ??= sessionStorage.getItem(storageKey);
  } catch {
    // Session storage can be disabled in the browser.
  }

  if (!token) throw staffError("Enter a staff access token to continue.");
  if (/[^!-~]/.test(token)) throw staffError("Enter a valid staff access token to continue.");
  return new Headers({ Authorization: `Bearer ${token}` });
}

export function staffError(message: string): Error {
  const error = new Error(message);
  error.name = staffAccessError;
  return error;
}
