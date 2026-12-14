export const dotnetApiUrl = (
  process.env.NEXT_PUBLIC_API_URL ??
  process.env.NEXT_PUBLIC_DOTNET_API_URL ??
  "http://localhost:5284/api"
).replace(/\/+$/, "");
