import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { cpSync, mkdirSync, mkdtempSync, readFileSync, realpathSync, rmSync } from "node:fs";
import { createRequire } from "node:module";
import { dirname, join, resolve } from "node:path";
import { setTimeout as delay } from "node:timers/promises";
import { checkAccountScreens } from "./auth09-browser.mjs";
import { checkPermissions } from "./auth10-browser.mjs";
import { checkUsers } from "./auth11-browser.mjs";

const { chromium } = createRequire(new URL("../AUTH05/package.json", import.meta.url))("playwright-core");
const { api, editorEmail, restrictedEmail, password, editorId, adminToken, adminPassword,
  serviceId, deleteServiceId, paidId, starterId, firstLoginStaffId } =
  JSON.parse(readFileSync(0, "utf8"));
const frontend = resolve("frontend");
const workDirectory = join(frontend, "coverage");
const origin = "http://localhost:3000";
const refreshPath = api + "/api/auth/refresh";
const next = join(frontend, "node_modules", "next", "dist", "bin", "next");
mkdirSync(workDirectory, { recursive: true });
const scratch = mkdtempSync(join(workDirectory, "auth08-"));
const env = { ...process.env, NEXT_PUBLIC_DOTNET_API_URL: api + "/api", NEXT_TELEMETRY_DISABLED: "1" };
let browser;
let server;
let stage = "build isolated frontend";
let refreshPaused;
let releaseRefresh;
let logs = "";

function nextProcess(args) {
  const child = spawn(process.execPath, [next, ...args], {
    cwd: scratch, env, windowsHide: true, stdio: ["ignore", "pipe", "pipe"],
  });
  for (const stream of [child.stdout, child.stderr])
    stream.on("data", (data) => { logs = (logs + data).slice(-5000); });
  return child;
}

async function serverPort(child) {
  for (let attempt = 0; attempt < 150; attempt++) {
    const port = logs.match(/http:\/\/(?:localhost|127\.0\.0\.1):(\d+)/)?.[1];
    if (port && logs.includes("Ready")) return port;
    if (child.exitCode !== null) break;
    await delay(200);
  }
  throw new Error("The isolated Next.js server did not start.");
}

function pauseRefresh(page) {
  let release;
  refreshPaused = new Promise((resolve) => { release = resolve; });
  releaseRefresh = release;
  return {
    started: page.waitForRequest((request) => request.url() === refreshPath && request.method() === "POST"),
    release,
  };
}

async function expires(session) {
  await delay(Math.max(0, Date.parse(session.expiresAt) - Date.now()) + 150);
}

