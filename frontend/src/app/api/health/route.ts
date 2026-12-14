export async function GET() {
  const api = process.env.API_INTERNAL_URL;
  if (api) {
    try {
      const response = await fetch(new URL("/health", api), {
        cache: "no-store",
        redirect: "error",
        signal: AbortSignal.timeout(3_000),
      });
      if (!response.ok) return unavailable();
    } catch {
      return unavailable();
    }
  }
  return Response.json({ status: "healthy" }, { headers: { "Cache-Control": "no-store" } });
}

function unavailable() {
  return Response.json({ status: "unhealthy" }, {
    status: 503,
    headers: { "Cache-Control": "no-store" },
  });
}
