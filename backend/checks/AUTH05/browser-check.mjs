import { readFileSync } from "node:fs";
import { createServer } from "node:http";
import { chromium } from "playwright-core";

const { api, email, password } = JSON.parse(readFileSync(0, "utf8"));
const origin = "http://localhost:3000";
const untrusted = "http://localhost:3015";
const pagePath = "/api/auth/auth05-browser-check";
const cookieName = "MobiBox.StaffRefresh";
const channel = process.env.MOBIBOX_BROWSER_CHANNEL || "msedge";
let browser;
let step = "launch";
let network = "no API response";

const pages = createServer((request, response) => {
    if (request.url !== pagePath) {
        response.writeHead(404).end();
        return;
    }
    response.writeHead(200, { "Content-Type": "text/html", "Cache-Control": "no-store" });
    response.end("<!doctype html><title>Staff session check</title>");
});

function check(condition, message) {
    if (!condition) throw new Error(message);
}

try {
    await new Promise((resolve, reject) => pages.once("error", reject).listen(0, "127.0.0.1", resolve));
    // Route the two document origins to our loopback server in this test browser only.
    // This also works when the developer already has an app listening on port 3000.
    const port = pages.address().port;
    const pageHosts = [origin, untrusted].map(site => `MAP ${new URL(site).host} 127.0.0.1:${port}`);
    browser = await chromium.launch({ channel, headless: true, args: ["--host-resolver-rules=" + pageHosts.join(", ")] });
    const context = await browser.newContext();
    const page = await context.newPage();
    page.on("requestfailed", request => {
        if (request.url().startsWith(api + "/")) network = request.failure()?.errorText || "request failed";
    });
    page.on("response", response => {
        if (response.url().startsWith(api + "/")) network = "HTTP " + response.status();
    });
    step = "loopback document";
    await page.goto(origin + pagePath);
    check(await page.title() === "Staff session check", "Wrong test document.");
    const staffCookie = async () => (await context.cookies(api + "/api/auth/refresh")).find(c => c.name === cookieName);

    step = "credentialed login";
    const loggedIn = await page.evaluate(async ({ api, email, password }) => {
        const reply = await fetch(api + "/api/auth/login", {
            method: "POST", credentials: "include", headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ email, password })
        });
        const session = await reply.json();
        return reply.status === 200 && typeof session.accessToken === "string"
            && Object.keys(session).sort().join(",") === "accessToken,expiresAt,user" && !reply.headers.has("Set-Cookie");
    }, { api, email, password });
    check(loggedIn, "Login response failed.");
    step = "cookie attributes";
    const first = await staffCookie();
    const remainingDays = ((first?.expires ?? 0) - Date.now() / 1000) / 86400;
    check(first?.secure && first.httpOnly && first.sameSite === "Strict" && first.path === "/api/auth"
        && first.domain === "localhost" && remainingDays > 6.99 && remainingDays < 7.01, "Unexpected cookie attributes.");
    check(await page.evaluate(name => !document.cookie.includes(name + "="), cookieName), "Cookie visible to JavaScript.");
    check(!(await context.cookies(api + "/api/checkout/session")).some(c => c.name === cookieName), "Cookie reached Checkout scope.");

    step = "refresh after reload";
    await page.reload();
    const missing = await page.evaluate(async api => (await fetch(api + "/api/auth/refresh", {
        method: "POST", credentials: "omit"
    })).status, api);
    check(missing === 401, "Refresh succeeded without cookies.");
    const restored = await page.evaluate(async api => {
        const reply = await fetch(api + "/api/auth/refresh", { method: "POST", credentials: "include" });
        const session = await reply.json();
        window.access = session.accessToken;
        return reply.status === 200 && Object.keys(session).sort().join(",") === "accessToken,expiresAt,user";
    }, api);
    const rotated = await staffCookie();
    check(restored && rotated && rotated.value !== first.value, "Cookie did not rotate after reload.");

    step = "untrusted origin";
    const other = await context.newPage();
    await other.goto(untrusted + pagePath);
    const blocked = await other.evaluate(async api => {
        try {
            await fetch(api + "/api/auth/refresh", { method: "POST", credentials: "include" });
            return false;
        } catch { return true; }
    }, api);
    check(blocked && (await staffCookie())?.value === rotated.value, "Cross-origin request changed the cookie.");

    step = "concurrent browser refresh";
    const statuses = await page.evaluate(async api => {
        const refresh = async () => (await fetch(api + "/api/auth/refresh", { method: "POST", credentials: "include" })).status;
        return Promise.all([refresh(), refresh()]);
    }, api);
    check(statuses.includes(200) && statuses.every(status => status === 200 || status === 401), "Unexpected rotation statuses.");
    step = "winning cookie and logout";
    const logout = await page.evaluate(async api => {
        const fresh = await fetch(api + "/api/auth/refresh", { method: "POST", credentials: "include" });
        if (fresh.status !== 200) return fresh.status;
        return (await fetch(api + "/api/auth/logout", { method: "POST", credentials: "include",
            headers: { Authorization: "Bearer " + window.access } })).status;
    }, api);
    check(logout === 204 && !(await staffCookie()), "Logout failed to clear the browser cookie.");
    const signedOut = await page.evaluate(async api => (await fetch(api + "/api/auth/refresh", {
        method: "POST", credentials: "include"
    })).status, api);
    check(signedOut === 401, "Logged-out browser could still refresh.");
    console.log(`PASS real ${channel} ${browser.version()} at ${origin}: credentialed CORS, cookie attributes and path, reload, rotation (${statuses.join("/")}), CSRF and logout.`);
} catch (error) {
    // Keep login material and browser headers out of test output.
    console.error(`Browser check failed at ${step} (${error.name}, ${network}).`);
    process.exitCode = 1;
} finally {
    await browser?.close();
    pages.close();
}
