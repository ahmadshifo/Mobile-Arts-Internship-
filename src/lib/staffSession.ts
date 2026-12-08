import { hasStaffPermission, type StaffPermission } from "@/lib/staffPermissions";
import type { StaffUser } from "@/store/slices/authSlice";

export const staffSignOutKey = "mobibox.staffSignedOut";
const staffPages: [RegExp, StaffPermission][] = [
  [/^\/services\/?$/, "CanViewServices"],
  [/^\/services\/(?:new|[^/]+\/edit)\/?$/, "CanEditServices"],
  [/^\/subscribers(?:\/[^/]+)?\/?$/, "CanViewSubscribers"],
  [/^\/users\/?$/, "CanManageUsers"],
];

function permissionForStaffPage(pathname: string) {
  return staffPages.find(([path]) => path.test(pathname))?.[1];
}

// This marker carries only sign-out intent, including when a tab closes before
// the logout response. Staff credentials stay in Redux memory and the API cookie.
export function staffSignOutRequested() {
  try { return window.localStorage.getItem(staffSignOutKey) === "1"; }
  catch { return false; }
}

export function recordStaffSignOut(signedOut: boolean) {
  try {
    if (signedOut) window.localStorage.setItem(staffSignOutKey, "1");
    else window.localStorage.removeItem(staffSignOutKey);
  } catch {
    // The server still revokes the session when browser storage is unavailable.
  }
}

export function removeLegacyStaffToken() {
  try { window.sessionStorage.removeItem("mobibox.staffToken"); } catch {}
  try { window.localStorage.removeItem("mobibox.staffToken"); } catch {}
}

export function isStaffPath(pathname: string) {
  return ["/services", "/subscribers", "/users"]
    .some((path) => pathname === path || pathname.startsWith(path + "/"));
}

export function safeStaffReturnUrl(value: string | null) {
  if (!value?.startsWith("/") || value.startsWith("//") || value.includes("\\")
    || [...value].some((character) => character < " " || character.charCodeAt(0) === 127)) return "/services";

  const url = new URL(value, "https://mobibox.example");
  return permissionForStaffPage(url.pathname) && url.origin === "https://mobibox.example"
    ? url.pathname + url.search + url.hash
    : "/services";
}

export function canOpenStaffPage(pathname: string, user: StaffUser | null) {
  const permission = permissionForStaffPage(pathname);
  return permission !== undefined && hasStaffPermission(user, permission);
}

export function authorizedStaffReturnUrl(value: string, user: StaffUser) {
  const returnUrl = safeStaffReturnUrl(value);
  const pathname = returnUrl.split(/[?#]/, 1)[0];
  return canOpenStaffPage(pathname, user) ? returnUrl : "/services";
}

export function staffLoginUrl(returnUrl: string) {
  return "/login?" + new URLSearchParams({ returnUrl: safeStaffReturnUrl(returnUrl) });
}

export function staffChangePasswordUrl(returnUrl: string) {
  return "/change-password?" + new URLSearchParams({ returnUrl: safeStaffReturnUrl(returnUrl) });
}
