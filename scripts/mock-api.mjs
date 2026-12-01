import jsonServer from "json-server";
import { existsSync, renameSync, writeFileSync } from "node:fs";
import { resolve } from "node:path";

const file = resolve(process.argv[2] ?? "db.json");
if (!existsSync(file)) throw new Error(`Mock database not found: ${file}`);

const app = jsonServer.create();
const router = jsonServer.router(file);
const db = router.db;
const port = Number(process.env.MOCK_API_PORT ?? 3001);

app.use(jsonServer.defaults({ bodyParser: true }));

// Reload small mock fixtures so edits to db.json are visible on the next request.
app.use((_req, _res, next) => {
  db.read();
  next();
});

function save(state) {
  const temporary = file + ".task23-" + process.pid + ".tmp";
  writeFileSync(temporary, JSON.stringify(state, null, 2) + "\n");
  renameSync(temporary, file);
  db.setState(state);
}

app.patch("/subscribers/:id", (req, res, next) => {
  if (req.body.status !== "Unsubscribed") return next();
  const state = structuredClone(db.getState());
  const index = state.subscribers.findIndex((s) => s.id === Number(req.params.id));
  if (index < 0) return res.sendStatus(404);

  const current = state.subscribers[index];
  if (current.status === "Unsubscribed") return res.json(current);
  if (current.status !== "Active" || !req.body.cancellation?.reason?.trim()) {
    return res.status(409).json({ error: "An active subscription and a reason are required." });
  }
  const saved = {
    ...current, ...req.body, id: current.id, serviceId: current.serviceId,
    serviceName: current.serviceName, operator: current.operator,
    serviceDeleted: current.serviceDeleted,
  };
  state.subscribers[index] = saved;
  save(state);
  res.json(saved);
});

// serviceName, serviceId and serviceDeleted describe the original mock subscription.
// The admin catalog and its subscriber counts belong to MySQL.
app.get(["/subscribers", "/subscribers/:id"], router);
app.patch("/subscribers/:id", router);
app.listen(port, "127.0.0.1", () => {
  console.log(`Mock API running at http://127.0.0.1:${port}`);
});
