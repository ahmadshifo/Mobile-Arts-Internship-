import assert from "node:assert/strict";
import { dotnetApiUrl } from "../src/lib/api/urls";
import { selectFilteredServices, selectServicesSummary } from "../src/store/selectors/servicesSelectors";
import { setOperator, setSearch } from "../src/store/slices/filtersSlice";
import { fetchServices } from "../src/store/slices/servicesSlice";
import { makeStore } from "../src/store/store";
import type { ServiceListItem } from "../src/types/service";

// Exercise the browser's list and selectors without changing any catalog records.
async function checkPagination() {
  const services = Array.from({ length: 43 }, (_, index): ServiceListItem => ({
    id: index + 1,
    name: `Service ${index + 1}`,
    provider: "Test provider",
    operatorId: index < 40 ? 17 : 42,
    operatorName: index < 40 ? "First operator" : "Last operator",
    price: 4.99,
    cycle: "Weekly",
    trialDays: 0,
    status: index % 2 === 0 ? "Active" : "Paused",
    subscribers: 0,
  }));

  const store = makeStore();
  const requestedPages: number[] = [];
  const originalFetch = globalThis.fetch;
  let failSecondPage = false;
  globalThis.fetch = async (input) => {
    const url = new URL(String(input));
    assert.equal(url.origin + url.pathname, `${dotnetApiUrl}/services`);
    const page = Number(url.searchParams.get("page"));
    requestedPages.push(page);
    if (failSecondPage && page === 2) return new Response(null, { status: 503 });
    const pageSize = 20;
    return Response.json({
      items: services.slice((page - 1) * pageSize, page * pageSize),
      totalCount: services.length,
      pageSize,
      page,
    });
  };

  try {
    await store.dispatch(fetchServices()).unwrap();
    assert.deepEqual(requestedPages, [1, 2, 3]);
    assert.deepEqual(selectServicesSummary(store.getState()), { total: 43, active: 22 });
    store.dispatch(setOperator(42));
    assert.deepEqual(selectFilteredServices(store.getState()).map((s) => s.id), [41, 42, 43]);
    store.dispatch(setSearch("service 43"));
    assert.deepEqual(selectFilteredServices(store.getState()).map((s) => s.id), [43]);

    requestedPages.length = 0;
    failSecondPage = true;
    const failed = await store.dispatch(fetchServices());
    assert.ok(fetchServices.rejected.match(failed));
    assert.match(store.getState().services.requests.fetchServices.error ?? "", /503/);
    assert.deepEqual(requestedPages, [1, 2]);
    assert.equal(store.getState().services.items.length, 43);

    requestedPages.length = 0;
    failSecondPage = false;
    await store.dispatch(fetchServices()).unwrap();
    assert.deepEqual(requestedPages, [1, 2, 3]);
    assert.equal(store.getState().services.requests.fetchServices.error, null);
  } finally {
    globalThis.fetch = originalFetch;
  }
}

checkPagination().then(() => console.log("PASS: paged list, counts, filters, failure and retry."));
