import { serviceSchema, type ServiceFormValues } from "@/lib/validation/service";
import type { Operator, Service, ServiceListItem, ServiceStatus } from "@/types/service";
import { readStaffJson, requireStaffSuccess, type StaffRequest } from "./staffClient";

type ServicePage = {
  items: ServiceListItem[];
  totalCount: number;
  page: number;
  pageSize: number;
};

export function getOperators(request: StaffRequest, signal?: AbortSignal): Promise<Operator[]> {
  return request("operators", readStaffJson<Operator[]>, { signal });
}

export async function getServices(request: StaffRequest, signal?: AbortSignal): Promise<ServiceListItem[]> {
  const services: ServiceListItem[] = [];
  let totalCount: number | undefined;

  for (let page = 1; ; page++) {
    const result = await request(`services?page=${page}`, readStaffJson<ServicePage>, { signal });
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

export function getServiceById(request: StaffRequest, id: number, signal?: AbortSignal): Promise<Service | null> {
  return request(`services/${id}`, async (reply) =>
    reply.status === 404 ? null : readStaffJson<Service>(reply), { signal });
}

function writeService(
  request: StaffRequest,
  path: string,
  method: "POST" | "PUT" | "PATCH",
  payload: ServiceFormValues | { status: ServiceStatus },
): Promise<Service> {
  return request(`services${path}`, readStaffJson<Service>, {
    method,
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(payload),
  });
}

// The schema selects only the fields accepted by CreateServiceRequest and UpdateServiceRequest.
function servicePayload(values: ServiceFormValues): ServiceFormValues {
  const parsed = serviceSchema.safeParse(values);
  if (!parsed.success) throw new Error(parsed.error.issues.map((issue) => issue.message).join(" "));
  return parsed.data;
}

export function postService(request: StaffRequest, values: ServiceFormValues) {
  return writeService(request, "", "POST", servicePayload(values));
}

export function putService(request: StaffRequest, id: number, values: ServiceFormValues) {
  return writeService(request, `/${id}`, "PUT", servicePayload(values));
}

export function patchServiceStatus(request: StaffRequest, id: number, status: ServiceStatus) {
  return writeService(request, `/${id}/status`, "PATCH", { status });
}

export function removeService(request: StaffRequest, id: number): Promise<void> {
  return request(`services/${id}`, requireStaffSuccess, { method: "DELETE" });
}
