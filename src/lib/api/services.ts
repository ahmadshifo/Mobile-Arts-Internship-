import { serviceSchema, type ServiceFormValues } from "@/lib/validation/service";
import type { Operator, Service, ServiceListItem, ServiceStatus } from "@/types/service";
import { dotnetApiUrl } from "./urls";

type ServicePage = {
  items: ServiceListItem[];
  totalCount: number;
  page: number;
  pageSize: number;
};

type ProblemDetails = {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
};

async function checkResponse(response: Response): Promise<void> {
  if (response.ok) return;

  if (response.status < 500 && response.headers.get("content-type")?.includes("json")) {
    const problem: ProblemDetails | null = await response.json().catch(() => null);
    const messages = Object.entries(problem?.errors ?? {}).flatMap(([field, errors]) =>
      errors.map((message) => field ? `${field}: ${message}` : message),
    );
    const detail = messages.join(" ") || problem?.detail || problem?.title;
    if (detail) throw new Error(detail);
  }

  throw new Error(`The .NET API returned HTTP ${response.status}.`);
}

async function readResponse<T>(response: Response): Promise<T> {
  await checkResponse(response);
  return response.json();
}

export async function getOperators(signal?: AbortSignal): Promise<Operator[]> {
  const response = await fetch(`${dotnetApiUrl}/operators`, { cache: "no-store", signal });
  return readResponse(response);
}

export async function getServices(signal?: AbortSignal): Promise<ServiceListItem[]> {
  const services: ServiceListItem[] = [];
  let totalCount: number | undefined;

  for (let page = 1; ; page++) {
    const response = await fetch(`${dotnetApiUrl}/services?page=${page}`, {
      cache: "no-store",
      signal,
    });
    const result = await readResponse<ServicePage>(response);
    if (result.page !== page || !Number.isInteger(result.pageSize) || result.pageSize < 1 ||
        !Number.isInteger(result.totalCount) || result.totalCount < 0 || !Array.isArray(result.items)) {
      throw new Error("The .NET API returned an invalid services page.");
    }

    totalCount ??= result.totalCount;
    const expectedItems = Math.min(result.pageSize, totalCount - services.length);
    if (result.totalCount !== totalCount || result.items.length !== expectedItems) {
      throw new Error("The service list changed while loading. Please retry.");
    }
    services.push(...result.items);
    if (services.length === totalCount) return services;
  }
}

export async function getServiceById(id: number, signal?: AbortSignal): Promise<Service | null> {
  const response = await fetch(`${dotnetApiUrl}/services/${id}`, { cache: "no-store", signal });
  if (response.status === 404) return null;
  return readResponse(response);
}

async function writeService(
  path: string,
  method: "POST" | "PUT" | "PATCH",
  payload: ServiceFormValues | { status: ServiceStatus },
): Promise<Service> {
  const response = await fetch(`${dotnetApiUrl}/services${path}`, {
    method,
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(payload),
  });
  return readResponse(response);
}

// The schema selects only the fields accepted by CreateServiceRequest and UpdateServiceRequest.
function servicePayload(values: ServiceFormValues): ServiceFormValues {
  const parsed = serviceSchema.safeParse(values);
  if (!parsed.success) throw new Error(parsed.error.issues.map((issue) => issue.message).join(" "));
  return parsed.data;
}

export function postService(values: ServiceFormValues) {
  return writeService("", "POST", servicePayload(values));
}

export function putService(id: number, values: ServiceFormValues) {
  return writeService(`/${id}`, "PUT", servicePayload(values));
}

export function patchServiceStatus(id: number, status: ServiceStatus) {
  return writeService(`/${id}/status`, "PATCH", { status });
}

export async function removeService(id: number): Promise<void> {
  const response = await fetch(`${dotnetApiUrl}/services/${id}`, { method: "DELETE" });
  await checkResponse(response);
}
