export const dotnetApiUrl = (
  process.env.NEXT_PUBLIC_DOTNET_API_URL ?? "http://localhost:5284/api"
).replace(/\/+$/, "");

// Existing subscriber installations used NEXT_PUBLIC_API_URL for json-server.
export const mockApiUrl = (
  process.env.NEXT_PUBLIC_MOCK_API_URL ??
  process.env.NEXT_PUBLIC_API_URL ??
  "http://localhost:3001"
).replace(/\/+$/, "");
