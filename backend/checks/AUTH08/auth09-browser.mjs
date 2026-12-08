import assert from "node:assert/strict";

export async function checkAccountScreens({ page, context, api, origin, editorEmail, restrictedEmail, password, signIn, signOut }) {
  const staffNav = page.getByRole("navigation", { name: "Main navigation" });
  const loginHeading = page.getByRole("heading", { name: "Staff sign in" });
  const requiredHeading = page.getByRole("heading", { name: "Password change required" });
  const genericError = page.getByRole("alert").filter({ hasText: /^Invalid email or password\.$/ });
  const guidance = page.getByText(/five failed sign-in attempts lock the account for 15 minutes.*contact an Admin/i);
  const loginPath = api + "/api/auth/login";
  const passwordPath = api + "/api/auth/change-password";
  const authReply = (path) => page.waitForResponse((r) => r.url() === path && r.request().method() === "POST");
  const refreshCookie = async () => (await context.cookies(passwordPath)).some((cookie) => cookie.name === "MobiBox.StaffRefresh");
  const savedDestination = () => new URL(page.url()).searchParams.get("returnUrl");
  const enterPasswords = async (current, next, confirmation = next) => {
    await page.getByLabel("Current password", { exact: true }).fill(current);
    await page.getByLabel("New password", { exact: true }).fill(next);
    await page.getByLabel("Confirm new password", { exact: true }).fill(confirmation);
  };
  const savePassword = async (status) => {
    const changed = authReply(passwordPath);
    await page.getByRole("button", { name: "Change password", exact: true }).click();
    assert.equal((await changed).status(), status, "Unexpected password-change status.");
  };
  const assertFitsPhone = async () => {
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true,
      "A staff account screen overflowed the phone viewport.");
  };

  await page.setViewportSize({ width: 390, height: 844 });
  const signedOut = authReply(api + "/api/auth/logout");
  await page.getByRole("button", { name: "Log out", exact: true }).click();
  assert.equal((await signedOut).status(), 204);
  await loginHeading.waitFor();
  assert.equal(await refreshCookie(), false, "Restricted logout left a refresh cookie.");
  await guidance.waitFor();
  await assertFitsPhone();

  const emailInput = page.getByLabel("Email", { exact: true });
  const loginPassword = page.getByLabel("Password", { exact: true });
  await emailInput.fill("invalid-email");
  await page.getByRole("button", { name: "Sign in", exact: true }).click();
  await page.getByText("Enter a valid email address.", { exact: true }).waitFor();
  await page.getByText("Enter your password.", { exact: true }).waitFor();
  await loginPassword.fill("synthetic");
  await loginPassword.focus();
  await page.keyboard.press("Tab");
  assert.equal(await page.getByRole("button", { name: "Show password" }).evaluate((button) =>
    button === document.activeElement), true, "The password toggle was skipped by Tab.");
  await page.keyboard.press("Enter");
  assert.equal(await loginPassword.getAttribute("type"), "text");
  await page.keyboard.press("Space");
  assert.equal(await loginPassword.getAttribute("type"), "password");

  let release;
  const held = new Promise((resolve) => { release = resolve; });
  const delayLogin = async (route) => {
    if (route.request().method() === "POST") await held;
    await route.continue();
  };
  await page.route(loginPath, delayLogin);
  const rejected = signIn("unknown@example.test", "synthetic", 401);
  try {
    const loading = page.getByRole("button", { name: "Signing in…" });
    await loading.waitFor();
    assert.equal(await loading.isDisabled(), true, "The login button allowed resubmission while loading.");
  } finally {
    release();
  }
  await rejected;
  await page.unroute(loginPath, delayLogin);
  await genericError.waitFor();
  await guidance.waitFor();
  console.log("PASS login validation, keyboard password visibility, loading, generic failure and uniform guidance at phone width.");

  const editorPage = "/services/new?source=review";
  await page.goto(origin + editorPage);
  await loginHeading.waitFor();
  assert.equal(savedDestination(), editorPage);
  await signIn(editorEmail, password, 200);
  await page.waitForURL(origin + "/services");
  await staffNav.waitFor();
  await page.goto(origin + "/login?returnUrl=%2Fsubscribers");
  await page.waitForURL(origin + "/services");
  await page.goto(origin + "/services/new");
  await page.waitForURL(origin + "/forbidden");
  await page.getByRole("heading", { name: "Access denied" }).waitFor();
  await assertFitsPhone();
  assert.equal(await staffNav.count(), 0, "A Viewer saw the service editor.");
  await page.getByRole("link", { name: "Back to Services" }).click();
  await staffNav.waitFor();
  console.log("PASS role-aware return URL, signed-in login redirect, forbidden route and Services link.");

  const menu = page.getByRole("button", { name: "Browser Staff, Viewer, account menu" });
  await menu.focus();
  await page.keyboard.press("Enter");
  const changeItem = page.getByRole("menuitem", { name: "Change password" });
  await changeItem.waitFor();
  await page.keyboard.press("Escape");
  await changeItem.waitFor({ state: "hidden" });
  assert.equal(await menu.evaluate((button) => button === document.activeElement), true, "Closing the account menu lost keyboard focus.");
  await page.keyboard.press("Enter");
  await changeItem.press("Enter");
  await page.getByRole("heading", { name: "Change password", exact: true }).waitFor();
  await assertFitsPhone();
  const regularPassword = password + "Regular2";
  await enterPasswords(password, regularPassword);
  await savePassword(204);
  await loginHeading.waitFor();
  assert.equal(await refreshCookie(), false, "A regular password change left a refresh cookie.");
  await signIn(editorEmail, regularPassword, 200);
  await staffNav.waitFor();
  await signOut();
  await loginHeading.waitFor();
  console.log("PASS keyboard account menu and regular change-password followed by fresh sign-in.");

  const pendingPath = "/subscribers/1?source=review#billing";
  await page.goto(origin + pendingPath);
  await loginHeading.waitFor();
  assert.equal(savedDestination(), pendingPath);
  await signIn(restrictedEmail, password, 200);
  await requiredHeading.waitFor();
  assert.equal(savedDestination(), pendingPath, "First login lost the pending destination.");
  await page.reload();
  await requiredHeading.waitFor();
  assert.equal(savedDestination(), pendingPath, "Reload lost the pending destination.");
  assert.equal(await staffNav.count(), 0, "Reload gave restricted staff access to the workspace.");
  await assertFitsPhone();

  const newPassword = password + "InitialChange2";
  await enterPasswords(password, "short", newPassword);
  await page.getByRole("button", { name: "Change password", exact: true }).click();
  await page.getByText("Use at least 8 characters.", { exact: true }).waitFor();
  await page.getByText("The new passwords must match.", { exact: true }).waitFor();
  await enterPasswords("wrong current", newPassword);
  await savePassword(400);
  await page.getByRole("alert").filter({ hasText: /currentPassword:/ }).waitFor();
  assert.equal(await refreshCookie(), true, "A failed password change cleared the restricted session.");
  await enterPasswords(password, newPassword);
  await savePassword(204);
  await loginHeading.waitFor();
  assert.equal(savedDestination(), pendingPath);
  assert.equal(await refreshCookie(), false, "A successful initial password change left a refresh cookie.");
  await page.reload();
  await loginHeading.waitFor();
  await signIn(restrictedEmail, password, 401);
  await genericError.waitFor();
  await signIn(restrictedEmail, newPassword, 200);
  await page.waitForURL(origin + pendingPath);
  await staffNav.waitFor();
  console.log("PASS required password change on reload, validation and 204 sign-out, old password rejection and preserved post-login destination.");
  console.log("AUTH-09 browser checks passed.");
}
