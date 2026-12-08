import { execFileSync } from "node:child_process";
import { existsSync, lstatSync, readFileSync } from "node:fs";
import { join, resolve } from "node:path";

const workspace = resolve(".");
const project = join(workspace, "backend", "src", "MobiBoxLite.API", "MobiBoxLite.API.csproj");

function configuredValues() {
  const id = readFileSync(project, "utf8").match(/<UserSecretsId>([\w-]+)<\/UserSecretsId>/)?.[1];
  const path = id && process.env.APPDATA && join(process.env.APPDATA, "Microsoft", "UserSecrets", id, "secrets.json");
  let local = {};
  if (path && existsSync(path)) {
    try {
      local = JSON.parse(readFileSync(path, "utf8").replace(/^\uFEFF/, ""));
    } catch {
      throw new Error("Unable to read local API settings for the exact credential comparison.");
    }
  }
  const setting = (key) => process.env[key.replaceAll(":", "__")] ?? local[key]
    ?? key.split(":").reduce((section, part) => section?.[part], local);
  const connection = setting("ConnectionStrings:MobiBox");
  const databasePassword = connection?.match(/(?:^|;)\s*(?:password|pwd)\s*=\s*(?:"([^"]+)"|'([^']+)'|([^;]+))/i);
  const strings = (values) => values.filter((value) => typeof value === "string" && value.length > 0);
  return {
    full: strings([connection, setting("Jwt:SigningKey")]),
    passwords: strings([databasePassword?.slice(1).find(Boolean)?.trim(), setting("Auth:BootstrapAdmin:Password")]),
  };
}

const known = configuredValues();
const patterns = [
  ["JWT literal", /\beyJ[\w-]{8,}\.eyJ[\w-]{8,}\.[\w-]{20,}\b/],
  ["private key block", /-----BEGIN (?:[A-Z0-9]+ )*PRIVATE KEY-----/],
  ["provider access credential", /\b(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[\w_]{35,}|AKIA[A-Z0-9]{16}|sk-(?:proj-)?[\w-]{32,}|xox[baprs]-[\w-]{20,})\b/],
  ["credential URL", /\b(?:mysql|postgres(?:ql)?|mongodb(?:\+srv)?)\:\/\/[^:/\s]+:[^@/\s<>{}]+@/i],
];
const secretPath = /(?:^|\/)(?:secrets\.json|\.env(?:\.(?!example$|sample$|template$)[^/]+)?|id_(?:rsa|ed25519)(?!\.pub)|[^/]+\.(?:pfx|p12|key))$/i;

function findings(data, path) {
  const text = data.toString("utf8");
  const matches = patterns.filter(([, pattern]) => pattern.test(text)).map(([label]) => label);
  const assignments = [...text.matchAll(/(?:["']?\b(?:Jwt[:_]?(?:SigningKey)|Jwt__SigningKey|SigningKey|Auth(?:__|:)BootstrapAdmin(?:__|:)Password|Password|Pwd|initialPassword|adminPassword)["']?)\s*[:=]\s*["']([^"'\r\n]+)["']/gi)];
  const connectionPasswords = [...text.matchAll(/;\s*(?:password|pwd)\s*=\s*([^;"'\r\n]+)/gi)];
  // Compare password values in credential contexts so occurrences of a label do not count as a leak.
  if (known.full.some((value) => text.includes(value))
    || [...assignments, ...connectionPasswords].some(([, value]) => known.passwords.includes(value.trim()))) {
    matches.push("configured local credential");
  }
  const validationFixture = path === "backend/checks/AUTH07/Program.cs";
  if (assignments.some(([, value]) =>
    value.length >= 8 && !(validationFixture && /^(?:aaaa1234|AAAA1234|Aaaaaaaa)$/.test(value))
    && !/[<>{}]/.test(value) && !/^(?:your|example|sample|test|fake|placeholder|invalid|wrong)[ _.-]/i.test(value))) {
    matches.push("quoted credential assignment");
  }
  return matches;
}

function git(repository, args, input) {
  return execFileSync("git", ["-C", repository, ...args], { input, maxBuffer: 128 * 1024 * 1024 });
}

function scan(repository, name) {
  const history = git(repository, ["rev-list", "--all", "--objects"]).toString().trim().split(/\r?\n/);
  const objects = new Map(history.map((line) => {
    const [oid] = line.split(" ", 1);
    return [oid, line.slice(oid.length + 1)];
  }));
  const batches = git(repository, ["cat-file", "--batch"], [...objects.keys()].join("\n") + "\n");
  let commits = 0;
  let blobs = 0;
  let errors = 0;
  for (let cursor = 0; cursor < batches.length;) {
    const end = batches.indexOf(10, cursor);
    const [oid, kind, length] = batches.toString("utf8", cursor, end).split(" ");
    const start = end + 1;
    cursor = start + Number(length) + 1;
    if (kind !== "blob" && kind !== "commit") continue;
    if (kind === "blob") blobs++;
    else commits++;
    const labels = findings(batches.subarray(start, cursor - 1), objects.get(oid));
    if (labels.length > 0) {
      errors++;
      console.error(`${name} history ${oid.slice(0, 10)} ${objects.get(oid)}: ${labels.join(", ")}`);
    }
  }

  const paths = git(repository, ["ls-files", "--cached", "--others", "--exclude-standard", "-z"]).toString().split("\0").filter(Boolean);
  const historicalPaths = git(repository, ["log", "--all", "--format=", "--name-only", "-z"]).toString().split("\0");
  const sensitive = new Set([...paths, ...historicalPaths].map((path) => path.trim()).filter((path) => secretPath.test(path)));
  for (const path of sensitive) {
    errors++;
    console.error(`${name}: tracked credential-file candidate ${path}`);
  }
  let files = 0;
  for (const path of new Set(paths)) {
    const full = join(repository, path);
    if (!existsSync(full) || !lstatSync(full).isFile()) continue;
    files++;
    const labels = findings(readFileSync(full), path);
    if (labels.length > 0) {
      errors++;
      console.error(`${name} working tree ${path}: ${labels.join(", ")}`);
    }
  }
  console.log(`${errors === 0 ? "PASS" : "REVIEW"} ${name}: ${commits} commits, ${blobs} unique blobs, ${files} working files; ${errors} candidates.`);
  return errors;
}

try {
  const errors = scan(workspace, "backend repository") + scan(join(workspace, "frontend"), "frontend repository");
  console.log(`Compared ${known.full.length + known.passwords.length} configured local values along with credential patterns; values were suppressed.`);
  if (errors > 0) process.exitCode = 1;
} catch {
  console.error("The credential scan did not complete. Run it from the repository root with Git installed.");
  process.exitCode = 1;
}
