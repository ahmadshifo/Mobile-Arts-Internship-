import { readFileSync, writeFileSync } from "node:fs";
import { resolve } from "node:path";

import type { Subscriber } from "../src/types/subscriber";

type SeedRow = Omit<Subscriber, "serviceId">;
type StoredRow = SeedRow & { serviceId?: number };

type MockDatabase = {
  services: { id: number; name: string }[];
  subscribers?: StoredRow[];
};

const dbPath = resolve("db.json");
const seedPath = resolve("subscribers.seed.json");

const db: MockDatabase = JSON.parse(readFileSync(dbPath, "utf8"));
const seed: { subscribers: SeedRow[] } = JSON.parse(
  readFileSync(seedPath, "utf8"),
);

const storedRows = db.subscribers ?? [];
const existingIds = new Set(storedRows.map((row) => row.id));
const missingRows = seed.subscribers.filter((row) => !existingIds.has(row.id));

function linkService(row: StoredRow): Subscriber {
  if (row.serviceId !== undefined) {
    return { ...row, serviceId: row.serviceId };
  }

  const matches = db.services.filter((service) => service.name === row.serviceName);

  if (matches.length !== 1) {
    throw new Error(
      `Subscriber ${row.id}: expected one service named "${row.serviceName}", found ${matches.length}. Check db.json.`,
    );
  }

  return { ...row, serviceId: matches[0].id };
}

const subscribers = [...storedRows, ...missingRows].map(linkService);

db.subscribers = subscribers;
writeFileSync(dbPath, JSON.stringify(db, null, 2) + "\n", "utf8");

console.log(`Added ${missingRows.length} subscribers.`);
console.log(`Total subscribers in db.json: ${subscribers.length}.`);
