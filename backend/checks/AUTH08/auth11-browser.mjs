import assert from "node:assert/strict";

export async function checkUsers({ page, api, origin, signIn, signOut, adminPassword, password }) {
  const adminEmail = "bootstrap@example.test";
  const email = "directory-user@example.test";
  const initialPassword = password + "Directory3";
  const newPassword = password + "NewDirectory4";
  const directoryApi = api + "/api/users";
  const login = page.getByRole("heading", { name: "Staff sign in" });
  const directory = page.getByRole("table", { name: "Staff accounts" });
  const nav = page.getByRole("navigation", { name: "Main navigation" });
  const usersLink = nav.getByRole("link", { name: "Users", exact: true });
  const row = (address) => directory.getByRole("row").filter({ has: page.getByText(address, { exact: true }) });
  const createdRow = row(email);
  const create = page.getByRole("button", { name: "Create user", exact: true });
  const form = page.getByRole("dialog", { name: "Create user" });
  const initial = form.getByLabel("Initial password", { exact: true });
  const submitCreate = form.getByRole("button", { name: "Create user", exact: true });
  const manage = createdRow.getByRole("button", { name: "Manage " + email });
  const confirm = page.getByRole("alertdialog");
  const waitForApi = (method, url) => page.waitForResponse((r) =>
    r.url() === url && r.request().method() === method && r.status() !== 401);
  const fitsPhone = () => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth);
  const assertPasswordCleared = async () => {
    assert.equal(await initial.evaluate((input) => input.value === "" && input.type === "password"), true,
      "The create dialog retained its previous password or visibility.");
  };

  async function holdDirectoryRequest(method) {
    let release;
    let count = 0;
    const held = new Promise((resolve) => { release = resolve; });
    const pause = async (route) => {
      if (route.request().method() === method) {
        count++;
        await held;
      }
      await route.continue();
    };
    await page.route(directoryApi, pause);
    return {
      count: () => count,
      finish: async () => { release(); await page.unroute(directoryApi, pause); },
    };
  }

  const chooseRole = async (scope, label, role) => {
    await scope.getByRole("combobox", { name: label, exact: true }).click();
    await page.getByRole("option", { name: role, exact: true }).click();
  };
  const manageWith = async (label) => {
    await manage.click();
    await page.getByRole("menuitem", { name: label, exact: true }).click();
    await confirm.waitFor();
  };
  const startAtDirectory = async () => {
    await page.goto(origin + "/users");
    await login.waitFor();
  };
  const adminDirectory = async () => {
    await startAtDirectory();
    await signIn(adminEmail, adminPassword, 200);
    await directory.waitFor();
  };
  const logOut = async () => {
    const reply = waitForApi("POST", api + "/api/auth/logout");
    await signOut();
    assert.equal((await reply).status(), 204);
    await login.waitFor();
  };
  const assertNoDirectory = async (role) => {
    await page.getByRole("button", { name: new RegExp(role + ", account menu$") }).waitFor();
    assert.equal(await usersLink.count(), 0, role + " saw the Users link.");
    await page.goto(origin + "/users");
    await page.waitForURL(origin + "/forbidden");
    await page.getByRole("heading", { name: "Access denied" }).waitFor();
    assert.equal(await directory.count(), 0, role + " saw the directory on a direct load.");
    await page.getByRole("link", { name: "Back to Services" }).click();
    await nav.waitFor();
  };

  await page.setViewportSize({ width: 390, height: 844 });
  await logOut();
  await startAtDirectory();
  assert.equal(new URL(page.url()).searchParams.get("returnUrl"), "/users");
  const unavailable = (route) => route.request().method() === "GET" ? route.abort() : route.continue();
  await page.route(directoryApi, unavailable);
  await signIn(adminEmail, adminPassword, 200);
  await page.waitForURL(origin + "/users");
  await page.getByRole("heading", { name: "Unable to load users" }).waitFor();
  await usersLink.waitFor();
  await page.unroute(directoryApi, unavailable);
  // A signed-in Admin normally makes this list non-empty. Exercise the empty view with a read fixture.
  const empty = (route) => route.request().method() === "GET" ? route.fulfill({
    json: [], headers: { "Access-Control-Allow-Origin": origin, "Access-Control-Allow-Credentials": "true" },
  }) : route.continue();
  await page.route(directoryApi, empty);
  await page.getByRole("button", { name: "Retry", exact: true }).click();
  await page.getByText("No staff accounts found.", { exact: true }).waitFor();
  await page.unroute(directoryApi, empty);
  const heldList = await holdDirectoryRequest("GET");
  try {
    await page.reload({ waitUntil: "domcontentloaded" });
    await page.getByText("Loading staff accounts…", { exact: true }).waitFor();
    assert.equal(await directory.count(), 0, "Directory data was visible during loading.");
  } finally {
    await heldList.finish();
  }
  await directory.waitFor();
  await row(adminEmail).getByText("Your account", { exact: true }).waitFor();
  assert.equal(await row(adminEmail).getByRole("button").count(), 0, "The Admin could manage their own row.");
  assert.equal(await fitsPhone(), true, "The staff list overflowed the phone viewport.");
  console.log("PASS Admin deep link, loading, list error and retry, empty view and protected self-actions.");

  await create.focus();
  await page.keyboard.press("Enter");
  await form.waitFor();
  await form.getByText(/must change their initial password/).waitFor();
  assert.equal(await fitsPhone(), true, "The Create user dialog overflowed the phone viewport.");
  await initial.fill(initialPassword);
  await form.getByRole("button", { name: "Show initial password" }).click();
  await page.keyboard.press("Escape");
  await form.waitFor({ state: "hidden" });
  assert.equal(await create.evaluate((button) => button === document.activeElement), true, "Cancel failed to restore trigger focus.");
  await create.click();
  await assertPasswordCleared();
  await submitCreate.click();
  await form.getByText("Enter the full name.", { exact: true }).waitFor();
  await form.getByText("Choose a role.", { exact: true }).waitFor();
  await form.getByLabel("Full name", { exact: true }).fill("Directory Review User");
  const emailField = form.getByLabel("Email", { exact: true });
  await emailField.fill(adminEmail);
  await initial.fill(initialPassword);
  await chooseRole(form, "Role", "Editor");
  const duplicate = waitForApi("POST", directoryApi);
  await submitCreate.click();
  assert.equal((await duplicate).status(), 409, "Creating a duplicate account did not return 409.");
  await form.getByRole("alert").filter({ hasText: "A staff account with that email already exists." }).waitFor();

  await emailField.fill(email);
  const heldCreate = await holdDirectoryRequest("POST");
  const posted = waitForApi("POST", directoryApi);
  try {
    await submitCreate.click();
    const saving = form.getByRole("button", { name: "Creating…", exact: true });
    await saving.waitFor();
    assert.equal(await saving.isDisabled(), true, "Create allowed a repeat submission.");
  } finally {
    await heldCreate.finish();
  }
  const created = await posted;
  assert.equal(created.status(), 201);
  assert.equal(heldCreate.count(), 1);
  const account = await created.json();
  await form.waitFor({ state: "hidden" });
  await createdRow.getByText("Never signed in", { exact: true }).first().waitFor();
  await createdRow.getByText("Password change required", { exact: true }).first().waitFor();
  await create.click();
  await assertPasswordCleared();
  await form.getByRole("button", { name: "Cancel", exact: true }).click();
  console.log("PASS keyboard Create dialog, validation, real duplicate error, one pending submission and password clearing.");

  await logOut();
  await startAtDirectory();
  await signIn(email, initialPassword, 200);
  await page.getByRole("heading", { name: "Password change required" }).waitFor();
  await page.goto(origin + "/users");
  await page.getByRole("heading", { name: "Password change required" }).waitFor();
  assert.equal(await directory.count(), 0, "Restricted staff saw the directory.");
  await page.getByLabel("Current password", { exact: true }).fill(initialPassword);
  await page.getByLabel("New password", { exact: true }).fill(newPassword);
  await page.getByLabel("Confirm new password", { exact: true }).fill(newPassword);
  const passwordChanged = waitForApi("POST", api + "/api/auth/change-password");
  await page.getByRole("button", { name: "Change password", exact: true }).click();
  assert.equal((await passwordChanged).status(), 204);
  await login.waitFor();
  await signIn(email, newPassword, 200);
  await page.waitForURL(origin + "/services");
  await assertNoDirectory("Editor");
  await logOut();
  await adminDirectory();
  const lastLogin = createdRow.locator("time").first();
  await lastLogin.waitFor();
  assert.ok(Number.isFinite(Date.parse(await lastLogin.getAttribute("datetime"))));
  assert.equal(await createdRow.getByText("Password change required", { exact: true }).count(), 0);
  console.log("PASS browser-created staff completed the initial password change, recorded last login and stayed outside the Admin directory.");

  await manage.focus();
  await page.keyboard.press("Enter");
  await page.getByRole("menuitem", { name: "Change role", exact: true }).press("Enter");
  await confirm.getByRole("heading", { name: "Change role", exact: true }).waitFor();
  const saveRole = confirm.getByRole("button", { name: "Save role" });
  assert.equal(await saveRole.isDisabled(), true);
  await chooseRole(confirm, "New role", "Viewer");
  const roleChanged = waitForApi("PUT", directoryApi + "/" + account.id + "/role");
  await saveRole.click();
  assert.equal((await roleChanged).status(), 200);
  await confirm.waitFor({ state: "hidden" });
  await createdRow.getByText("Viewer", { exact: true }).first().waitFor();

  await manageWith("Disable account");
  await confirm.getByRole("button", { name: "Cancel", exact: true }).click();
  await confirm.waitFor({ state: "hidden" });
  await createdRow.getByText("Enabled", { exact: true }).first().waitFor();
  await manageWith("Disable account");
  const disabled = waitForApi("PATCH", directoryApi + "/" + account.id + "/status");
  await confirm.getByRole("button", { name: "Disable account", exact: true }).click();
  assert.equal((await disabled).status(), 200);
  await confirm.waitFor({ state: "hidden" });
  await page.reload();
  await createdRow.getByText("Viewer", { exact: true }).first().waitFor();
  await createdRow.getByText("Disabled", { exact: true }).first().waitFor();
  await logOut();
  await signIn(email, newPassword, 401);
  await page.getByRole("alert").filter({ hasText: /^Invalid email or password\.$/ }).waitFor();
  await adminDirectory();
  await manageWith("Enable account");
  const enabled = waitForApi("PATCH", directoryApi + "/" + account.id + "/status");
  await confirm.getByRole("button", { name: "Enable account", exact: true }).click();
  assert.equal((await enabled).status(), 200);
  await confirm.waitFor({ state: "hidden" });
  await page.reload();
  await createdRow.getByText("Enabled", { exact: true }).first().waitFor();
  await logOut();
  await signIn(email, newPassword, 200);
  await assertNoDirectory("Viewer");
  console.log("PASS keyboard role confirmation, disable/re-enable, persisted changes on reload and Viewer route denial.");
  console.log("AUTH-11 browser checks passed.");
}