try {
  for (const entry of ["src", "public", "package.json", "next.config.ts", "tsconfig.json"])
    cpSync(join(frontend, entry), join(scratch, entry), { recursive: true });
  const [buildExit] = await once(nextProcess(["build"]), "exit");
  assert.equal(buildExit, 0, "Isolated frontend build failed.");
  stage = "start isolated frontend";
  logs = "";
  server = nextProcess(["start", "--hostname", "127.0.0.1", "--port", "0"]);
  const port = await serverPort(server);
  stage = "launch browser";
  browser = await chromium.launch({
    channel: process.env.MOBIBOX_BROWSER_CHANNEL || "msedge",
    headless: true,
    args: ["--host-resolver-rules=MAP localhost:3000 127.0.0.1:" + port],
  });
  const context = await browser.newContext();
  await context.addInitScript(() => {
    if (!sessionStorage.getItem("auth08LegacyFixture")) {
      sessionStorage.setItem("mobibox.staffToken", "old-development-token");
      sessionStorage.setItem("auth08LegacyFixture", "1");
    }
  });
  const page = await context.newPage();
  page.setDefaultTimeout(15000);
  let refreshCalls = 0;
  const replies = [];
  page.on("response", (reply) => {
    if (reply.url().startsWith(api + "/") && reply.request().method() !== "OPTIONS") {
      replies.push({ path: new URL(reply.url()).pathname, status: reply.status() });
    }
  });
  await page.route(refreshPath, async (route) => {
    if (route.request().method() === "POST") {
      refreshCalls++;
      if (refreshPaused) {
        const pause = refreshPaused;
        refreshPaused = undefined;
        await pause;
      }
    }
    await route.continue();
  });

  const staffNav = page.getByRole("navigation", { name: "Main navigation" });
  const staffSignIn = page.getByRole("heading", { name: "Staff sign in" });
  const signIn = async (email, secret, status) => {
    const response = page.waitForResponse((r) => r.url() === api + "/api/auth/login" && r.request().method() === "POST");
    await page.getByLabel("Email", { exact: true }).fill(email);
    await page.getByLabel("Password", { exact: true }).fill(secret);
    await page.getByRole("button", { name: "Sign in", exact: true }).click();
    const login = await response;
    assert.equal(login.status(), status, "Unexpected login response status.");
    return login.json();
  };
  const signOut = async () => {
    await page.getByRole("button", { name: /account menu/ }).click();
    await page.getByRole("menuitem", { name: "Log out" }).click();
  };
  const checkCredentialStorage = async (session) => {
    const cookie = (await context.cookies(refreshPath)).find((item) => item.name === "MobiBox.StaffRefresh");
    assert.ok(cookie?.httpOnly && cookie.secure, "The browser refresh credential was not a Secure HttpOnly cookie.");
    const credentials = [session.accessToken, cookie.value];
    const credentialsInStorage = await page.evaluate((values) =>
      [localStorage, sessionStorage].some((storage) => storage.getItem("mobibox.staffToken") !== null
        || Object.values(storage).some((entry) => values.some((value) => entry.includes(value)))), credentials);
    assert.equal(credentialsInStorage, false, "A staff credential remained in localStorage or sessionStorage.");
  };

  stage = "public Checkout stays independent";
  await page.goto(origin + "/checkout/mobile-number");
  await page.getByRole("button", { name: "Send code" }).waitFor();
  assert.equal(refreshCalls, 0, "Checkout tried to restore a staff session.");

  stage = "signed-out deep link waits for refresh";
  const edit = "/services/1/edit?view=details";
  const blockedBoot = pauseRefresh(page);
  await page.goto(origin + edit, { waitUntil: "domcontentloaded" });
  await blockedBoot.started;
  assert.equal(await staffNav.count(), 0, "Staff navigation rendered during bootstrap.");
  assert.equal(await page.getByText("Checking your staff session…").isVisible(), true);
  blockedBoot.release();
  await staffSignIn.waitFor();
  assert.equal(new URL(page.url()).searchParams.get("returnUrl"), edit, "The deep link was lost.");
  const bootstrapCalls = refreshCalls;
  await signIn(editorEmail, "invalid synthetic password", 401);
  await page.getByRole("alert").filter({ hasText: "Invalid email or password." }).waitFor();
  assert.equal(refreshCalls, bootstrapCalls, "A login failure retried refresh.");

  stage = "login, memory-only storage and role change";
  const first = await signIn(editorEmail, password, 200);
  await page.waitForURL(origin + edit);
  await staffNav.waitFor();
  await checkCredentialStorage(first);
  const roleChanged = await context.request.put(api + "/api/users/" + editorId + "/role", {
    headers: { Authorization: "Bearer " + adminToken }, data: { role: "Viewer" },
  });
  assert.equal(roleChanged.status(), 200, "The synthetic staff role could not change.");

  stage = "expired parallel requests share one refresh";
  await expires(first);
  const priorReplies = replies.length;
  const beforeRenewal = refreshCalls;
  const expiredRefresh = pauseRefresh(page);
  await staffNav.getByRole("link", { name: "Services" }).click();
  await expiredRefresh.started;
  // Both original requests can finish with the old bearer while refresh is held.
  for (let attempt = 0; attempt < 100; attempt++) {
    if (replies.slice(priorReplies).filter((r) => r.status === 401).length >= 2) break;
    await delay(25);
  }
  for (const path of ["/api/services", "/api/operators"]) {
    assert.ok(replies.slice(priorReplies).some((r) => r.path === path && r.status === 401));
  }
  const rotated = page.waitForResponse((r) => r.url() === refreshPath && r.status() === 200);
  expiredRefresh.release();
  assert.equal((await (await rotated).json()).user.role, "Viewer", "Refresh returned the old role.");
  await page.getByText("CloudPlay Games", { exact: true }).first().waitFor();
  await page.getByText("Viewer", { exact: true }).waitFor();
  assert.equal(refreshCalls - beforeRenewal, 1, "Concurrent 401s caused duplicate refreshes.");
  for (const path of ["/api/services", "/api/operators"]) {
    assert.deepEqual(replies.slice(priorReplies).filter((r) => r.path === path).map((r) => r.status), [401, 200]);
  }
  console.log("PASS real browser bootstrap, safe deep link, in-memory access, one refresh for parallel 401s and the current role.");

  stage = "the refreshed Viewer role shows the read-only catalog";
  assert.equal(await page.getByRole("switch", { name: "Active status for CloudPlay Games" }).count(), 0);

  stage = "Subscribers uses the staff session";
  await staffNav.getByRole("link", { name: "Subscribers" }).click();
  const enrollment = page.getByRole("link", { name: /^View .*?,/ }).first();
  await enrollment.waitFor();
  const detailPath = await enrollment.getAttribute("href");
  const enrollmentReply = page.waitForResponse((r) => r.url() === api + "/api" + detailPath.replace("/subscribers/", "/subscriptions/"));
  await enrollment.click();
  assert.equal((await enrollmentReply).status(), 200, "The enrollment detail did not use the staff session.");
  await staffNav.getByRole("link", { name: "Services" }).click();

  stage = "reload restores the staff session";
  const reloadRefresh = pauseRefresh(page);
  await page.reload({ waitUntil: "domcontentloaded" });
  await reloadRefresh.started;
  assert.equal(await staffNav.count(), 0, "Staff navigation flashed during reload.");
  const restoredReply = page.waitForResponse((r) => r.url() === refreshPath && r.status() === 200);
  reloadRefresh.release();
  const restored = await (await restoredReply).json();
  await staffNav.waitFor();
  await page.getByText("CloudPlay Games", { exact: true }).first().waitFor();
  await checkCredentialStorage(restored);

  stage = "sign out while an expired access token is renewing";
  await expires(restored);
  const overlapping = pauseRefresh(page);
  await staffNav.getByRole("link", { name: "Subscribers" }).click();
  await overlapping.started;
  const logoutReply = page.waitForResponse((r) => r.url() === api + "/api/auth/logout" && r.status() === 204);
  await signOut();
  await staffSignIn.waitFor();
  overlapping.release();
  await logoutReply;
  const cookie = (await context.cookies(api + "/api/auth/refresh")).find((c) => c.name === "MobiBox.StaffRefresh");
  assert.equal(Boolean(cookie), false, "A cookie remained after logout.");
  await page.goBack({ waitUntil: "domcontentloaded" });
  await staffSignIn.waitFor();
  await page.reload();
  await staffSignIn.waitFor();
  assert.equal(await staffNav.count(), 0, "Back or reload restored protected content after logout.");
  console.log("PASS browser reload, logout during refresh, cookie clearing and a signed-out Back and reload.");

  stage = "terminal renewal failure";
  const another = await signIn(editorEmail, password, 200);
  await staffNav.waitFor();
  await context.clearCookies({ name: "MobiBox.StaffRefresh" });
  await expires(another);
  const nextRoute = page.url().includes("/subscribers") ? "Services" : "Subscribers";
  await staffNav.getByRole("link", { name: nextRoute }).click();
  await staffSignIn.waitFor();
  await page.getByText("Your staff session has expired. Sign in again.").waitFor();
  console.log("PASS a terminal refresh failure returns to sign-in.");

  stage = "failed server logout stays signed out locally";
  await signIn(editorEmail, password, 200);
  await staffNav.waitFor();
  const logoutPath = api + "/api/auth/logout";
  const offline = (route) => route.abort();
  await page.route(logoutPath, offline);
  await signOut();
  await page.getByText(/Could not confirm server sign-out/).waitFor();
  assert.ok((await context.cookies(refreshPath)).some((c) => c.name === "MobiBox.StaffRefresh"),
    "The offline check requires a cookie the server could not clear.");
  const beforeOfflineReload = refreshCalls;
  await page.reload();
  await staffSignIn.waitFor();
  await page.getByRole("button", { name: "Sign in", exact: true }).click({ trial: true });
  assert.equal(refreshCalls, beforeOfflineReload, "Reload reused a cookie after failed server logout.");
  assert.equal(await staffNav.count(), 0);
  await page.unroute(logoutPath, offline);
  console.log("PASS reload stays signed out after an interrupted logout.");

  stage = "external return URL and restricted sign-in";
  await page.goto(origin + "/login?returnUrl=https%3A%2F%2Fexample.test");
  await signIn(restrictedEmail, password, 200);
  await page.waitForURL(origin + "/change-password?returnUrl=%2Fservices");
  await page.getByRole("heading", { name: "Password change required" }).waitFor();
  assert.equal(await staffNav.count(), 0, "A restricted user received the staff workspace.");
  console.log("PASS safe fallback for external return URLs and restricted first-login rendering.");
  console.log("AUTH-08 browser checks passed.");

  stage = "AUTH-09 account screens";
  await checkAccountScreens({ page, context, api, origin, editorEmail, restrictedEmail, password, signIn, signOut });

  stage = "AUTH-10 staff permissions";
  await checkPermissions({
    page, context, api, origin, signIn, signOut, expires, adminToken, adminPassword,
    serviceId, deleteServiceId, paidId, starterId, firstLoginStaffId,
  });

  stage = "AUTH-11 staff directory";
  await checkUsers({ page, api, origin, signIn, signOut, adminPassword, password });

  stage = "public Checkout at phone width with a staff session";
  await page.setViewportSize({ width: 390, height: 844 });
  const beforeCheckout = refreshCalls;
  await page.goto(origin + "/checkout/mobile-number");
  await page.getByRole("button", { name: "Send code" }).waitFor();
  assert.equal(refreshCalls, beforeCheckout, "Public Checkout tried to renew the staff session.");
  assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
  console.log("PASS phone-width Checkout loads its live offer without making a staff refresh request.");
} catch (error) {
  console.error("Browser verification failed at " + stage + ". " + String(error.message).split("\n")[0]);
  const location = /(?:auth\d\d-browser|browser-check)\.mjs:\d+:\d+/.exec(error.stack ?? "");
  if (location) console.error("Check location: " + location[0]);
  if (stage.includes("frontend")) console.error(logs);
  process.exitCode = 1;
} finally {
  releaseRefresh?.();
  await browser?.close();
  if (server && server.exitCode === null && server.signalCode === null) {
    const stopped = once(server, "exit");
    if (server.kill()) await stopped;
  }
  const realScratch = realpathSync(scratch);
  if (dirname(realScratch) === realpathSync(workDirectory)) {
    rmSync(realScratch, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
  }
}
