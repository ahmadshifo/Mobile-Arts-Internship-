import assert from "node:assert/strict";

export async function checkPermissions({
  page, context, api, origin, signIn, signOut, expires, adminToken, adminPassword,
  serviceId, deleteServiceId, paidId, starterId, firstLoginStaffId,
}) {
  const serviceName = "Permissions Check Service";
  const deleteName = "Permissions Delete Service";
  const servicePath = "/services/" + serviceId;
  const staffNav = page.getByRole("navigation", { name: "Main navigation" });
  const serviceTable = page.getByRole("table", { name: "Services", exact: true });
  const row = serviceTable.getByRole("row").filter({ hasText: serviceName });
  const create = page.getByRole("link", { name: "Create service", exact: true });
  const edit = row.getByRole("link", { name: "Edit " + serviceName });
  const remove = row.getByRole("button", { name: "Delete " + serviceName });
  const toggle = row.getByRole("switch", { name: "Active status for " + serviceName });
  const unsubscribe = page.getByRole("button", { name: "Unsubscribe", exact: true });
  const confirmation = page.getByRole("alertdialog");
  const refund = confirmation.getByRole("checkbox", { name: /Refund the last charge/ });
  const statusPath = api + "/api" + servicePath + "/status";
  const waitForApi = (method, url, status) => page.waitForResponse((reply) =>
    reply.url() === url && reply.request().method() === method && (status === undefined || reply.status() === status));

  async function openPaidFromList() {
    await staffNav.getByRole("link", { name: "Subscribers", exact: true }).click();
    const subscribers = page.getByRole("table", { name: "Subscribers", exact: true });
    await subscribers.waitFor();
    await page.getByRole("combobox", { name: "Filter by service" }).click();
    await page.getByRole("option", { name: serviceName, exact: true }).click();
    await subscribers.getByRole("link", { name: new RegExp("View .*, " + serviceName + "$") }).click();
    await page.waitForURL(origin + "/subscribers/" + paidId);
    await page.getByText("Charge history", { exact: true }).waitFor();
  }

  await page.setViewportSize({ width: 1280, height: 800 });
  await staffNav.getByRole("link", { name: "Services", exact: true }).click();
  await row.waitFor();
  await create.waitFor();
  await edit.waitFor();
  await toggle.waitFor();
  assert.equal(await remove.count(), 0, "An Editor saw Delete in the list.");
  await page.goto(origin + "/services/new");
  await page.getByRole("button", { name: "Save service" }).waitFor();
  await page.goto(origin + servicePath + "/edit");
  const saveEdit = page.getByRole("button", { name: "Save changes" });
  await saveEdit.waitFor();
  assert.equal(await page.getByRole("button", { name: "Delete service", exact: true }).count(), 0,
    "An Editor saw Delete on the edit page.");
  await page.getByLabel("Content provider").fill("Permissions browser edit");
  const updated = waitForApi("PUT", api + "/api" + servicePath);
  await saveEdit.click();
  assert.equal((await updated).status(), 200, "An Editor could not save the service.");
  await page.getByText("Your last save completed successfully.").waitFor();
  await openPaidFromList();
  assert.equal(await unsubscribe.count(), 0, "An Editor saw an unsubscribe or refund action.");
  console.log("PASS Editor list, create/edit/status controls, direct editor routes and read-only Subscribers.");

  const refreshed = waitForApi("POST", api + "/api/auth/refresh", 200);
  await page.goto(origin + "/services");
  const editorSession = await (await refreshed).json();
  await toggle.waitFor();
  const paused = waitForApi("PATCH", statusPath);
  await toggle.click();
  const saved = await paused;
  assert.equal(saved.status(), 200, "An Editor could not change status.");
  assert.equal((await saved.json()).status, "Paused");
  await row.getByText("Paused", { exact: true }).waitFor();

  const roleChanged = await context.request.put(api + "/api/users/" + firstLoginStaffId + "/role", {
    headers: { Authorization: "Bearer " + adminToken }, data: { role: "Viewer" },
  });
  assert.equal(roleChanged.status(), 200);
  await expires(editorSession);
  const expiredWrite = waitForApi("PATCH", statusPath, 401);
  const deniedWrite = waitForApi("PATCH", statusPath, 403);
  await toggle.click();
  await expiredWrite;
  await deniedWrite;
  await page.getByText("You do not have permission to perform this action.", { exact: true }).first().waitFor();
  await page.getByRole("button", { name: /Viewer, account menu/ }).waitFor();
  await toggle.waitFor({ state: "hidden" });
  await row.getByText("Paused", { exact: true }).waitFor();
  assert.equal(await create.count() + await edit.count() + await remove.count(), 0, "A Viewer saw catalog write actions.");
  assert.equal(await serviceTable.getByRole("columnheader", { name: "Actions" }).count(), 0);
  console.log("PASS a stale Editor status control received a real 403 after refresh, reported the denial and kept the saved status.");

  await page.setViewportSize({ width: 390, height: 844 });
  const search = page.getByRole("searchbox", { name: "Search services" });
  await search.fill("No matching permission fixture");
  await page.getByText("No matching services", { exact: true }).waitFor();
  assert.equal(await create.count(), 0);
  await search.fill(serviceName);
  await row.waitFor();
  assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
  await openPaidFromList();
  assert.equal(await unsubscribe.count(), 0, "A Viewer saw an unsubscribe or refund action.");
  for (const path of ["/services/new", servicePath + "/edit"]) {
    await page.goto(origin + path);
    await page.waitForURL(origin + "/forbidden");
    await page.getByRole("heading", { name: "Access denied" }).waitFor();
  }
  await page.getByRole("link", { name: "Back to Services" }).click();
  await staffNav.waitFor();
  console.log("PASS Viewer status text and filters at phone width, read-only Subscribers, and forbidden direct create and edit.");

  await signOut();
  await page.getByRole("heading", { name: "Staff sign in" }).waitFor();
  await signIn("bootstrap@example.test", adminPassword, 200);
  await staffNav.waitFor();
  await page.setViewportSize({ width: 1280, height: 800 });
  await row.waitFor();
  await create.waitFor();
  await edit.waitFor();
  await toggle.waitFor();
  await remove.waitFor();
  await remove.click();
  await confirmation.getByRole("heading", { name: "Delete service?" }).waitFor();
  await confirmation.getByRole("button", { name: "Cancel" }).click();
  await page.goto(origin + "/services/new");
  await page.getByRole("button", { name: "Save service" }).waitFor();
  await page.goto(origin + "/services/" + deleteServiceId + "/edit");
  await page.getByRole("heading", { name: deleteName, level: 1, exact: true }).waitFor();
  await page.getByRole("button", { name: "Delete service", exact: true }).click();
  const confirmDelete = confirmation.getByRole("button", { name: "Delete service", exact: true });
  assert.equal(await confirmDelete.isDisabled(), true, "Delete did not require confirmation.");
  await confirmation.getByLabel("Type DELETE to confirm").fill("DELETE");
  const deleted = waitForApi("DELETE", api + "/api/services/" + deleteServiceId);
  await confirmDelete.click();
  assert.equal((await deleted).status(), 204, "An Admin could not delete through the confirmation.");
  await page.getByRole("heading", { name: "Service deleted", level: 1, exact: true }).waitFor();

  await page.goto(origin + "/subscribers/" + starterId);
  await unsubscribe.click();
  await confirmation.getByRole("heading", { name: "Unsubscribe this number?" }).waitFor();
  assert.equal(await refund.count(), 0, "A starter enrollment exposed a refund for an ineligible charge.");
  await confirmation.getByRole("button", { name: "Keep subscription" }).click();
  await openPaidFromList();
  await unsubscribe.click();
  await refund.check();
  await confirmation.getByRole("combobox", { name: "Reason" }).click();
  await page.getByRole("option", { name: "Customer request" }).click();
  const cancelled = waitForApi("POST", api + "/api/subscriptions/" + paidId + "/unsubscribe");
  await confirmation.getByRole("button", { name: "Unsubscribe", exact: true }).click();
  const reply = await cancelled;
  assert.equal(reply.status(), 200, "The Admin unsubscribe with refund failed.");
  const savedDetail = await reply.json();
  assert.equal(savedDetail.status, "Unsubscribed");
  assert.equal(savedDetail.totalPaid, 0);
  assert.equal(savedDetail.cancellation.refundedAmount, 1.25);
  await page.getByText("Subscriber unsubscribed.", { exact: true }).waitFor();
  await page.getByText("$1.25 refunded.", { exact: true }).waitFor();
  await page.getByText("Refunded", { exact: true }).waitFor();
  assert.equal(await unsubscribe.count(), 0, "A cancelled enrollment still offered cancellation.");
  console.log("PASS Admin catalog actions, delete confirmation, refund eligibility and saved cancellation and refund history.");
  console.log("AUTH-10 browser checks passed.");
}
